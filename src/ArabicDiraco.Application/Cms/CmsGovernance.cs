using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Cms;

/// <summary>
/// Impact classes for execution governance (DIRACO 3.0 §20). Every operation that can wait for approval declares one;
/// the policy says how many different people must approve each class. Floors are fixed here and can't be lowered from
/// the admin: critical operations always need two people besides the one who asked.
/// </summary>
public static class CmsImpact
{
    public const string Low = "low", Medium = "medium", High = "high", Critical = "critical";
    public static readonly IReadOnlyList<string> All = new[] { Low, Medium, High, Critical };
    public const int MaxApprovers = 3;

    public static bool IsValid(string? impact) => impact is not null && All.Contains(impact);

    /// <summary>The fewest approvers the policy may ask for.</summary>
    public static int Floor(string impact) => impact == Critical ? 2 : 1;

    /// <summary>What applies when nobody changed the policy.</summary>
    public static int Default(string impact) => Floor(impact);

    public static int Rank(string impact) => impact switch { Low => 0, Medium => 1, High => 2, Critical => 3, _ => 1 };

    /// <summary>
    /// The class of a direct action on a resource. Direct actions are controlled by roles; a role can make any of them
    /// wait for approval (a rule's requireApproval), and they then use the policy of this class.
    /// </summary>
    public static string ForAction(string action) => action switch
    {
        CmsActions.Read => Low,
        CmsActions.Create or CmsActions.Update => Medium,
        CmsActions.Publish or CmsActions.Manage => High,
        CmsActions.Delete => High,
        _ => Medium
    };

    public static string Describe(string impact) => impact switch
    {
        Low => "Read information, generate reports, search records, analyze documentation.",
        Medium => "Create drafts, prepare configurations and workflow proposals, update approved non-critical content.",
        High => "Change permissions, approve financial postings, change legal entity configuration, publish critical content, put a product live.",
        Critical => "Execute payments, transfer funds, delete important records, change identity security policies, irreversible operations.",
        _ => string.Empty
    };

    /// <summary>The approvers the policy asks for now, never below the floor.</summary>
    public static async Task<int> RequiredApproversAsync(IApplicationDbContext db, string impact, CancellationToken ct)
    {
        if (!IsValid(impact)) impact = Medium;
        var stored = await db.CmsGovernanceRules.AsNoTracking().Where(r => r.Impact == impact)
            .Select(r => (int?)r.RequiredApprovers).FirstOrDefaultAsync(ct);
        return Math.Clamp(stored ?? Default(impact), Floor(impact), MaxApprovers);
    }
}

public sealed record CmsGovernanceRuleDto(string Impact, int RequiredApprovers, int Floor, int Max, string Description, DateTime? UpdatedAtUtc);
public sealed record CmsGovernanceOperationDto(string Key, string Label, string Kind, string Impact, int RequiredApprovers);
public sealed record CmsGovernanceActionDto(string Action, string Impact);
public sealed record CmsGovernancePolicyDto(
    List<CmsGovernanceRuleDto> Rules, List<CmsGovernanceOperationDto> Operations, List<CmsGovernanceActionDto> Actions, bool CanManage);

public sealed class CmsGovernanceUpdateRequest
{
    public string Impact { get; set; } = string.Empty;
    public int RequiredApprovers { get; set; }
    public string? Reason { get; set; }
}

/// <summary>Applied at once (stricter), or the approval request that waits before it is applied (looser).</summary>
public sealed record CmsGovernanceUpdateResult(bool Applied, CmsGovernancePolicyDto Policy, CmsApprovalDto? Approval);

/// <summary>Reads and changes the execution governance policy. Making it stricter applies at once; making it looser is itself a critical operation.</summary>
public sealed class CmsGovernanceService
{
    public const string LowerOperationKey = "governance.policy.lower";

    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;
    private readonly IServiceProvider _services;

    public CmsGovernanceService(IApplicationDbContext db, CmsAccessService access, IServiceProvider services)
    {
        _db = db;
        _access = access;
        _services = services;
    }

    public async Task<CmsGovernancePolicyDto> GetAsync(CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SecurityGovernance, CmsActions.Read, ct);
        return await BuildAsync(ct);
    }

    private async Task<CmsGovernancePolicyDto> BuildAsync(CancellationToken ct)
    {
        var stored = await _db.CmsGovernanceRules.AsNoTracking().ToListAsync(ct);
        var rules = new List<CmsGovernanceRuleDto>();
        var required = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var impact in CmsImpact.All)
        {
            var row = stored.FirstOrDefault(r => r.Impact == impact);
            var value = Math.Clamp(row?.RequiredApprovers ?? CmsImpact.Default(impact), CmsImpact.Floor(impact), CmsImpact.MaxApprovers);
            required[impact] = value;
            rules.Add(new CmsGovernanceRuleDto(impact, value, CmsImpact.Floor(impact), CmsImpact.MaxApprovers, CmsImpact.Describe(impact),
                row?.UpdatedAtUtc ?? row?.CreatedAtUtc));
        }
        var operations = _services.GetServices<ICmsApprovalOperation>()
            .Select(o => new CmsGovernanceOperationDto(o.Key, o.Label, o.Kind, o.Impact, required.TryGetValue(o.Impact, out var n) ? n : 1))
            .OrderByDescending(o => CmsImpact.Rank(o.Impact)).ThenBy(o => o.Label, StringComparer.Ordinal).ToList();
        var actions = new[] { CmsActions.Read, CmsActions.Create, CmsActions.Update, CmsActions.Publish, CmsActions.Manage, CmsActions.Delete }
            .Select(a => new CmsGovernanceActionDto(a, CmsImpact.ForAction(a))).ToList();
        var canManage = await _access.CanAsync(CmsResources.SecurityGovernance, CmsActions.Manage, ct);
        return new CmsGovernancePolicyDto(rules, operations, actions, canManage);
    }

    private static void Validate(string impact, int approvers)
    {
        if (!CmsImpact.IsValid(impact))
            throw CmsException.Invalid("Choose low, medium, high or critical.", new CmsValidationErrors { ["impact"] = "Unknown impact class." });
        var floor = CmsImpact.Floor(impact);
        if (approvers < floor || approvers > CmsImpact.MaxApprovers)
            throw CmsException.Invalid($"{Capital(impact)} operations need between {floor} and {CmsImpact.MaxApprovers} approvers.",
                new CmsValidationErrors { ["requiredApprovers"] = $"Between {floor} and {CmsImpact.MaxApprovers}." });
    }

    private static string Capital(string value) => value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value[1..];

    public async Task<CmsGovernanceUpdateResult> UpdateAsync(CmsGovernanceUpdateRequest request, CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SecurityGovernance, CmsActions.Manage, ct);
        var impact = request.Impact?.Trim() ?? string.Empty;
        Validate(impact, request.RequiredApprovers);
        var current = await CmsImpact.RequiredApproversAsync(_db, impact, ct);
        if (request.RequiredApprovers == current) return new CmsGovernanceUpdateResult(true, await BuildAsync(ct), null);

        if (request.RequiredApprovers > current)
        {
            await ApplyAsync(impact, request.RequiredApprovers, request.Reason, ct);
            return new CmsGovernanceUpdateResult(true, await BuildAsync(ct), null);
        }

        // Fewer approvers weakens a security control: that waits until other people approve it (a critical operation).
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw CmsException.Invalid("Say why fewer approvers are enough.", new CmsValidationErrors { ["reason"] = "Say why fewer approvers are enough." });
        var approval = await _services.GetRequiredService<CmsApprovalService>().CreateAsync(new CmsApprovalCreateRequest
        {
            Operation = LowerOperationKey,
            Input = new JsonObject { ["impact"] = impact, ["requiredApprovers"] = request.RequiredApprovers },
            Reason = request.Reason
        }, ct);
        return new CmsGovernanceUpdateResult(false, await BuildAsync(ct), approval);
    }

    /// <summary>Stores the number of approvers for a class. Checks the permission again, so an approved request runs with the requester's own access.</summary>
    internal async Task<object> ApplyAsync(string impact, int approvers, string? reason, CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SecurityGovernance, CmsActions.Manage, ct);
        Validate(impact, approvers);
        var before = await CmsImpact.RequiredApproversAsync(_db, impact, ct);
        var row = await _db.CmsGovernanceRules.FirstOrDefaultAsync(r => r.Impact == impact, ct);
        if (row is null)
        {
            row = new CmsGovernanceRule { Impact = impact };
            _db.CmsGovernanceRules.Add(row);
        }
        row.RequiredApprovers = approvers;
        row.UpdatedById = _access.Context.UserId;
        row.UpdatedAtUtc = DateTime.UtcNow;
        CmsAudit.Add(_db, _access.Context, "governance.policy.update", "governance", impact,
            new { impact, reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim() },
            new { requiredApprovers = before }, new { requiredApprovers = approvers });
        await _db.SaveChangesAsync(ct);
        return new { impact, before, after = approvers };
    }

    /// <summary>Describes a request for fewer approvers, as the requester.</summary>
    internal async Task<CmsApprovalPlan> PlanLowerAsync(string impact, int approvers, CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SecurityGovernance, CmsActions.Manage, ct);
        Validate(impact, approvers);
        var current = await CmsImpact.RequiredApproversAsync(_db, impact, ct);
        if (approvers >= current) throw CmsException.Invalid("This is not fewer approvers than now; change it directly.");
        return new CmsApprovalPlan(CmsResources.SecurityGovernance, CmsActions.Manage,
            $"Fewer approvers for {impact} operations: {current} → {approvers}",
            $"{Capital(impact)} operations ({CmsImpact.Describe(impact)}) would need {approvers} approver{(approvers == 1 ? "" : "s")} instead of {current}.",
            new { impact, requiredApprovers = current }, new { impact, requiredApprovers = approvers });
    }
}

/// <summary>Lowers the number of approvers for an impact class, once approved. This weakens a control, so it is critical itself.</summary>
public sealed class CmsGovernanceLowerApprovalOperation : ICmsApprovalOperation
{
    public string Key => CmsGovernanceService.LowerOperationKey;
    public string Label => "Lower the approvers needed for an impact class";
    public string Impact => CmsImpact.Critical;

    private static (string Impact, int Approvers) Read(JsonObject input)
    {
        var impact = CmsApprovalOperations.RequiredString(input, "impact", 16);
        var approvers = CmsJson.TryNumber(input["requiredApprovers"], out var n) && n == Math.Floor(n) ? (int)n
            : throw CmsException.Invalid("The request needs 'requiredApprovers'.");
        return (impact, approvers);
    }

    public Task<CmsApprovalPlan> PrepareAsync(IServiceProvider services, JsonObject input, CancellationToken ct)
    {
        var (impact, approvers) = Read(input);
        return services.GetRequiredService<CmsGovernanceService>().PlanLowerAsync(impact, approvers, ct);
    }

    public async Task<object?> ExecuteAsync(IServiceProvider services, CmsApprovalRequest request, JsonObject input, CancellationToken ct)
    {
        var (impact, approvers) = Read(input);
        return await services.GetRequiredService<CmsGovernanceService>().ApplyAsync(impact, approvers, request.Reason, ct);
    }
}
