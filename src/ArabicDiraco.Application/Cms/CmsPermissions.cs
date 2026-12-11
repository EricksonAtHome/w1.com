using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Cms;

public static class CmsActions
{
    public const string Read = "read", Create = "create", Update = "update", Delete = "delete", Publish = "publish", Manage = "manage";
    public static readonly HashSet<string> All = new(StringComparer.Ordinal) { Read, Create, Update, Delete, Publish, Manage, "*" };
}

/// <summary>Resource keys checked by the permission engine. Collections are <c>collection:&lt;slug&gt;</c>.</summary>
public static class CmsResources
{
    public const string DataSchema = "data.schema";
    public const string SecurityRoles = "security.roles";
    public const string SystemModules = "system.modules";
    public const string SystemAudit = "system.audit";
    public const string SystemMigrations = "system.migrations";
    public const string SecurityApprovals = "security.approvals";
    public const string SecurityDelegations = "security.delegations";
    public const string SecurityGovernance = "security.governance";
    public static string Collection(string slug) => $"collection:{slug}";
}

/// <summary>The permissions of a role, stored as JSON on the role.</summary>
public sealed class CmsPermissionDocument
{
    /// <summary>Everything is allowed (Super Administrator).</summary>
    public bool All { get; set; }
    public List<CmsPermissionRule> Rules { get; set; } = new();
}

/// <summary>
/// Grants actions on resources. <c>resource</c> may be exact (<c>collection:products</c>) or a wildcard
/// (<c>collection:*</c>, <c>*</c>). Scope <c>own</c> limits records to those the user owns; <c>conditions</c> limit
/// records to those whose fields match (attribute-based access); <c>denyRead</c>/<c>denyUpdate</c> hide or lock fields;
/// <c>environments</c> limits the rule to environments such as Development or Staging.
/// </summary>
public sealed class CmsPermissionRule
{
    public string Resource { get; set; } = string.Empty;
    public List<string> Actions { get; set; } = new();
    public string Scope { get; set; } = "all";
    public List<CmsFilter>? Conditions { get; set; }
    public List<string>? DenyRead { get; set; }
    public List<string>? DenyUpdate { get; set; }
    public List<string>? Environments { get; set; }
    /// <summary>Actions this rule allows only with someone else's approval (never read).</summary>
    public List<string>? RequireApproval { get; set; }
}

public sealed class CmsAccessRestriction
{
    public bool OwnOnly { get; init; }
    public List<CmsFilter> Conditions { get; init; } = new();
}

public sealed class CmsAccessDecision
{
    public bool Allowed { get; init; }
    /// <summary>Allowed on every record, without conditions.</summary>
    public bool Unrestricted { get; init; }
    /// <summary>When allowed but not unrestricted: a record qualifies when it meets any one of these.</summary>
    public List<CmsAccessRestriction> Restrictions { get; init; } = new();
    public HashSet<string> DeniedFields { get; init; } = new(StringComparer.Ordinal);
    /// <summary>Allowed only through an approved request.</summary>
    public bool RequiresApproval { get; init; }

    public static readonly CmsAccessDecision Denied = new() { Allowed = false };
    public static readonly CmsAccessDecision Everything = new() { Allowed = true, Unrestricted = true };

    /// <summary>Either decision allows it. A field stays hidden only when both hide it; approval is needed only when both need it.</summary>
    public static CmsAccessDecision Union(CmsAccessDecision a, CmsAccessDecision b)
    {
        if (!a.Allowed) return b;
        if (!b.Allowed) return a;
        // A path that needs no approval wins on its own.
        if (a.RequiresApproval != b.RequiresApproval) return a.RequiresApproval ? b : a;
        var denied = new HashSet<string>(a.DeniedFields, StringComparer.Ordinal);
        denied.IntersectWith(b.DeniedFields);
        var unrestricted = a.Unrestricted || b.Unrestricted;
        return new CmsAccessDecision
        {
            Allowed = true,
            Unrestricted = unrestricted,
            Restrictions = unrestricted ? new List<CmsAccessRestriction>() : a.Restrictions.Concat(b.Restrictions).ToList(),
            DeniedFields = denied,
            RequiresApproval = a.RequiresApproval
        };
    }

    /// <summary>
    /// Both decisions allow it: a record must meet a restriction of each, a field is hidden when either hides it, and
    /// approval is needed when either needs it. Restrictions limited to the user's own records can't be combined
    /// (they would mean different people), so they allow nothing.
    /// </summary>
    public static CmsAccessDecision Intersect(CmsAccessDecision a, CmsAccessDecision b)
    {
        if (!a.Allowed || !b.Allowed) return Denied;
        var denied = new HashSet<string>(a.DeniedFields, StringComparer.Ordinal);
        denied.UnionWith(b.DeniedFields);
        var approval = a.RequiresApproval || b.RequiresApproval;
        if (a.Unrestricted && b.Unrestricted)
            return new CmsAccessDecision { Allowed = true, Unrestricted = true, DeniedFields = denied, RequiresApproval = approval };

        var left = a.Unrestricted ? new List<CmsAccessRestriction> { new() } : a.Restrictions.Where(r => !r.OwnOnly).ToList();
        var right = b.Unrestricted ? new List<CmsAccessRestriction> { new() } : b.Restrictions.Where(r => !r.OwnOnly).ToList();
        var combined = (from x in left from y in right
                        select new CmsAccessRestriction { Conditions = x.Conditions.Concat(y.Conditions).ToList() }).ToList();
        if (combined.Count == 0) return Denied;
        return new CmsAccessDecision { Allowed = true, Restrictions = combined, DeniedFields = denied, RequiresApproval = approval };
    }
}

public static class CmsPermissionEngine
{
    public static readonly string[] Environments = { "Development", "Staging", "Production", "Testing" };

    /// <summary>Actions a rule can put behind approval: those an approval request can carry out.</summary>
    public static readonly string[] ApprovableActions = { CmsActions.Delete, CmsActions.Publish };

    public static bool ResourceMatches(string pattern, string resource)
    {
        if (pattern == "*" || pattern == resource) return true;
        if (pattern.EndsWith(":*", StringComparison.Ordinal) || pattern.EndsWith(".*", StringComparison.Ordinal))
            return resource.StartsWith(pattern[..^1], StringComparison.Ordinal);
        return false;
    }

    private static bool ActionMatches(CmsPermissionRule rule, string action) =>
        rule.Actions.Contains("*") || rule.Actions.Contains(action) ||
        action == CmsActions.Read && rule.Actions.Contains(CmsActions.Manage);

    private static bool NeedsApproval(CmsPermissionRule rule, string action) =>
        action != CmsActions.Read && rule.RequireApproval is { Count: > 0 } list && (list.Contains(action) || list.Contains("*"));

    /// <summary>
    /// Combines all roles of a user: an action is allowed when any role allows it; a field stays hidden only when every
    /// allowing rule hides it. When some allowing rules need approval and others don't, only the others count.
    /// </summary>
    public static CmsAccessDecision Evaluate(IEnumerable<CmsPermissionDocument> documents, string resource, string action, string environment)
    {
        var docs = documents.ToList();
        if (docs.Any(d => d.All)) return CmsAccessDecision.Everything;

        var matching = docs.SelectMany(d => d.Rules)
            .Where(r => ResourceMatches(r.Resource, resource) && ActionMatches(r, action) &&
                        (r.Environments is not { Count: > 0 } || r.Environments.Contains(environment, StringComparer.OrdinalIgnoreCase)))
            .ToList();
        if (matching.Count == 0) return CmsAccessDecision.Denied;

        var direct = matching.Where(r => !NeedsApproval(r, action)).ToList();
        var requiresApproval = direct.Count == 0;
        if (!requiresApproval) matching = direct;

        HashSet<string>? denied = null;
        foreach (var rule in matching)
        {
            var set = new HashSet<string>(rule.DenyRead ?? new List<string>(), StringComparer.Ordinal);
            if (action != CmsActions.Read && rule.DenyUpdate is not null) set.UnionWith(rule.DenyUpdate);
            if (denied is null) denied = set;
            else denied.IntersectWith(set);
        }

        var unrestricted = matching.Any(r => r.Scope != "own" && r.Conditions is not { Count: > 0 });
        return new CmsAccessDecision
        {
            Allowed = true,
            Unrestricted = unrestricted,
            RequiresApproval = requiresApproval,
            DeniedFields = denied ?? new HashSet<string>(StringComparer.Ordinal),
            Restrictions = unrestricted
                ? new List<CmsAccessRestriction>()
                : matching.Select(r => new CmsAccessRestriction { OwnOnly = r.Scope == "own", Conditions = r.Conditions ?? new List<CmsFilter>() }).ToList()
        };
    }

    /// <summary>The records a decision allows, as a filter. Conditions on fields the collection doesn't have allow nothing.</summary>
    public static CmsResolvedFilter ToFilter(CmsAccessDecision decision, IReadOnlyList<CmsField> fields, Guid? userId)
    {
        if (!decision.Allowed) return CmsResolvedFilter.False;
        if (decision.Unrestricted) return CmsResolvedFilter.True;
        var options = new List<CmsResolvedFilter>();
        foreach (var restriction in decision.Restrictions)
        {
            var parts = new List<CmsResolvedFilter>();
            if (restriction.OwnOnly)
            {
                if (userId is null) continue;
                parts.Add(new CmsResolvedFilter
                {
                    Kind = "cond",
                    Condition = CmsQuery.ResolveCondition("ownerId", "equals", System.Text.Json.Nodes.JsonValue.Create(userId.Value.ToString()), fields)
                });
            }
            var valid = true;
            foreach (var condition in restriction.Conditions)
            {
                try { parts.Add(new CmsResolvedFilter { Kind = "cond", Condition = CmsQuery.ResolveCondition(condition.Field ?? string.Empty, condition.Op ?? "equals", condition.Value, fields) }); }
                catch (CmsException) { valid = false; break; }
            }
            if (valid) options.Add(CmsResolvedFilter.All(parts.ToArray()));
        }
        return CmsResolvedFilter.Any(options);
    }

    public static CmsValidationErrors Validate(CmsPermissionDocument document)
    {
        var errors = new CmsValidationErrors();
        if (document.Rules.Count > 200) errors.AddOnce("rules", "A role can have at most 200 rules.");
        for (var i = 0; i < document.Rules.Count; i++)
        {
            var rule = document.Rules[i];
            var p = $"rules.{i}";
            if (string.IsNullOrWhiteSpace(rule.Resource) || rule.Resource.Length > 100)
                errors.AddOnce($"{p}.resource", "Choose a resource.");
            if (rule.Actions.Count == 0 || rule.Actions.Any(a => !CmsActions.All.Contains(a)))
                errors.AddOnce($"{p}.actions", "Choose actions from read, create, update, delete, publish and manage.");
            if (rule.Scope is not ("all" or "own"))
                errors.AddOnce($"{p}.scope", "Scope must be all or own.");
            if (rule.Conditions is { Count: > 20 })
                errors.AddOnce($"{p}.conditions", "A rule can have at most 20 conditions.");
            foreach (var c in rule.Conditions ?? new List<CmsFilter>())
                if (string.IsNullOrWhiteSpace(c.Field) || !CmsQuery.Operators.Contains(c.Op ?? "equals"))
                    errors.AddOnce($"{p}.conditions", "Every condition needs a field and a valid operator.");
            if (rule.Environments?.Any(e => !Environments.Contains(e, StringComparer.OrdinalIgnoreCase)) == true)
                errors.AddOnce($"{p}.environments", "Environments are Development, Staging, Production or Testing.");
            if ((rule.DenyRead?.Count ?? 0) + (rule.DenyUpdate?.Count ?? 0) > 200)
                errors.AddOnce($"{p}.denyRead", "Too many field rules.");
            if (rule.RequireApproval is { Count: > 0 } needs && needs.Any(a => !ApprovableActions.Contains(a)))
                errors.AddOnce($"{p}.requireApproval", "Approval can be required for deleting and publishing.");
        }
        return errors;
    }
}

/// <summary>Roles that exist in every installation. Their keys are fixed; their permissions (except Super Administrator) can be edited.</summary>
public static class CmsBuiltInRoles
{
    public const string SuperAdmin = "super-admin", Administrator = "administrator", ContentManager = "content-manager",
        Editor = "editor", MarketingManager = "marketing-manager", Viewer = "viewer";

    public sealed record Definition(string Key, string Name, string Description, CmsPermissionDocument Permissions);

    private static CmsPermissionRule Rule(string resource, params string[] actions) => new() { Resource = resource, Actions = actions.ToList() };

    public static readonly IReadOnlyList<Definition> All = new List<Definition>
    {
        new(SuperAdmin, "Super Administrator", "Everything, including roles of other administrators.", new CmsPermissionDocument { All = true }),
        new(Administrator, "Administrator", "Everything except changing Super Administrators.",
            new CmsPermissionDocument { Rules = { Rule("*", "*") } }),
        new(ContentManager, "Content Manager", "All content, and designing collections.",
            new CmsPermissionDocument { Rules = {
                Rule("collection:*", CmsActions.Read, CmsActions.Create, CmsActions.Update, CmsActions.Delete, CmsActions.Publish),
                Rule(CmsResources.DataSchema, CmsActions.Read, CmsActions.Create, CmsActions.Update),
                Rule(CmsResources.SystemAudit, CmsActions.Read),
                Rule(CmsResources.SecurityDelegations, CmsActions.Create) } }),
        new(Editor, "Editor", "Create, edit, publish and delete content.",
            new CmsPermissionDocument { Rules = {
                Rule("collection:*", CmsActions.Read, CmsActions.Create, CmsActions.Update, CmsActions.Delete, CmsActions.Publish),
                Rule(CmsResources.DataSchema, CmsActions.Read) } }),
        new(MarketingManager, "Marketing Manager", "Edit and publish existing content.",
            new CmsPermissionDocument { Rules = {
                Rule("collection:*", CmsActions.Read, CmsActions.Update, CmsActions.Publish),
                Rule(CmsResources.DataSchema, CmsActions.Read) } }),
        new(Viewer, "Viewer", "Read content only.",
            new CmsPermissionDocument { Rules = {
                Rule("collection:*", CmsActions.Read),
                Rule(CmsResources.DataSchema, CmsActions.Read) } }),
    };

    /// <summary>The role a user gets when nobody assigned roles to them, from their account role.</summary>
    public static string? DefaultFor(UserRole? role) => role switch
    {
        UserRole.SuperAdmin => SuperAdmin,
        UserRole.Admin => Administrator,
        UserRole.Editor => Editor,
        _ => null
    };
}

/// <summary>Records refused permission checks as security events, outside the request's own unit of work.</summary>
public interface ICmsSecurityEventSink
{
    Task AccessDeniedAsync(ICmsRequestContext context, string resource, string action, string? reason, CancellationToken ct);
}

/// <summary>
/// Answers "may the current actor do this?" for every operation, whichever way it arrives: the admin, the API, an
/// approved request, an AI agent or an automation. Combines the actor's roles (temporary ones until they end), the
/// delegations they received (while the delegator still has the access), and approval rules. Results are kept for the
/// request.
/// </summary>
public sealed class CmsAccessService
{
    private readonly IApplicationDbContext _db;
    private readonly ICmsRequestContext _context;
    private readonly ICmsSecurityEventSink? _events;
    private List<(string Key, CmsPermissionDocument Permissions)>? _roles;
    private List<(CmsAccessGrant Grant, CmsPermissionDocument Permissions)>? _grants;
    private readonly Dictionary<Guid, List<CmsPermissionDocument>> _delegators = new();
    private readonly Dictionary<string, CmsAccessDecision> _decisions = new(StringComparer.Ordinal);

    public CmsAccessService(IApplicationDbContext db, ICmsRequestContext context, ICmsSecurityEventSink? events = null)
    {
        _db = db;
        _context = context;
        _events = events;
    }

    public ICmsRequestContext Context => _context;

    public Guid RequireUserId() => _context.IsAuthenticated && _context.UserId is { } id ? id : throw CmsException.Unauthenticated();

    /// <summary>The user's roles: assigned roles that haven't ended, or the default for their account role. Super Administrator accounts always keep that role.</summary>
    public async Task<IReadOnlyList<(string Key, CmsPermissionDocument Permissions)>> GetRolesAsync(CancellationToken ct)
    {
        if (_roles is not null) return _roles;
        if (!_context.IsAuthenticated || _context.UserId is not { } userId) return _roles = new List<(string, CmsPermissionDocument)>();
        return _roles = await LoadRolesAsync(_db, userId, _context.Role, DateTime.UtcNow, ct);
    }

    /// <summary>Roles of any user, as the engine sees them at <paramref name="now"/>.</summary>
    public static async Task<List<(string Key, CmsPermissionDocument Permissions)>> LoadRolesAsync(
        IApplicationDbContext db, Guid userId, UserRole? accountRole, DateTime now, CancellationToken ct)
    {
        var roles = new List<(string, CmsPermissionDocument)>();
        var assigned = await (from ur in db.CmsUserRoles.AsNoTracking()
                              join r in db.CmsRoles.AsNoTracking() on ur.RoleId equals r.Id
                              where ur.UserId == userId && (ur.ExpiresAtUtc == null || ur.ExpiresAtUtc > now)
                              select new { r.Key, r.PermissionsJson, ur.ExpiresAtUtc }).ToListAsync(ct);

        var keys = assigned.Select(a => a.Key).ToList();
        foreach (var role in assigned.GroupBy(a => a.Key).Select(g => g.First()))
            roles.Add((role.Key, ParsePermissions(role.Key, role.PermissionsJson)));

        // Temporary roles come on top of the account's default role; permanent assignments replace it.
        var defaultKey = CmsBuiltInRoles.DefaultFor(accountRole);
        var add = new List<string>();
        if (!assigned.Any(a => a.ExpiresAtUtc == null) && defaultKey is not null && !keys.Contains(defaultKey)) add.Add(defaultKey);
        if (accountRole == UserRole.SuperAdmin && !keys.Contains(CmsBuiltInRoles.SuperAdmin) && !add.Contains(CmsBuiltInRoles.SuperAdmin)) add.Add(CmsBuiltInRoles.SuperAdmin);

        foreach (var key in add)
        {
            var stored = await db.CmsRoles.AsNoTracking().Where(r => r.Key == key).Select(r => r.PermissionsJson).FirstOrDefaultAsync(ct);
            roles.Add((key, stored is null
                ? CmsBuiltInRoles.All.First(r => r.Key == key).Permissions
                : ParsePermissions(key, stored)));
        }
        return roles;
    }

    /// <summary>Delegations the current user received that are active now.</summary>
    public async Task<IReadOnlyList<(CmsAccessGrant Grant, CmsPermissionDocument Permissions)>> GetGrantsAsync(CancellationToken ct)
    {
        if (_grants is not null) return _grants;
        if (!_context.IsAuthenticated || _context.UserId is not { } userId) return _grants = new List<(CmsAccessGrant, CmsPermissionDocument)>();
        var now = DateTime.UtcNow;
        var grants = await _db.CmsAccessGrants.AsNoTracking()
            .Where(g => g.UserId == userId && g.RevokedAtUtc == null && g.StartsAtUtc <= now && g.ExpiresAtUtc > now)
            .ToListAsync(ct);
        return _grants = grants.Select(g => (g, CmsJson.Deserialize(g.PermissionsJson, new CmsPermissionDocument()))).ToList();
    }

    private async Task<List<CmsPermissionDocument>> DelegatorDocumentsAsync(Guid delegatorId, CancellationToken ct)
    {
        if (_delegators.TryGetValue(delegatorId, out var docs)) return docs;
        var account = await _db.Users.AsNoTracking().Where(u => u.Id == delegatorId)
            .Select(u => new { u.Role, u.Status, u.IsDeleted }).FirstOrDefaultAsync(ct);
        docs = account is null || account.IsDeleted || account.Status != UserStatus.Active
            ? new List<CmsPermissionDocument>()
            : (await LoadRolesAsync(_db, delegatorId, account.Role, DateTime.UtcNow, ct)).Select(r => r.Permissions).ToList();
        return _delegators[delegatorId] = docs;
    }

    public static CmsPermissionDocument ParsePermissions(string key, string json) =>
        key == CmsBuiltInRoles.SuperAdmin
            ? new CmsPermissionDocument { All = true }
            : CmsJson.Deserialize(json, new CmsPermissionDocument());

    public async Task<CmsAccessDecision> DecideAsync(string resource, string action, CancellationToken ct)
    {
        var cacheKey = $"{resource}|{action}";
        if (_decisions.TryGetValue(cacheKey, out var cached)) return cached;
        var roles = await GetRolesAsync(ct);
        var decision = CmsPermissionEngine.Evaluate(roles.Select(r => r.Permissions), resource, action, _context.Environment);

        if (!decision.Unrestricted || decision.RequiresApproval || decision.DeniedFields.Count > 0)
        {
            foreach (var (grant, permissions) in await GetGrantsAsync(ct))
            {
                var lent = CmsPermissionEngine.Evaluate(new[] { new CmsPermissionDocument { Rules = permissions.Rules } }, resource, action, _context.Environment);
                if (!lent.Allowed) continue;
                var own = CmsPermissionEngine.Evaluate(await DelegatorDocumentsAsync(grant.GrantedById, ct), resource, action, _context.Environment);
                decision = CmsAccessDecision.Union(decision, CmsAccessDecision.Intersect(lent, own));
            }
        }

        _decisions[cacheKey] = decision;
        return decision;
    }

    /// <summary>Allowed now, without needing an approval first.</summary>
    public async Task<bool> CanAsync(string resource, string action, CancellationToken ct)
    {
        var decision = await DecideAsync(resource, action, ct);
        return decision.Allowed && (!decision.RequiresApproval || ApprovalCovers(resource, action));
    }

    /// <summary>Allowed at all, possibly only with approval.</summary>
    public async Task<bool> CanRequestAsync(string resource, string action, CancellationToken ct) =>
        (await DecideAsync(resource, action, ct)).Allowed;

    /// <summary>The approved request being carried out covers this resource and action.</summary>
    public bool ApprovalCovers(string resource, string action) =>
        _context.Approval is { } approval && approval.Action == action && CmsPermissionEngine.ResourceMatches(approval.Resource, resource);

    /// <summary>Stops an action that is allowed only with approval, unless an approved request covers it.</summary>
    public void EnsureApproved(CmsAccessDecision decision, string resource, string action)
    {
        if (decision.RequiresApproval && !ApprovalCovers(resource, action))
            throw ApprovalRequired(resource, action);
    }

    public static CmsException ApprovalRequired(string resource, string action) =>
        new(403, "APPROVAL_REQUIRED", "This needs someone else's approval first. Send it for approval.", new { resource, action });

    public async Task<CmsAccessDecision> RequireAsync(string resource, string action, CancellationToken ct)
    {
        RequireUserId();
        var decision = await DecideAsync(resource, action, ct);
        if (!decision.Allowed)
        {
            if (_events is not null) await _events.AccessDeniedAsync(_context, resource, action, null, ct);
            throw CmsException.Forbidden();
        }
        EnsureApproved(decision, resource, action);
        return decision;
    }

    public async Task<bool> IsSuperAdminAsync(CancellationToken ct) =>
        (await GetRolesAsync(ct)).Any(r => r.Key == CmsBuiltInRoles.SuperAdmin);
}
