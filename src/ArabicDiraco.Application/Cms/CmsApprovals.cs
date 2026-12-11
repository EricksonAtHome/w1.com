using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Cms;

// ---------------------------------------------------------------- Operations

/// <summary>What an approval request will do, worked out when it is made.</summary>
public sealed record CmsApprovalPlan(string Resource, string Action, string Title, string? Summary, object? Before = null, object? After = null);

/// <summary>
/// An operation that can wait for approval. Operations are compiled into the application and registered with
/// <c>services.AddSingleton&lt;ICmsApprovalOperation, …&gt;()</c>; a request stores only the operation's key and input,
/// so nothing but these operations can ever be carried out by an approval.
/// </summary>
public interface ICmsApprovalOperation
{
    string Key { get; }
    /// <summary>A short name for the governance catalog.</summary>
    string Label => Key;
    /// <summary>Impact class (low, medium, high or critical); the governance policy says how many people must approve it.</summary>
    string Impact => CmsImpact.Medium;
    /// <summary>policy (a rule needs approval) or access (asks for a role).</summary>
    string Kind => CmsApprovalKinds.Policy;
    /// <summary>
    /// Whether the approved operation runs as the requester (with the approval attached, so all their other
    /// permission checks still apply) or as the approver (for operations only the approver may do, such as giving a role).
    /// </summary>
    bool RunsAsApprover => false;
    /// <summary>Checks that the requester may ask for this, as the requester, and describes it. Throws <see cref="CmsException"/> otherwise.</summary>
    Task<CmsApprovalPlan> PrepareAsync(IServiceProvider services, JsonObject input, CancellationToken ct);
    /// <summary>Whether the approver (the scope's current user) may approve this request.</summary>
    Task<bool> CanApproveAsync(IServiceProvider services, CmsApprovalRequest request, CancellationToken ct) =>
        CmsApprovalOperations.DefaultCanApproveAsync(services, request, ct);
    /// <summary>Carries out the approved request. Runs in its own scope, as the requester or approver, with the approval attached.</summary>
    Task<object?> ExecuteAsync(IServiceProvider services, CmsApprovalRequest request, JsonObject input, CancellationToken ct);
}

public static class CmsApprovalKinds
{
    public const string Policy = "policy", Access = "access", Proposal = "proposal";
}

public static class CmsApprovalStatuses
{
    public const string Pending = "pending", Approved = "approved", Rejected = "rejected", Cancelled = "cancelled",
        Expired = "expired", Executed = "executed", Failed = "failed";
}

public static class CmsApprovalOperations
{
    /// <summary>The approver may do the action themselves without approval, or manages approvals.</summary>
    public static async Task<bool> DefaultCanApproveAsync(IServiceProvider services, CmsApprovalRequest request, CancellationToken ct)
    {
        var access = services.GetRequiredService<CmsAccessService>();
        return await access.CanAsync(request.Resource, request.Action, ct) ||
               await access.CanAsync(CmsResources.SecurityApprovals, CmsActions.Manage, ct);
    }

    public static string RequiredString(JsonObject input, string name, int max = 200)
    {
        var value = CmsJson.AsString(input[name])?.Trim();
        if (string.IsNullOrEmpty(value) || value.Length > max) throw CmsException.Invalid($"The request needs '{name}'.");
        return value;
    }

    public static Guid RequiredGuid(JsonObject input, string name) =>
        Guid.TryParse(CmsJson.AsString(input[name]), out var id) ? id : throw CmsException.Invalid($"The request needs '{name}'.");
}

/// <summary>Publish, unpublish, archive, restore from archive or delete one record, once approved.</summary>
public sealed class CmsRecordApprovalOperation : ICmsApprovalOperation
{
    private readonly string _verb;
    private readonly string _action;

    private CmsRecordApprovalOperation(string verb, string action)
    {
        _verb = verb;
        _action = action;
    }

    public static readonly CmsRecordApprovalOperation Delete = new("delete", CmsActions.Delete);
    public static readonly CmsRecordApprovalOperation Publish = new("publish", CmsActions.Publish);
    public static readonly CmsRecordApprovalOperation Unpublish = new("unpublish", CmsActions.Publish);
    public static readonly CmsRecordApprovalOperation Archive = new("archive", CmsActions.Publish);
    public static readonly CmsRecordApprovalOperation Unarchive = new("unarchive", CmsActions.Publish);
    public static readonly IReadOnlyList<CmsRecordApprovalOperation> All = new[] { Delete, Publish, Unpublish, Archive, Unarchive };

    public string Key => $"cms.record.{_verb}";
    public string Label => $"{char.ToUpperInvariant(_verb[0])}{_verb[1..]} a record";
    public string Impact => _verb == "delete" ? CmsImpact.High : CmsImpact.Medium;

    public async Task<CmsApprovalPlan> PrepareAsync(IServiceProvider services, JsonObject input, CancellationToken ct)
    {
        var slug = CmsApprovalOperations.RequiredString(input, "collection", 64);
        var id = CmsApprovalOperations.RequiredGuid(input, "id");
        var records = services.GetRequiredService<CmsRecordService>();
        var (title, data, published, status) = await records.DescribeForApprovalAsync(slug, id, _action, ct);
        var name = string.IsNullOrWhiteSpace(title) ? "a record" : $"“{CmsText.Truncate(title, 120)}”";
        return _verb switch
        {
            "delete" => new(CmsResources.Collection(slug), _action, $"Delete {name}", $"From {slug}. Deleted records can be restored by an administrator.", data, null),
            "publish" => new(CmsResources.Collection(slug), _action, $"Publish {name}", $"In {slug}. The working copy replaces what is live.", published, data),
            "unpublish" => new(CmsResources.Collection(slug), _action, $"Unpublish {name}", $"In {slug}. It disappears from the website.", published, null),
            "archive" => new(CmsResources.Collection(slug), _action, $"Archive {name}", $"In {slug}, currently {status}.", null, null),
            _ => new(CmsResources.Collection(slug), _action, $"Restore {name} from the archive", $"In {slug}.", null, null)
        };
    }

    public async Task<object?> ExecuteAsync(IServiceProvider services, CmsApprovalRequest request, JsonObject input, CancellationToken ct)
    {
        var slug = CmsApprovalOperations.RequiredString(input, "collection", 64);
        var id = CmsApprovalOperations.RequiredGuid(input, "id");
        var records = services.GetRequiredService<CmsRecordService>();
        switch (_verb)
        {
            case "delete":
                await records.DeleteAsync(slug, id, ct);
                return new { deleted = id };
            case "publish":
                return (await records.PublishAsync(slug, id, CmsJson.AsString(input["note"]) ?? "Approved", ct)).Status;
            case "unpublish":
                return (await records.UnpublishAsync(slug, id, ct)).Status;
            case "archive":
                return (await records.ArchiveAsync(slug, id, true, ct)).Status;
            default:
                return (await records.ArchiveAsync(slug, id, false, ct)).Status;
        }
    }
}

/// <summary>Delete a whole collection and its records, once approved.</summary>
public sealed class CmsCollectionDeleteApprovalOperation : ICmsApprovalOperation
{
    public string Key => "cms.collection.delete";
    public string Label => "Delete a collection and all its records";
    public string Impact => CmsImpact.Critical;

    public async Task<CmsApprovalPlan> PrepareAsync(IServiceProvider services, JsonObject input, CancellationToken ct)
    {
        var slug = CmsApprovalOperations.RequiredString(input, "collection", 64);
        var access = services.GetRequiredService<CmsAccessService>();
        if (!await access.CanRequestAsync(CmsResources.DataSchema, CmsActions.Delete, ct)) throw CmsException.Forbidden();
        var collection = await services.GetRequiredService<CmsCollectionService>().LoadAsync(slug, ct);
        var count = await services.GetRequiredService<IApplicationDbContext>().CmsRecords.CountAsync(r => r.CollectionId == collection.Entity.Id, ct);
        return new(CmsResources.DataSchema, CmsActions.Delete, $"Delete the collection “{collection.Entity.PluralName}”",
            $"Deletes its design and its {count} record(s).", new { collection = slug, records = count });
    }

    public async Task<object?> ExecuteAsync(IServiceProvider services, CmsApprovalRequest request, JsonObject input, CancellationToken ct)
    {
        var slug = CmsApprovalOperations.RequiredString(input, "collection", 64);
        await services.GetRequiredService<CmsCollectionService>().DeleteAsync(slug, slug, ct);
        return new { deleted = slug };
    }
}

/// <summary>Asks for a role for a limited time. Carried out by the approver, who must be allowed to give that role.</summary>
public sealed class CmsRoleRequestApprovalOperation : ICmsApprovalOperation
{
    public const int MaxDays = 90;
    private static readonly HashSet<string> Privileged = new(StringComparer.Ordinal) { CmsBuiltInRoles.SuperAdmin, CmsBuiltInRoles.Administrator };

    public string Key => "security.role.request";
    public string Label => "Give a role for a limited time";
    public string Impact => CmsImpact.High;
    public string Kind => CmsApprovalKinds.Access;
    public bool RunsAsApprover => true;

    private static int Days(JsonObject input) =>
        CmsJson.TryNumber(input["days"], out var d) && d >= 1 && d <= MaxDays && Math.Abs(d - Math.Round(d)) < 1e-9
            ? (int)d
            : throw CmsException.Invalid($"Ask for 1 to {MaxDays} days.");

    public async Task<CmsApprovalPlan> PrepareAsync(IServiceProvider services, JsonObject input, CancellationToken ct)
    {
        var key = CmsApprovalOperations.RequiredString(input, "role", 64);
        var days = Days(input);
        var access = services.GetRequiredService<CmsAccessService>();
        access.RequireUserId();
        if (key == CmsBuiltInRoles.SuperAdmin) throw CmsException.Forbidden("The Super Administrator role can't be requested.");
        var role = await services.GetRequiredService<IApplicationDbContext>().CmsRoles.AsNoTracking().FirstOrDefaultAsync(r => r.Key == key, ct)
                   ?? throw CmsException.NotFound("The role");
        if ((await access.GetRolesAsync(ct)).Any(r => r.Key == key))
            throw CmsException.Conflict("ALREADY_HAS_ROLE", "You already have this role.");
        return new(CmsResources.SecurityRoles, CmsActions.Manage, $"Give me the role “{role.Name}” for {days} day(s)",
            role.Description, null, new { role = key, days });
    }

    public async Task<bool> CanApproveAsync(IServiceProvider services, CmsApprovalRequest request, CancellationToken ct)
    {
        var access = services.GetRequiredService<CmsAccessService>();
        if (!await access.CanAsync(CmsResources.SecurityRoles, CmsActions.Manage, ct)) return false;
        var key = CmsJson.AsString(CmsJson.ParseObject(request.InputJson)["role"]);
        return key is null || !Privileged.Contains(key) || await access.IsSuperAdminAsync(ct);
    }

    /// <summary>Adds the temporary role assignment for the requester. Runs as the approver.</summary>
    public async Task<object?> ExecuteAsync(IServiceProvider services, CmsApprovalRequest request, JsonObject input, CancellationToken ct)
    {
        var key = CmsApprovalOperations.RequiredString(input, "role", 64);
        var days = Days(input);
        var db = services.GetRequiredService<IApplicationDbContext>();
        var access = services.GetRequiredService<CmsAccessService>();
        var role = await db.CmsRoles.FirstOrDefaultAsync(r => r.Key == key, ct) ?? throw CmsException.NotFound("The role");
        var expires = DateTime.UtcNow.AddDays(days);
        db.CmsUserRoles.Add(new CmsUserRole
        {
            UserId = request.RequestedById,
            RoleId = role.Id,
            AssignedById = access.Context.UserId,
            ExpiresAtUtc = expires,
            Reason = CmsText.Truncate(request.Reason ?? "Approved request", 500),
            ApprovalId = request.Id
        });
        CmsAudit.Add(db, access.Context, "cms.user.roles.temporary", "cms.user", request.RequestedById.ToString(),
            new { user = request.RequestedByEmail, role = key, days }, null, new { role = key, expiresAtUtc = expires });
        await db.SaveChangesAsync(ct);
        return new { role = key, expiresAtUtc = expires };
    }
}

// ---------------------------------------------------------------- Service

public sealed class CmsApprovalCreateRequest
{
    public string Operation { get; set; } = string.Empty;
    public JsonObject Input { get; set; } = new();
    public string? Reason { get; set; }
}

public sealed class CmsApprovalDecisionRequest
{
    public string? Note { get; set; }
}

public sealed record CmsApprovalDto(
    Guid Id, string Operation, string Kind, string Resource, string Action, string Title, string? Summary, string? Reason,
    JsonNode? Before, JsonNode? After, JsonObject Input,
    Guid RequestedById, string? RequestedByEmail, string RequestedByActorType, string? RequestedByActorId,
    string Status, Guid? DecidedById, string? DecidedByEmail, DateTime? DecidedAtUtc, string? DecisionNote,
    DateTime? ExecutedAtUtc, JsonNode? Result, string? Error, DateTime CreatedAtUtc, DateTime ExpiresAtUtc,
    bool CanDecide, bool CanCancel, bool IsMine,
    string Impact, int RequiredApprovals, int ApprovalCount, List<CmsApprovalVoteDto> Votes, bool HasMyVote);

/// <summary>One person's decision on a request.</summary>
public sealed record CmsApprovalVoteDto(Guid UserId, string? UserEmail, string Decision, string? Note, DateTime CreatedAtUtc);

public sealed record CmsApprovalCountDto(int Inbox, int Mine);

/// <summary>
/// Approval requests: someone asks for an operation, someone else approves or rejects it, and an approved operation is
/// carried out at once, with the approval attached to every audit row it writes.
/// </summary>
public sealed class CmsApprovalService
{
    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromDays(7);
    private const int MaxPendingPerUser = 50;

    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;
    private readonly IServiceProvider _services;
    private readonly IServiceScopeFactory _scopes;
    private readonly Dictionary<string, ICmsApprovalOperation> _operations;

    public CmsApprovalService(IApplicationDbContext db, CmsAccessService access, IServiceProvider services, IServiceScopeFactory scopes,
        IEnumerable<ICmsApprovalOperation> operations)
    {
        _db = db;
        _access = access;
        _services = services;
        _scopes = scopes;
        _operations = operations.ToDictionary(o => o.Key, StringComparer.Ordinal);
    }

    public IReadOnlyCollection<string> OperationKeys => _operations.Keys;

    private ICmsApprovalOperation Operation(string key) =>
        _operations.TryGetValue(key, out var op) ? op : throw CmsException.Invalid($"Unknown operation '{key}'.");

    public async Task<CmsApprovalDto> CreateAsync(CmsApprovalCreateRequest request, CancellationToken ct)
    {
        var userId = _access.RequireUserId();
        var op = Operation(request.Operation ?? string.Empty);
        if (request.Reason is { Length: > 1000 }) throw CmsException.Invalid("The reason can have at most 1000 characters.");
        if (op.Kind == CmsApprovalKinds.Access && string.IsNullOrWhiteSpace(request.Reason))
            throw CmsException.Invalid("Say why you need this access.", new CmsValidationErrors { ["reason"] = "Say why you need this access." });
        var pending = await _db.CmsApprovalRequests.CountAsync(a => a.RequestedById == userId && a.Status == CmsApprovalStatuses.Pending, ct);
        if (pending >= MaxPendingPerUser) throw CmsException.Conflict("TOO_MANY_PENDING", "You have too many requests waiting. Cancel some first.");

        var plan = await op.PrepareAsync(_services, request.Input, ct);
        var inputJson = CmsJson.ToJson(request.Input);
        var duplicate = await _db.CmsApprovalRequests.AsNoTracking()
            .Where(a => a.RequestedById == userId && a.Status == CmsApprovalStatuses.Pending && a.Operation == op.Key)
            .Select(a => new { a.Id, a.InputJson }).ToListAsync(ct);
        if (duplicate.Any(d => CmsJson.Equal(JsonNode.Parse(d.InputJson), request.Input)))
            throw CmsException.Conflict("ALREADY_REQUESTED", "You already asked for this; it is waiting for approval.");

        var ctx = _access.Context;
        var entity = new CmsApprovalRequest
        {
            Operation = op.Key,
            Kind = ctx.ActorType is CmsActorTypes.Ai or CmsActorTypes.Automation ? CmsApprovalKinds.Proposal : op.Kind,
            Resource = plan.Resource,
            Action = plan.Action,
            InputJson = inputJson,
            Title = CmsText.Truncate(plan.Title, 300),
            Summary = plan.Summary is null ? null : CmsText.Truncate(plan.Summary, 2000),
            BeforeJson = plan.Before is null ? null : Json(plan.Before),
            AfterJson = plan.After is null ? null : Json(plan.After),
            Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim(),
            RequestedById = userId,
            RequestedByEmail = ctx.Email,
            RequestedByActorType = ctx.ActorType,
            RequestedByActorId = ctx.ActorId,
            ExpiresAtUtc = DateTime.UtcNow.Add(DefaultLifetime),
            Impact = CmsImpact.IsValid(op.Impact) ? op.Impact : CmsImpact.Medium,
            RequiredApprovals = await CmsImpact.RequiredApproversAsync(_db, op.Impact, ct)
        };
        _db.CmsApprovalRequests.Add(entity);
        CmsAudit.Add(_db, ctx, "approval.request", "approval", entity.Id.ToString(),
            new { operation = op.Key, resource = plan.Resource, action = plan.Action, title = entity.Title, reason = entity.Reason,
                impact = entity.Impact, requiredApprovals = entity.RequiredApprovals });
        await _db.SaveChangesAsync(ct);
        return await ToDtoAsync(entity, ct);
    }

    private static string Json(object value)
    {
        var json = value is JsonNode node ? CmsJson.ToJson(node) : CmsJson.Serialize(value);
        return json.Length <= CmsAudit.MaxValueLength ? json : CmsJson.Serialize(new { truncated = true, length = json.Length });
    }

    /// <summary>inbox: waiting for me to decide; mine: what I asked for; all: everything (needs approvals:read).</summary>
    public async Task<List<CmsApprovalDto>> ListAsync(string? scope, string? status, CancellationToken ct)
    {
        var userId = _access.RequireUserId();
        scope = string.IsNullOrWhiteSpace(scope) ? "inbox" : scope;
        var query = _db.CmsApprovalRequests.AsNoTracking();
        switch (scope)
        {
            case "mine":
                query = query.Where(a => a.RequestedById == userId);
                break;
            case "all":
                if (!await _access.CanAsync(CmsResources.SecurityApprovals, CmsActions.Read, ct)) throw CmsException.Forbidden();
                break;
            case "inbox":
                query = query.Where(a => a.Status == CmsApprovalStatuses.Pending);
                break;
            default:
                throw CmsException.Invalid("Scope is inbox, mine or all.");
        }
        if (!string.IsNullOrWhiteSpace(status) && scope != "inbox") query = query.Where(a => a.Status == status);
        var items = await query.OrderByDescending(a => a.CreatedAtUtc).Take(200).ToListAsync(ct);
        var ids = items.Select(i => i.Id).ToList();
        var votes = (await _db.CmsApprovalVotes.AsNoTracking().Where(v => ids.Contains(v.ApprovalId)).ToListAsync(ct))
            .ToLookup(v => v.ApprovalId);
        var result = new List<CmsApprovalDto>();
        foreach (var item in items)
        {
            var dto = await ToDtoAsync(item, votes[item.Id].ToList(), ct);
            if (scope == "inbox" && !dto.CanDecide) continue;
            result.Add(dto);
        }
        return result;
    }

    public async Task<CmsApprovalCountDto> CountAsync(CancellationToken ct)
    {
        var userId = _access.RequireUserId();
        var inbox = (await ListAsync("inbox", null, ct)).Count;
        var mine = await _db.CmsApprovalRequests.CountAsync(a => a.RequestedById == userId && a.Status == CmsApprovalStatuses.Pending, ct);
        return new CmsApprovalCountDto(inbox, mine);
    }

    public async Task<CmsApprovalDto> GetAsync(Guid id, CancellationToken ct)
    {
        _access.RequireUserId();
        var item = await _db.CmsApprovalRequests.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw CmsException.NotFound("The request");
        var dto = await ToDtoAsync(item, ct);
        if (!dto.IsMine && !dto.CanDecide && !dto.HasMyVote && !await _access.CanAsync(CmsResources.SecurityApprovals, CmsActions.Read, ct))
            throw CmsException.NotFound("The request");
        return dto;
    }

    /// <summary>The current user may decide: not their own request (unless an AI or automation proposed it for them), and allowed by the operation.</summary>
    /// <summary>
    /// The current user may decide: not their own request (unless an AI or automation proposed it for them), not one
    /// they already decided on (dual authorization needs different people), and allowed by the operation.
    /// </summary>
    private async Task<bool> CanDecideAsync(CmsApprovalRequest item, IReadOnlyCollection<CmsApprovalVote> votes, CancellationToken ct)
    {
        if (item.Status != CmsApprovalStatuses.Pending || item.ExpiresAtUtc <= DateTime.UtcNow) return false;
        if (_access.Context.ActorType != CmsActorTypes.User) return false;
        if (!_operations.TryGetValue(item.Operation, out var op)) return false;
        var own = item.RequestedById == _access.Context.UserId;
        if (own && item.Kind != CmsApprovalKinds.Proposal) return false;
        if (votes.Any(v => v.UserId == _access.Context.UserId)) return false;
        return await op.CanApproveAsync(_services, item, ct);
    }

    private async Task<CmsApprovalDto> ToDtoAsync(CmsApprovalRequest a, CancellationToken ct) =>
        await ToDtoAsync(a, await _db.CmsApprovalVotes.AsNoTracking().Where(v => v.ApprovalId == a.Id).ToListAsync(ct), ct);

    private async Task<CmsApprovalDto> ToDtoAsync(CmsApprovalRequest a, List<CmsApprovalVote> votes, CancellationToken ct)
    {
        var mine = a.RequestedById == _access.Context.UserId;
        var ordered = votes.OrderBy(v => v.CreatedAtUtc)
            .Select(v => new CmsApprovalVoteDto(v.UserId, v.UserEmail, v.Decision, v.Note, v.CreatedAtUtc)).ToList();
        return new CmsApprovalDto(a.Id, a.Operation, a.Kind, a.Resource, a.Action, a.Title, a.Summary, a.Reason,
            Parse(a.BeforeJson), Parse(a.AfterJson), CmsJson.ParseObject(a.InputJson),
            a.RequestedById, a.RequestedByEmail, a.RequestedByActorType, a.RequestedByActorId,
            Effective(a), a.DecidedById, a.DecidedByEmail, a.DecidedAtUtc, a.DecisionNote, a.ExecutedAtUtc, Parse(a.ResultJson), a.Error,
            a.CreatedAtUtc, a.ExpiresAtUtc, await CanDecideAsync(a, votes, ct), mine && Effective(a) == CmsApprovalStatuses.Pending, mine,
            a.Impact, Math.Max(1, a.RequiredApprovals), votes.Count(v => v.Decision == VoteApprove), ordered,
            votes.Any(v => v.UserId == _access.Context.UserId));
    }

    private const string VoteApprove = "approve", VoteReject = "reject";

    private static string Effective(CmsApprovalRequest a) =>
        a.Status == CmsApprovalStatuses.Pending && a.ExpiresAtUtc <= DateTime.UtcNow ? CmsApprovalStatuses.Expired : a.Status;

    private static JsonNode? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonNode.Parse(json); }
        catch (System.Text.Json.JsonException) { return null; }
    }

    public async Task<CmsApprovalDto> CancelAsync(Guid id, CancellationToken ct)
    {
        var userId = _access.RequireUserId();
        var item = await _db.CmsApprovalRequests.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw CmsException.NotFound("The request");
        if (item.RequestedById != userId) throw CmsException.Forbidden("Only the person who asked can cancel a request.");
        if (Effective(item) != CmsApprovalStatuses.Pending) throw CmsException.Conflict("NOT_PENDING", "This request is no longer waiting.");
        item.Status = CmsApprovalStatuses.Cancelled;
        item.Revision++;
        item.DecidedById = userId;
        item.DecidedByEmail = _access.Context.Email;
        item.DecidedAtUtc = DateTime.UtcNow;
        CmsAudit.Add(_db, _access.Context, "approval.cancel", "approval", item.Id.ToString(), new { operation = item.Operation, title = item.Title });
        await SaveDecisionAsync(ct);
        return await ToDtoAsync(item, ct);
    }

    public async Task<CmsApprovalDto> DecideAsync(Guid id, bool approve, string? note, CancellationToken ct)
    {
        var approverId = _access.RequireUserId();
        // Only a person decides: an AI agent, automation or the system may propose, never approve or reject.
        if (_access.Context.ActorType != CmsActorTypes.User)
        {
            CmsAudit.Add(_db, _access.Context, "approval.decision_by_non_person", "approval", id.ToString(), new { actorType = _access.Context.ActorType },
                outcome: CmsAuditOutcomes.Denied);
            await _db.SaveChangesAsync(ct);
            throw CmsException.Forbidden("Only a person can approve or reject a request.");
        }
        if (note is { Length: > 1000 }) throw CmsException.Invalid("The note can have at most 1000 characters.");
        var item = await _db.CmsApprovalRequests.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw CmsException.NotFound("The request");
        if (Effective(item) != CmsApprovalStatuses.Pending) throw CmsException.Conflict("NOT_PENDING", "This request is no longer waiting.");
        if (item.RequestedById == approverId && item.Kind != CmsApprovalKinds.Proposal)
        {
            CmsAudit.Add(_db, _access.Context, "approval.self_decision", "approval", item.Id.ToString(), new { operation = item.Operation }, outcome: CmsAuditOutcomes.Denied);
            await _db.SaveChangesAsync(ct);
            throw CmsException.Forbidden("Someone else has to decide on your own request.");
        }
        var op = Operation(item.Operation);
        if (!await op.CanApproveAsync(_services, item, ct)) throw CmsException.Forbidden("You can't decide on this request.");
        var votes = await _db.CmsApprovalVotes.AsNoTracking().Where(v => v.ApprovalId == item.Id).ToListAsync(ct);
        if (votes.Any(v => v.UserId == approverId))
            throw CmsException.Conflict("ALREADY_DECIDED", "You already decided on this request. Someone else has to give the next approval.");

        var trimmed = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        _db.CmsApprovalVotes.Add(new CmsApprovalVote
        {
            ApprovalId = item.Id, UserId = approverId, UserEmail = _access.Context.Email,
            Decision = approve ? VoteApprove : VoteReject, Note = trimmed
        });
        var required = Math.Max(1, item.RequiredApprovals);
        var approvals = votes.Count(v => v.Decision == VoteApprove) + (approve ? 1 : 0);
        // One rejection ends the request; it runs once enough different people approved it (dual authorization).
        var final = !approve || approvals >= required;
        item.Revision++;
        if (final)
        {
            item.DecidedById = approverId;
            item.DecidedByEmail = _access.Context.Email;
            item.DecidedAtUtc = DateTime.UtcNow;
            item.DecisionNote = trimmed;
            item.Status = approve ? CmsApprovalStatuses.Approved : CmsApprovalStatuses.Rejected;
        }
        CmsAudit.Add(_db, _access.Context, approve ? "approval.approve" : "approval.reject", "approval", item.Id.ToString(),
            new
            {
                operation = item.Operation, title = item.Title, requestedBy = item.RequestedByEmail, note = trimmed,
                impact = item.Impact, approvals, requiredApprovals = required
            },
            new { status = CmsApprovalStatuses.Pending }, new { status = item.Status });
        // One event per vote, saved with it; the work the approval runs carries the same correlation id.
        Events.PlatformEvents.Stage(_db, "approval.decided", 1, new
        {
            requestId = item.Id, operation = item.Operation, impact = item.Impact, decision = approve ? "approved" : "rejected",
            status = item.Status, approvals, requiredApprovals = required
        }, _access.Context, correlationId: $"approval:{item.Id}", idempotencyKey: $"approval:{item.Id}:{approverId}");
        await SaveDecisionAsync(ct);

        if (approve && final) await ExecuteAsync(item, op, ct);
        return await ToDtoAsync(item, ct);
    }

    /// <summary>Saves a change to a request. If someone else changed it at the same moment, nothing is saved and they are asked to look again.</summary>
    private async Task SaveDecisionAsync(CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw CmsException.Conflict("CHANGED", "Someone else decided on this request at the same moment. Reload it and try again.");
        }
        catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("IX_CmsApprovalVotes_ApprovalId_UserId", StringComparison.Ordinal) == true)
        {
            throw CmsException.Conflict("ALREADY_DECIDED", "You already decided on this request. Someone else has to give the next approval.");
        }
    }

    /// <summary>Carries out an approved request in its own scope, as the requester (or the approver), with the approval attached.</summary>
    private async Task ExecuteAsync(CmsApprovalRequest item, ICmsApprovalOperation op, CancellationToken ct)
    {
        var input = CmsJson.ParseObject(item.InputJson);
        var grant = new CmsApprovalGrant(item.Id, item.Resource, item.Action);
        CmsActor actor;
        if (op.RunsAsApprover)
        {
            actor = new CmsActor(CmsActorTypes.User, _access.Context.UserId, _access.Context.Email, _access.Context.Role, Approval: grant);
        }
        else
        {
            var requester = await _db.Users.AsNoTracking().Where(u => u.Id == item.RequestedById)
                .Select(u => new { u.Email, u.Role, u.Status }).FirstOrDefaultAsync(ct);
            if (requester is null || requester.Status != UserStatus.Active)
            {
                await FinishAsync(item, CmsApprovalStatuses.Failed, null, "The person who asked no longer has an active account.", ct);
                return;
            }
            actor = new CmsActor(item.RequestedByActorType, item.RequestedById, requester.Email, requester.Role,
                item.RequestedByActorId, item.RequestedByActorType == CmsActorTypes.User ? null : item.RequestedById, grant);
        }

        object? result = null;
        string? error = null;
        try
        {
            using var scope = _scopes.CreateScope();
            scope.ServiceProvider.GetRequiredService<CmsActorHolder>().Actor = actor;
            result = await op.ExecuteAsync(scope.ServiceProvider, item, input, ct);
        }
        catch (CmsException ex)
        {
            error = ex.Message;
        }
        await FinishAsync(item, error is null ? CmsApprovalStatuses.Executed : CmsApprovalStatuses.Failed, result, error, ct);
    }

    private async Task FinishAsync(CmsApprovalRequest item, string status, object? result, string? error, CancellationToken ct)
    {
        item.Status = status;
        item.Revision++;
        item.ExecutedAtUtc = DateTime.UtcNow;
        item.ResultJson = result is null ? null : Json(result);
        item.Error = error is null ? null : CmsText.Truncate(error, 2000);
        CmsAudit.Add(_db, _access.Context, "approval.execute", "approval", item.Id.ToString(),
            new { operation = item.Operation, title = item.Title, error = item.Error }, outcome: error is null ? CmsAuditOutcomes.Success : CmsAuditOutcomes.Failed);
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>Marks pending requests past their time as expired. Returns how many.</summary>
    public static async Task<int> ExpireDueAsync(IApplicationDbContext db, DateTime nowUtc, CancellationToken ct)
    {
        var due = await db.CmsApprovalRequests.Where(a => a.Status == CmsApprovalStatuses.Pending && a.ExpiresAtUtc <= nowUtc).Take(500).ToListAsync(ct);
        foreach (var item in due)
        {
            item.Status = CmsApprovalStatuses.Expired;
            item.Revision++;
            db.AuditLogs.Add(new AuditLog
            {
                UserEmail = "system", Action = "approval.expire", EntityName = "approval", EntityId = item.Id.ToString(),
                DetailsJson = CmsJson.Serialize(new { operation = item.Operation, title = item.Title }),
                ActorType = CmsActorTypes.System, Outcome = CmsAuditOutcomes.Success, TimestampUtc = nowUtc
            });
        }
        if (due.Count == 0) return 0;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone decided on one of them at the same moment; the next run expires what is still due.
            return 0;
        }
        return due.Count;
    }
}
