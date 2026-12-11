using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Cms;

public static class CmsPlatform
{
    /// <summary>Version of the platform core. Modules declare the lowest core version they work with.</summary>
    public const string CoreVersion = "1.0.0";
}

public sealed class CmsResourceDefinition
{
    public string Key { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public string Group { get; init; } = string.Empty;
    public IReadOnlyList<string> Actions { get; init; } = Array.Empty<string>();
}

/// <summary>An admin menu entry contributed by a module. Shown only to users allowed <see cref="Action"/> on <see cref="Resource"/>.</summary>
public sealed class CmsNavItem
{
    public string Label { get; init; } = string.Empty;
    public string Path { get; init; } = string.Empty;
    public string Icon { get; init; } = "box";
    public string Group { get; init; } = "system";
    public string Resource { get; init; } = string.Empty;
    public string Action { get; init; } = CmsActions.Read;
    public string? Keywords { get; init; }
}

public sealed class CmsModuleDefinition
{
    public string Key { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Version { get; init; } = "1.0.0";
    /// <summary>Lowest platform core version the module works with.</summary>
    public string RequiresCore { get; init; } = "1.0.0";
    /// <summary>Other modules this one needs, with their lowest version.</summary>
    public IReadOnlyDictionary<string, string> Dependencies { get; init; } = new Dictionary<string, string>();
    public bool CanDisable { get; init; } = true;
    public bool EnabledByDefault { get; init; } = true;
    public IReadOnlyList<CmsResourceDefinition> Resources { get; init; } = Array.Empty<CmsResourceDefinition>();
    public IReadOnlyList<CmsNavItem> Navigation { get; init; } = Array.Empty<CmsNavItem>();
    /// <summary>Configuration fields, validated by the field engine.</summary>
    public IReadOnlyList<CmsField> ConfigFields { get; init; } = Array.Empty<CmsField>();
}

/// <summary>
/// A platform module. Modules are compiled into the application and registered with
/// <c>services.AddSingleton&lt;ICmsModule, MyModule&gt;()</c>; nothing is loaded from the database or the internet, so no
/// untrusted code runs on the server. The admin can enable, disable and configure them.
/// </summary>
public interface ICmsModule
{
    CmsModuleDefinition Definition { get; }
    Task OnEnabledAsync(IServiceProvider services, CancellationToken ct) => Task.CompletedTask;
    Task OnDisabledAsync(IServiceProvider services, CancellationToken ct) => Task.CompletedTask;
}

public sealed class CmsCoreModule : ICmsModule
{
    public CmsModuleDefinition Definition { get; } = new()
    {
        Key = "core",
        Name = "Platform core",
        Description = "Module registry, permissions, audit trail and database migrations.",
        Version = CmsPlatform.CoreVersion,
        CanDisable = false,
        Resources = new[]
        {
            new CmsResourceDefinition { Key = CmsResources.SystemModules, Label = "Modules", Group = "System", Actions = new[] { CmsActions.Read, CmsActions.Manage } },
            new CmsResourceDefinition { Key = CmsResources.SystemAudit, Label = "Audit trail", Group = "System", Actions = new[] { CmsActions.Read } },
            new CmsResourceDefinition { Key = CmsResources.SystemMigrations, Label = "Database migrations", Group = "System", Actions = new[] { CmsActions.Read } }
        },
        Navigation = new[]
        {
            new CmsNavItem { Label = "Modules", Path = "/system/modules", Icon = "blocks", Group = "system", Resource = CmsResources.SystemModules, Keywords = "extensions plugins enable disable configure migrations database" }
        }
    };
}

public sealed class CmsDataModule : ICmsModule
{
    public CmsModuleDefinition Definition { get; } = new()
    {
        Key = "data",
        Name = "Data engine",
        Description = "Collections you design in the admin, with validation, relationships, versions and an API.",
        Version = "1.0.0",
        Dependencies = new Dictionary<string, string> { ["core"] = "1.0.0", ["security"] = "1.0.0" },
        Resources = new[]
        {
            new CmsResourceDefinition { Key = CmsResources.DataSchema, Label = "Collection design", Group = "Data", Actions = new[] { CmsActions.Read, CmsActions.Create, CmsActions.Update, CmsActions.Delete } },
            new CmsResourceDefinition { Key = "collection:*", Label = "All collections", Group = "Data", Actions = new[] { CmsActions.Read, CmsActions.Create, CmsActions.Update, CmsActions.Delete, CmsActions.Publish } }
        },
        Navigation = new[]
        {
            new CmsNavItem { Label = "Collections", Path = "/data", Icon = "database", Group = "data", Resource = CmsResources.DataSchema, Keywords = "data collections schema fields records" }
        },
        ConfigFields = new List<CmsField>
        {
            new() { Name = "maxCollections", Label = "Maximum collections", Type = CmsFieldTypes.Number, Integer = true, Min = 1, Max = 1000, DefaultValue = JsonValue.Create(200) },
            new() { Name = "maxFieldsPerCollection", Label = "Maximum fields per collection", Type = CmsFieldTypes.Number, Integer = true, Min = 1, Max = 500, DefaultValue = JsonValue.Create(200) },
            new() { Name = "lockMinutes", Label = "Editing lock (minutes)", Description = "How long a record stays locked for others after the editor's last sign of activity.", Type = CmsFieldTypes.Number, Integer = true, Min = 1, Max = 60, DefaultValue = JsonValue.Create(2) }
        }
    };
}

public sealed class CmsSecurityModule : ICmsModule
{
    public CmsModuleDefinition Definition { get; } = new()
    {
        Key = "security",
        Name = "Security center",
        Description = "Roles, permissions per resource, collection, field and record, temporary roles, delegations, approvals, and the execution governance policy (impact classes and dual authorization).",
        Version = "1.2.0",
        Dependencies = new Dictionary<string, string> { ["core"] = "1.0.0" },
        CanDisable = false,
        Resources = new[]
        {
            new CmsResourceDefinition { Key = CmsResources.SecurityRoles, Label = "Roles and permissions", Group = "Security", Actions = new[] { CmsActions.Read, CmsActions.Manage } },
            new CmsResourceDefinition { Key = CmsResources.SecurityApprovals, Label = "All approval requests", Group = "Security", Actions = new[] { CmsActions.Read, CmsActions.Manage } },
            new CmsResourceDefinition { Key = CmsResources.SecurityDelegations, Label = "Delegations", Group = "Security", Actions = new[] { CmsActions.Read, CmsActions.Create, CmsActions.Manage } },
            new CmsResourceDefinition { Key = CmsResources.SecurityGovernance, Label = "Execution governance policy", Group = "Security", Actions = new[] { CmsActions.Read, CmsActions.Manage } }
        },
        Navigation = new[]
        {
            new CmsNavItem { Label = "Roles & permissions", Path = "/security/roles", Icon = "shield", Group = "people", Resource = CmsResources.SecurityRoles, Keywords = "security roles permissions access rbac delegations temporary" },
            // No resource: every signed-in staff member sees their own requests and those they may decide.
            new CmsNavItem { Label = "Approvals", Path = "/security/approvals", Icon = "stamp", Group = "people", Resource = "", Keywords = "approve reject requests four eyes sign-off" },
            new CmsNavItem { Label = "Delegations", Path = "/security/delegations", Icon = "handshake", Group = "people", Resource = CmsResources.SecurityDelegations, Action = CmsActions.Create, Keywords = "lend access holiday cover delegate" },
            new CmsNavItem { Label = "Governance", Path = "/security/governance", Icon = "scale", Group = "people", Resource = CmsResources.SecurityGovernance, Keywords = "impact low medium high critical dual authorization four eyes two approvers policy" }
        }
    };
}

public sealed class CmsModuleStatus
{
    public CmsModuleDefinition Definition { get; init; } = null!;
    public bool Enabled { get; init; }
    public bool Compatible { get; init; }
    public List<string> Problems { get; init; } = new();
    public JsonObject Config { get; init; } = new();
}

/// <summary>Module lifecycle: lists modules, checks compatibility and dependencies, enables, disables and configures them.</summary>
public sealed class CmsModuleService
{
    private readonly IReadOnlyList<ICmsModule> _modules;
    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;
    private readonly IServiceProvider _services;
    private Dictionary<string, CmsModuleStatus>? _statuses;

    public CmsModuleService(IEnumerable<ICmsModule> modules, IApplicationDbContext db, CmsAccessService access, IServiceProvider services)
    {
        _modules = modules.GroupBy(m => m.Definition.Key).Select(g => g.First()).ToList();
        _db = db;
        _access = access;
        _services = services;
    }

    public IReadOnlyList<ICmsModule> Modules => _modules;

    public static bool VersionAtLeast(string version, string minimum) =>
        System.Version.TryParse(version, out var v) && System.Version.TryParse(minimum, out var min) && v >= min;

    public async Task<Dictionary<string, CmsModuleStatus>> GetStatusesAsync(CancellationToken ct)
    {
        if (_statuses is not null) return _statuses;
        var states = await _db.CmsModuleStates.AsNoTracking().ToDictionaryAsync(s => s.Key, ct);
        var byKey = _modules.ToDictionary(m => m.Definition.Key);
        var result = new Dictionary<string, CmsModuleStatus>();

        bool Wanted(CmsModuleDefinition d) =>
            !d.CanDisable || (states.TryGetValue(d.Key, out var s) ? s.Enabled : d.EnabledByDefault);

        foreach (var module in _modules)
        {
            var d = module.Definition;
            var problems = new List<string>();
            if (!VersionAtLeast(CmsPlatform.CoreVersion, d.RequiresCore))
                problems.Add($"Needs platform core {d.RequiresCore} or later (installed: {CmsPlatform.CoreVersion}).");
            foreach (var (dep, min) in d.Dependencies)
            {
                if (!byKey.TryGetValue(dep, out var other)) problems.Add($"Needs module '{dep}', which is not installed.");
                else if (!VersionAtLeast(other.Definition.Version, min)) problems.Add($"Needs '{dep}' {min} or later (installed: {other.Definition.Version}).");
                else if (!Wanted(other.Definition)) problems.Add($"Needs module '{other.Definition.Name}', which is disabled.");
            }

            var stored = states.TryGetValue(d.Key, out var state) ? CmsJson.ParseObject(state.ConfigJson) : new JsonObject();
            var (config, _, _) = CmsDataValidator.Validate(d.ConfigFields, new JsonObject(), stored, skipRequired: true);
            result[d.Key] = new CmsModuleStatus
            {
                Definition = d,
                Compatible = problems.Count == 0,
                Problems = problems,
                Enabled = Wanted(d) && problems.Count == 0,
                Config = config
            };
        }
        return _statuses = result;
    }

    public async Task<bool> IsEnabledAsync(string key, CancellationToken ct) =>
        (await GetStatusesAsync(ct)).TryGetValue(key, out var s) && s.Enabled;

    public async Task<JsonObject> GetConfigAsync(string key, CancellationToken ct) =>
        (await GetStatusesAsync(ct)).TryGetValue(key, out var s) ? s.Config : new JsonObject();

    public async Task<double> GetNumberAsync(string module, string name, double fallback, CancellationToken ct) =>
        CmsJson.TryNumber((await GetConfigAsync(module, ct))[name], out var n) ? n : fallback;

    public async Task<List<CmsModuleStatus>> ListAsync(CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SystemModules, CmsActions.Read, ct);
        return (await GetStatusesAsync(ct)).Values.OrderBy(s => s.Definition.CanDisable).ThenBy(s => s.Definition.Name).ToList();
    }

    public async Task<CmsModuleStatus> UpdateAsync(string key, bool? enabled, JsonObject? config, CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SystemModules, CmsActions.Manage, ct);
        var module = _modules.FirstOrDefault(m => m.Definition.Key == key) ?? throw CmsException.NotFound("The module");
        var d = module.Definition;
        var statuses = await GetStatusesAsync(ct);
        var current = statuses[key];

        if (enabled == false && !d.CanDisable)
            throw CmsException.Conflict("MODULE_REQUIRED", $"{d.Name} is part of the platform and can't be disabled.");
        if (enabled == false)
        {
            var dependents = statuses.Values.Where(s => s.Enabled && s.Definition.Dependencies.ContainsKey(key)).Select(s => s.Definition.Name).ToList();
            if (dependents.Count > 0)
                throw CmsException.Conflict("MODULE_IN_USE", $"Disable {string.Join(", ", dependents)} first: it needs {d.Name}.");
        }
        if (enabled == true)
        {
            var problems = new List<string>();
            if (!VersionAtLeast(CmsPlatform.CoreVersion, d.RequiresCore))
                problems.Add($"It needs platform core {d.RequiresCore} or later.");
            foreach (var dep in d.Dependencies.Keys)
                if (!statuses.TryGetValue(dep, out var s) || !s.Enabled)
                    problems.Add($"Enable '{s?.Definition.Name ?? dep}' first.");
            if (problems.Count > 0)
                throw CmsException.Conflict("MODULE_INCOMPATIBLE", string.Join(" ", problems));
        }

        JsonObject? newConfig = null;
        if (config is not null)
        {
            var (validated, errors, _) = CmsDataValidator.Validate(d.ConfigFields, config, current.Config);
            if (errors.Count > 0) throw CmsException.Invalid("Check the module settings.", errors);
            newConfig = validated;
        }

        var state = await _db.CmsModuleStates.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (state is null)
        {
            state = new CmsModuleState { Key = key, Enabled = current.Enabled, Version = d.Version, ConfigJson = CmsJson.ToJson(current.Config) };
            _db.CmsModuleStates.Add(state);
        }
        var wasEnabled = current.Enabled;
        if (enabled.HasValue) state.Enabled = enabled.Value;
        if (newConfig is not null) state.ConfigJson = CmsJson.ToJson(newConfig);
        state.Version = d.Version;
        state.UpdatedById = _access.RequireUserId();

        CmsAudit.Add(_db, _access.Context, "cms.module.update", "cms.module", key, new
        {
            module = key,
            enabled = enabled,
            configChanged = newConfig is not null
        });
        await _db.SaveChangesAsync(ct);
        _statuses = null;

        if (enabled == true && !wasEnabled) await module.OnEnabledAsync(_services, ct);
        if (enabled == false && wasEnabled) await module.OnDisabledAsync(_services, ct);

        return (await GetStatusesAsync(ct))[key];
    }

    /// <summary>Stops a request to a disabled module.</summary>
    public async Task RequireEnabledAsync(string key, CancellationToken ct)
    {
        if (!await IsEnabledAsync(key, ct))
            throw new CmsException(404, "MODULE_DISABLED", "This module is disabled. An administrator can enable it under System → Modules.");
    }
}

/// <summary>Writes audit rows in the same save as the change they describe.</summary>
public static class CmsAudit
{
    /// <summary>Largest before/after value kept on an audit row; larger values are replaced by a note.</summary>
    public const int MaxValueLength = 32_000;

    public static AuditLog Add(IApplicationDbContext db, ICmsRequestContext context, string action, string entity, string? entityId, object? details,
        object? before = null, object? after = null, string? outcome = null)
    {
        var log = Create(context, action, entity, entityId, details, before, after, outcome);
        db.AuditLogs.Add(log);
        return log;
    }

    public static AuditLog Create(ICmsRequestContext context, string action, string entity, string? entityId, object? details,
        object? before = null, object? after = null, string? outcome = null) => new()
    {
        UserId = context.UserId,
        UserEmail = context.Email ?? (context.UserId is null ? "system" : null),
        Action = action,
        EntityName = entity,
        EntityId = entityId,
        DetailsJson = details is null ? null : CmsJson.Serialize(details),
        IpAddress = context.IpAddress,
        UserAgent = CmsText.Truncate(context.UserAgent, 200),
        TimestampUtc = DateTime.UtcNow,
        ActorType = context.ActorType,
        ActorId = context.ActorId,
        OnBehalfOfUserId = context.OnBehalfOfUserId,
        ApprovalId = context.Approval?.RequestId,
        Outcome = outcome ?? CmsAuditOutcomes.Success,
        BeforeJson = Value(before),
        AfterJson = Value(after)
    };

    private static string? Value(object? value)
    {
        if (value is null) return null;
        var json = value switch
        {
            string s => s,
            JsonNode node => CmsJson.ToJson(node),
            _ => CmsJson.Serialize(value)
        };
        return json.Length <= MaxValueLength ? json : CmsJson.Serialize(new { truncated = true, length = json.Length });
    }
}

public static class CmsAuditOutcomes
{
    public const string Success = "success", Denied = "denied", Failed = "failed";
    public static readonly string[] All = { Success, Denied, Failed };
}
