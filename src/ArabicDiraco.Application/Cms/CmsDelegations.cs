using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Cms;

public sealed class CmsDelegationRequest
{
    public Guid UserId { get; set; }
    public List<CmsPermissionRule> Rules { get; set; } = new();
    public DateTime? StartsAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public string Reason { get; set; } = string.Empty;
}

/// <summary>A delegation. <c>BackedByDelegator</c> is false when the person who gave it no longer has some of this access; those parts don't count.</summary>
public sealed record CmsDelegationDto(
    Guid Id, Guid UserId, string? UserEmail, Guid GrantedById, string? GrantedByEmail, List<CmsPermissionRule> Rules,
    string Reason, DateTime StartsAtUtc, DateTime ExpiresAtUtc, DateTime? RevokedAtUtc, string Status, bool CanRevoke,
    bool BackedByDelegator);

/// <summary>
/// Delegations: a user lends some of their own permissions to someone else until a date. The engine counts them only
/// while the delegator still has the same access, and they can't be passed on again.
/// </summary>
public sealed class CmsDelegationService
{
    public const int MaxDays = 90;

    /// <summary>Access that can never be lent: managing people's access, approvals, modules and everything at once.</summary>
    private static readonly string[] NeverDelegated =
    {
        CmsResources.SecurityRoles, CmsResources.SecurityApprovals, CmsResources.SecurityDelegations, CmsResources.SystemModules,
        CmsResources.SecurityGovernance
    };

    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;

    public CmsDelegationService(IApplicationDbContext db, CmsAccessService access)
    {
        _db = db;
        _access = access;
    }

    /// <summary>mine: given or received by me; all: every delegation (needs delegations:read).</summary>
    public async Task<List<CmsDelegationDto>> ListAsync(string? scope, CancellationToken ct)
    {
        var userId = _access.RequireUserId();
        var query = _db.CmsAccessGrants.AsNoTracking();
        if (scope == "all")
        {
            if (!await _access.CanAsync(CmsResources.SecurityDelegations, CmsActions.Read, ct)) throw CmsException.Forbidden();
        }
        else query = query.Where(g => g.UserId == userId || g.GrantedById == userId);
        var grants = await query.OrderByDescending(g => g.CreatedAtUtc).Take(300).ToListAsync(ct);
        return await ToDtosAsync(grants, ct);
    }

    private async Task<List<CmsDelegationDto>> ToDtosAsync(List<CmsAccessGrant> grants, CancellationToken ct)
    {
        var ids = grants.SelectMany(g => new[] { g.UserId, g.GrantedById }).Distinct().ToList();
        var people = await _db.Users.AsNoTracking().IgnoreQueryFilters().Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.Email, u.Role }).ToDictionaryAsync(u => u.Id, ct);
        var canManage = await _access.CanAsync(CmsResources.SecurityDelegations, CmsActions.Manage, ct);
        var now = DateTime.UtcNow;
        var result = new List<CmsDelegationDto>();
        foreach (var g in grants)
        {
            var rules = CmsJson.Deserialize(g.PermissionsJson, new CmsPermissionDocument()).Rules;
            var status = g.RevokedAtUtc is not null ? "revoked" : g.ExpiresAtUtc <= now ? "expired" : g.StartsAtUtc > now ? "scheduled" : "active";
            var backed = true;
            if (status is "active" or "scheduled" && people.TryGetValue(g.GrantedById, out var delegator))
            {
                var own = (await CmsAccessService.LoadRolesAsync(_db, g.GrantedById, delegator.Role, now, ct)).Select(r => r.Permissions).ToList();
                backed = rules.All(rule => rule.Actions.All(action => Backed(own, rule.Resource, action)));
            }
            result.Add(new CmsDelegationDto(g.Id, g.UserId, people.GetValueOrDefault(g.UserId)?.Email, g.GrantedById,
                people.GetValueOrDefault(g.GrantedById)?.Email, rules, g.Reason, g.StartsAtUtc, g.ExpiresAtUtc, g.RevokedAtUtc, status,
                status is "active" or "scheduled" && (g.GrantedById == _access.Context.UserId || canManage), backed));
        }
        return result;
    }

    /// <summary>The delegator holds this action on the resource without "own records" limits (concrete resources only).</summary>
    private bool Backed(IReadOnlyList<CmsPermissionDocument> own, string resource, string action)
    {
        var decision = CmsPermissionEngine.Evaluate(own, resource, action, _access.Context.Environment);
        return decision.Allowed && (decision.Unrestricted || decision.Restrictions.All(r => !r.OwnOnly));
    }

    public async Task<CmsDelegationDto> CreateAsync(CmsDelegationRequest request, CancellationToken ct)
    {
        var delegatorId = _access.RequireUserId();
        await _access.RequireAsync(CmsResources.SecurityDelegations, CmsActions.Create, ct);
        var errors = CmsPermissionEngine.Validate(new CmsPermissionDocument { Rules = request.Rules });
        var now = DateTime.UtcNow;
        var starts = (request.StartsAt ?? now).ToUniversalTime();
        var expires = request.ExpiresAt.ToUniversalTime();

        if (request.UserId == delegatorId) errors.AddOnce("userId", "Choose someone else.");
        var grantee = await _db.Users.AsNoTracking().Where(u => u.Id == request.UserId).Select(u => new { u.Email, u.Status }).FirstOrDefaultAsync(ct);
        if (grantee is null) errors.AddOnce("userId", "Choose a person.");
        else if (grantee.Status != UserStatus.Active) errors.AddOnce("userId", "This account is not active.");
        if (request.Rules.Count == 0) errors.AddOnce("rules", "Choose what to lend.");
        if (request.Rules.Count > 20) errors.AddOnce("rules", "Lend at most 20 rules at once.");
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 500) errors.AddOnce("reason", "Say why, in at most 500 characters.");
        if (expires <= now || expires <= starts) errors.AddOnce("expiresAt", "Choose an end date in the future.");
        else if (expires > starts.AddDays(MaxDays)) errors.AddOnce("expiresAt", $"A delegation can last at most {MaxDays} days.");
        if (starts < now.AddMinutes(-5)) errors.AddOnce("startsAt", "The start can't be in the past.");

        var own = (await _access.GetRolesAsync(ct)).Select(r => r.Permissions).ToList();
        for (var i = 0; i < request.Rules.Count; i++)
        {
            var rule = request.Rules[i];
            rule.RequireApproval = null;
            if (rule.Resource == "*" || rule.Resource.Contains('*', StringComparison.Ordinal) && rule.Resource != "collection:*")
                errors.AddOnce($"rules.{i}.resource", "Lend a specific resource, or all collections.");
            else if (NeverDelegated.Any(n => CmsPermissionEngine.ResourceMatches(rule.Resource, n) || CmsPermissionEngine.ResourceMatches(n, rule.Resource)))
                errors.AddOnce($"rules.{i}.resource", "Access to roles, approvals, delegations and modules can't be lent.");
            else if (rule.Actions.Contains("*"))
                errors.AddOnce($"rules.{i}.actions", "Choose specific actions.");
            else if (rule.Actions.Any(a => !Backed(own, rule.Resource == "collection:*" ? "collection:*" : rule.Resource, a)))
                errors.AddOnce($"rules.{i}.actions", "You can only lend access you have yourself, for all records.");
        }
        if (errors.Count > 0) throw CmsException.Invalid("Check the delegation.", errors);

        var document = new CmsPermissionDocument { Rules = request.Rules };
        var grant = new CmsAccessGrant
        {
            UserId = request.UserId,
            GrantedById = delegatorId,
            PermissionsJson = CmsJson.Serialize(document),
            Reason = request.Reason.Trim(),
            StartsAtUtc = starts,
            ExpiresAtUtc = expires
        };
        _db.CmsAccessGrants.Add(grant);
        CmsAudit.Add(_db, _access.Context, "security.delegation.create", "security.delegation", grant.Id.ToString(),
            new { to = grantee!.Email, reason = grant.Reason, startsAtUtc = starts, expiresAtUtc = expires }, null, document);
        await _db.SaveChangesAsync(ct);
        return (await ToDtosAsync(new List<CmsAccessGrant> { grant }, ct))[0];
    }

    public async Task<CmsDelegationDto> RevokeAsync(Guid id, CancellationToken ct)
    {
        var userId = _access.RequireUserId();
        var grant = await _db.CmsAccessGrants.FirstOrDefaultAsync(g => g.Id == id, ct) ?? throw CmsException.NotFound("The delegation");
        if (grant.GrantedById != userId && !await _access.CanAsync(CmsResources.SecurityDelegations, CmsActions.Manage, ct))
            throw CmsException.Forbidden("Only the person who gave it, or someone who manages delegations, can revoke it.");
        if (grant.RevokedAtUtc is not null) throw CmsException.Conflict("ALREADY_REVOKED", "This delegation was already revoked.");
        grant.RevokedAtUtc = DateTime.UtcNow;
        grant.RevokedById = userId;
        CmsAudit.Add(_db, _access.Context, "security.delegation.revoke", "security.delegation", grant.Id.ToString(),
            new { reason = grant.Reason }, new { status = "active" }, new { status = "revoked" });
        await _db.SaveChangesAsync(ct);
        return (await ToDtosAsync(new List<CmsAccessGrant> { grant }, ct))[0];
    }
}
