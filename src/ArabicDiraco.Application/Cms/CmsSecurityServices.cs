using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Cms;

/// <summary>Roles and role assignments.</summary>
public sealed class CmsRoleService
{
    private static readonly HashSet<string> Privileged = new(StringComparer.Ordinal) { CmsBuiltInRoles.SuperAdmin, CmsBuiltInRoles.Administrator };

    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;

    public CmsRoleService(IApplicationDbContext db, CmsAccessService access)
    {
        _db = db;
        _access = access;
    }

    /// <summary>Adds the built-in roles that are missing. Existing roles, including edited built-in ones, are left alone.</summary>
    public static async Task EnsureBuiltInRolesAsync(IApplicationDbContext db, CancellationToken ct)
    {
        var existing = await db.CmsRoles.IgnoreQueryFilters().Select(r => r.Key).ToListAsync(ct);
        var added = false;
        foreach (var role in CmsBuiltInRoles.All.Where(r => !existing.Contains(r.Key)))
        {
            db.CmsRoles.Add(new CmsRole
            {
                Key = role.Key,
                Name = role.Name,
                Description = role.Description,
                PermissionsJson = CmsJson.Serialize(role.Permissions),
                IsSystem = true
            });
            added = true;
        }
        if (added) await db.SaveChangesAsync(ct);
    }

    private async Task<bool> CanEditAsync(CmsRole role, CancellationToken ct) =>
        role.Key != CmsBuiltInRoles.SuperAdmin &&
        (!Privileged.Contains(role.Key) || await _access.IsSuperAdminAsync(ct));

    public async Task<List<CmsRoleDto>> ListAsync(CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SecurityRoles, CmsActions.Read, ct);
        var roles = await _db.CmsRoles.AsNoTracking().OrderByDescending(r => r.IsSystem).ThenBy(r => r.Name).ToListAsync(ct);
        var counts = await _db.CmsUserRoles.AsNoTracking().GroupBy(u => u.RoleId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        var canManage = await _access.CanAsync(CmsResources.SecurityRoles, CmsActions.Manage, ct);
        var result = new List<CmsRoleDto>();
        foreach (var r in roles)
            result.Add(new CmsRoleDto(r.Id, r.Key, r.Name, r.Description, CmsAccessService.ParsePermissions(r.Key, r.PermissionsJson), r.IsSystem,
                canManage && await CanEditAsync(r, ct), counts.GetValueOrDefault(r.Id)));
        return result;
    }

    private async Task<CmsValidationErrors> ValidateAsync(CmsRoleRequest request, CancellationToken ct)
    {
        var errors = CmsPermissionEngine.Validate(request.Permissions);
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 120) errors.AddOnce("name", "Give the role a name of at most 120 characters.");
        if (request.Description is { Length: > 500 }) errors.AddOnce("description", "The description can have at most 500 characters.");
        if (request.Permissions.All) errors.AddOnce("permissions.all", "Only the Super Administrator role has every permission.");
        var grantsEverything = request.Permissions.Rules.Any(r => r.Resource == "*" && (r.Actions.Contains("*") || r.Actions.Contains(CmsActions.Manage)));
        if (grantsEverything && !await _access.IsSuperAdminAsync(ct))
            errors.AddOnce("permissions.rules", "Only Super Administrators can create roles with access to everything.");
        if (request.Permissions.Rules.Any(r => CmsPermissionEngine.ResourceMatches(r.Resource, CmsResources.SecurityRoles) && (r.Actions.Contains(CmsActions.Manage) || r.Actions.Contains("*")))
            && !await _access.IsSuperAdminAsync(ct) && !await _access.CanAsync(CmsResources.SecurityRoles, CmsActions.Manage, ct))
            errors.AddOnce("permissions.rules", "You can't give out role management.");
        return errors;
    }

    public async Task<CmsRoleDto> CreateAsync(CmsRoleRequest request, CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SecurityRoles, CmsActions.Manage, ct);
        var errors = await ValidateAsync(request, ct);
        var key = string.IsNullOrWhiteSpace(request.Key) ? CmsText.Slugify(request.Name) : request.Key.Trim();
        if (!CmsSchemaValidator.IsValidSlug(key)) errors.AddOnce("key", "Use lower-case letters, digits and hyphens for the key.");
        else if (await _db.CmsRoles.IgnoreQueryFilters().AnyAsync(r => r.Key == key, ct)) errors.AddOnce("key", $"There is already a role '{key}'.");
        if (errors.Count > 0) throw CmsException.Invalid("Check the role.", errors);

        var role = new CmsRole
        {
            Key = key,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            PermissionsJson = CmsJson.Serialize(request.Permissions),
            IsSystem = false
        };
        _db.CmsRoles.Add(role);
        CmsAudit.Add(_db, _access.Context, "cms.role.create", "cms.role", role.Id.ToString(), new { role = key, rules = request.Permissions.Rules.Count });
        await _db.SaveChangesAsync(ct);
        return (await ListAsync(ct)).First(r => r.Id == role.Id);
    }

    public async Task<CmsRoleDto> UpdateAsync(Guid id, CmsRoleRequest request, CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SecurityRoles, CmsActions.Manage, ct);
        var role = await _db.CmsRoles.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw CmsException.NotFound("The role");
        if (!await CanEditAsync(role, ct))
            throw CmsException.Forbidden(role.Key == CmsBuiltInRoles.SuperAdmin
                ? "The Super Administrator role always has every permission."
                : "Only Super Administrators can change this role.");
        var errors = await ValidateAsync(request, ct);
        if (errors.Count > 0) throw CmsException.Invalid("Check the role.", errors);

        var before = role.PermissionsJson;
        role.Name = request.Name.Trim();
        role.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        role.PermissionsJson = CmsJson.Serialize(request.Permissions);
        CmsAudit.Add(_db, _access.Context, "cms.role.update", "cms.role", role.Id.ToString(), new
        {
            role = role.Key,
            changes = CmsJsonDiff.Compare(System.Text.Json.Nodes.JsonNode.Parse(before), System.Text.Json.Nodes.JsonNode.Parse(role.PermissionsJson), 50).Select(c => c.Path)
        }, before, role.PermissionsJson);
        await _db.SaveChangesAsync(ct);
        return (await ListAsync(ct)).First(r => r.Id == role.Id);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SecurityRoles, CmsActions.Manage, ct);
        var role = await _db.CmsRoles.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw CmsException.NotFound("The role");
        if (role.IsSystem) throw CmsException.Conflict("SYSTEM_ROLE", "Built-in roles can't be deleted.");
        var assignments = await _db.CmsUserRoles.Where(u => u.RoleId == id).ToListAsync(ct);
        foreach (var a in assignments) _db.CmsUserRoles.Remove(a);
        _db.CmsRoles.Remove(role);
        CmsAudit.Add(_db, _access.Context, "cms.role.delete", "cms.role", role.Id.ToString(), new { role = role.Key, unassigned = assignments.Count });
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>Staff accounts and everyone with assigned roles, optionally filtered by name or e-mail.</summary>
    public async Task<List<CmsUserAccessDto>> ListUsersAsync(string? q, CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SecurityRoles, CmsActions.Read, ct);
        var now = DateTime.UtcNow;
        var roles = await _db.CmsRoles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Key, ct);
        var assignments = await _db.CmsUserRoles.AsNoTracking().Where(a => a.ExpiresAtUtc == null || a.ExpiresAtUtc > now).ToListAsync(ct);
        var assignedIds = assignments.Select(a => a.UserId).Distinct().ToList();
        var staff = new[] { UserRole.SuperAdmin, UserRole.Admin, UserRole.Editor };

        var query = _db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(u => u.Email.ToLower().Contains(term) || u.DisplayName.ToLower().Contains(term) || u.Username.ToLower().Contains(term));
        }
        else
        {
            query = query.Where(u => staff.Contains(u.Role) || assignedIds.Contains(u.Id));
        }
        var users = await query.OrderBy(u => u.Email).Take(100).ToListAsync(ct);
        return users.Select(u =>
        {
            var mine = assignments.Where(a => a.UserId == u.Id && roles.ContainsKey(a.RoleId)).ToList();
            var explicitRoles = mine.Select(a => roles[a.RoleId]).Distinct().ToList();
            var permanent = mine.Any(a => a.ExpiresAtUtc is null);
            var defaultRole = CmsBuiltInRoles.DefaultFor(u.Role);
            var effective = explicitRoles.ToList();
            if (!permanent && defaultRole is not null && !effective.Contains(defaultRole)) effective.Insert(0, defaultRole);
            if (u.Role == UserRole.SuperAdmin && !effective.Contains(CmsBuiltInRoles.SuperAdmin)) effective.Add(CmsBuiltInRoles.SuperAdmin);
            return new CmsUserAccessDto(u.Id, u.Email, string.IsNullOrWhiteSpace(u.DisplayName) ? u.Username : u.DisplayName, u.Role.ToString(),
                effective, permanent, defaultRole,
                mine.Select(a => new CmsRoleAssignmentDto(roles[a.RoleId], a.ExpiresAtUtc, a.Reason, a.ApprovalId)).ToList());
        }).ToList();
    }

    public const int MaxTemporaryDays = 365;

    /// <summary>
    /// Replaces a user's assigned roles. Roles with an end time are temporary and come on top of the account's default
    /// role; permanent roles replace it. An empty list returns the user to the default for their account role.
    /// </summary>
    public async Task<CmsUserAccessDto> SetUserRolesAsync(Guid userId, CmsUserRolesRequest request, CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SecurityRoles, CmsActions.Manage, ct);
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw CmsException.NotFound("The user");
        var wanted = request.Roles.Distinct().ToList();
        var roles = await _db.CmsRoles.Where(r => wanted.Contains(r.Key)).ToListAsync(ct);
        var unknown = wanted.Except(roles.Select(r => r.Key)).ToList();
        if (unknown.Count > 0) throw CmsException.Invalid($"Unknown role: {string.Join(", ", unknown)}.");
        if (request.Reason is { Length: > 500 }) throw CmsException.Invalid("The reason can have at most 500 characters.");

        var now = DateTime.UtcNow;
        var expiries = new Dictionary<string, DateTime?>(StringComparer.Ordinal);
        foreach (var key in wanted)
        {
            DateTime? until = request.ExpiresAt is not null && request.ExpiresAt.TryGetValue(key, out var e) && e is not null ? e.Value.ToUniversalTime() : null;
            if (until is { } u && (u <= now || u > now.AddDays(MaxTemporaryDays)))
                throw CmsException.Invalid($"Choose an end date for {key} within the next {MaxTemporaryDays} days.",
                    new CmsValidationErrors { [$"expiresAt.{key}"] = "Choose a date in the future, within a year." });
            if (until is not null && key == CmsBuiltInRoles.SuperAdmin)
                throw CmsException.Invalid("The Super Administrator role can't be given temporarily.");
            expiries[key] = until;
        }

        var current = await _db.CmsUserRoles.Where(a => a.UserId == userId).ToListAsync(ct);
        var currentRoleIds = current.Select(c => c.RoleId).ToList();
        var roleKeys = await _db.CmsRoles.Where(r => currentRoleIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.Key, ct);
        var currentActive = current.Where(c => c.ExpiresAtUtc is null || c.ExpiresAtUtc > now).Where(c => roleKeys.ContainsKey(c.RoleId)).ToList();
        var currentKeys = currentActive.Select(c => roleKeys[c.RoleId]).Distinct().ToList();
        var touched = currentKeys.Except(wanted).Concat(wanted.Except(currentKeys)).ToList();
        if (touched.Any(Privileged.Contains) && !await _access.IsSuperAdminAsync(ct))
            throw CmsException.Forbidden("Only Super Administrators can give or take away the Administrator and Super Administrator roles.");
        if (userId == _access.Context.UserId && currentKeys.Any(Privileged.Contains) &&
            !wanted.Any(k => Privileged.Contains(k) && expiries[k] is null) && user.Role != UserRole.SuperAdmin)
            throw CmsException.Conflict("SELF_LOCKOUT", "You can't take away your own administrator role.");

        var before = currentActive.Select(c => new { role = roleKeys[c.RoleId], expiresAtUtc = c.ExpiresAtUtc }).ToList();
        foreach (var a in current) _db.CmsUserRoles.Remove(a);
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        foreach (var role in roles)
            _db.CmsUserRoles.Add(new CmsUserRole
            {
                UserId = userId, RoleId = role.Id, AssignedById = _access.Context.UserId, ExpiresAtUtc = expiries[role.Key], Reason = reason
            });
        var after = roles.Select(r => new { role = r.Key, expiresAtUtc = expiries[r.Key] }).ToList();
        CmsAudit.Add(_db, _access.Context, "cms.user.roles", "cms.user", userId.ToString(), new { user = user.Email, reason }, before, after);
        await _db.SaveChangesAsync(ct);
        return (await ListUsersAsync(user.Email, ct)).First(u => u.UserId == userId);
    }
}

/// <summary>What the admin shows the current user: menu entries, resources and collections they may use.</summary>
public sealed class CmsRegistryService
{
    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;
    private readonly CmsModuleService _modules;

    public CmsRegistryService(IApplicationDbContext db, CmsAccessService access, CmsModuleService modules)
    {
        _db = db;
        _access = access;
        _modules = modules;
    }

    private static readonly string[] CollectionActions = { CmsActions.Read, CmsActions.Create, CmsActions.Update, CmsActions.Delete, CmsActions.Publish };
    private static readonly string[] ProductActions = { CmsActions.Read, CmsActions.Update, CmsActions.Publish, CmsActions.Delete };
    private static readonly string[] RegulatoryActions = { CmsActions.Read, CmsActions.Create, CmsActions.Update, CmsActions.Delete, CmsActions.Manage };
    private static readonly string[] LedgerActions = { CmsActions.Read, CmsActions.Create, CmsActions.Update, CmsActions.Publish, CmsActions.Manage };
    private static readonly string[] CorporateActions = { CmsActions.Read, CmsActions.Update, CmsActions.Publish };

    public async Task<CmsRegistryDto> GetAsync(CancellationToken ct)
    {
        _access.RequireUserId();
        var statuses = await _modules.GetStatusesAsync(ct);
        var enabled = statuses.Values.Where(s => s.Enabled).ToList();

        var navigation = new List<CmsNavItemDto>();
        var resources = new List<CmsResourceDto>();
        foreach (var module in enabled)
        {
            var hasAccess = (await _access.GetRolesAsync(ct)).Count > 0 || (await _access.GetGrantsAsync(ct)).Count > 0;
            foreach (var item in module.Definition.Navigation)
                if (string.IsNullOrEmpty(item.Resource) ? hasAccess : await _access.CanAsync(item.Resource, item.Action, ct))
                    navigation.Add(new CmsNavItemDto(item.Label, item.Path, item.Icon, item.Group, module.Definition.Key, item.Keywords));
            foreach (var resource in module.Definition.Resources)
            {
                var allowed = new List<string>();
                foreach (var action in resource.Actions)
                    if (await _access.CanAsync(resource.Key, action, ct)) allowed.Add(action);
                resources.Add(new CmsResourceDto(resource.Key, resource.Label, resource.Group, module.Definition.Key, resource.Actions, allowed));
            }
        }

        var collections = new List<CmsRegistryCollectionDto>();
        if (enabled.Any(s => s.Definition.Key == "data"))
        {
            foreach (var c in await _db.CmsCollections.AsNoTracking().OrderBy(c => c.Group).ThenBy(c => c.PluralName).ToListAsync(ct))
            {
                var allowed = new List<string>();
                foreach (var action in CollectionActions)
                    if (await _access.CanRequestAsync(CmsResources.Collection(c.Slug), action, ct)) allowed.Add(action);
                if (!allowed.Contains(CmsActions.Read)) continue;
                collections.Add(new CmsRegistryCollectionDto(c.Slug, c.Name, c.PluralName, c.Icon, c.Group, allowed));
                resources.Add(new CmsResourceDto(CmsResources.Collection(c.Slug), c.PluralName, "Data", "data", CollectionActions, allowed));
            }
        }

        if (enabled.Any(s => s.Definition.Key == Products.ProductService.ModuleKey))
        {
            // One resource per product, so roles can be limited to a single product; and the menu entry for anyone who
            // may create a product or read at least one.
            var canCreate = await _access.CanAsync(Products.ProductResources.Products, CmsActions.Create, ct);
            var readable = 0;
            foreach (var p in await _db.Products.AsNoTracking().OrderBy(p => p.Name).Select(p => new { p.Key, p.Name }).ToListAsync(ct))
            {
                var resource = Products.ProductResources.Product(p.Key);
                var allowed = new List<string>();
                foreach (var action in ProductActions)
                    if (await _access.CanRequestAsync(resource, action, ct)) allowed.Add(action);
                if (!allowed.Contains(CmsActions.Read)) continue;
                readable++;
                resources.Add(new CmsResourceDto(resource, p.Name, "Products", Products.ProductService.ModuleKey, ProductActions, allowed));
            }
            if (canCreate || readable > 0)
                navigation.Add(new CmsNavItemDto("Products", "/products", "boxes", "websites", Products.ProductService.ModuleKey,
                    "products domains brands portals insure car invest finance subdomain ssl"));
        }

        if (enabled.Any(s => s.Definition.Key == Legal.LegalPlatformModule.ModuleKey))
        {
            // One register resource per product, and the register's menu entry for anyone who may read one.
            var readable = 0;
            foreach (var p in await _db.Products.AsNoTracking().OrderBy(p => p.Name).Select(p => new { p.Key, p.Name }).ToListAsync(ct))
            {
                var resource = Legal.LegalResources.Regulatory(p.Key);
                var allowed = new List<string>();
                foreach (var action in RegulatoryActions)
                    if (await _access.CanRequestAsync(resource, action, ct)) allowed.Add(action);
                if (!allowed.Contains(CmsActions.Read)) continue;
                readable++;
                resources.Add(new CmsResourceDto(resource, $"Regulatory register: {p.Name}", "Legal", Legal.LegalPlatformModule.ModuleKey, RegulatoryActions, allowed));
            }
            if (readable > 0)
                navigation.Add(new CmsNavItemDto("Regulatory register", "/legal/regulatory", "stamp", "legal", Legal.LegalPlatformModule.ModuleKey,
                    "compliance licence license legal review regulator jurisdiction launch requirements"));
        }

        if (enabled.Any(s => s.Definition.Key == Ledger.LedgerPlatformModule.ModuleKey))
        {
            var readable = 0;
            foreach (var e in await _db.LegalEntities.AsNoTracking().OrderBy(e => e.Name).Select(e => new { e.Key, e.Name }).ToListAsync(ct))
            {
                var resource = Ledger.LedgerResources.Entity(e.Key);
                var allowed = new List<string>();
                foreach (var action in LedgerActions)
                    if (await _access.CanRequestAsync(resource, action, ct)) allowed.Add(action);
                if (!allowed.Contains(CmsActions.Read)) continue;
                readable++;
                resources.Add(new CmsResourceDto(resource, $"Ledger: {e.Name}", "Finance", Ledger.LedgerPlatformModule.ModuleKey, LedgerActions, allowed));
            }
            if (readable > 0 || await _access.CanAsync(Ledger.LedgerResources.Currencies, CmsActions.Read, ct))
                navigation.Add(new CmsNavItemDto("General ledger", "/finance/ledger", "landmark", "finance", Ledger.LedgerPlatformModule.ModuleKey,
                    "accounting journal entries chart of accounts trial balance periods currencies bookkeeping"));
        }

        if (enabled.Any(s => s.Definition.Key == Corporate.CorporatePlatformModule.ModuleKey))
        {
            var readable = 0;
            foreach (var e in await _db.LegalEntities.AsNoTracking().OrderBy(e => e.Name).Select(e => new { e.Key, e.Name }).ToListAsync(ct))
            {
                var resource = Corporate.CorporateResources.Entity(e.Key);
                var allowed = new List<string>();
                foreach (var action in CorporateActions)
                    if (await _access.CanRequestAsync(resource, action, ct)) allowed.Add(action);
                if (!allowed.Contains(CmsActions.Read)) continue;
                readable++;
                resources.Add(new CmsResourceDto(resource, $"Corporate record: {e.Name}", "Legal", Corporate.CorporatePlatformModule.ModuleKey, CorporateActions, allowed));
            }
            if (readable > 0)
                navigation.Add(new CmsNavItemDto("Corporate structure", "/legal/structure", "network", "legal", Corporate.CorporatePlatformModule.ModuleKey,
                    "holding subsidiaries ownership shareholders directors officers board resolutions governance calendar org chart"));
        }

        var roles = (await _access.GetRolesAsync(ct)).Select(r => r.Key).ToList();
        return new CmsRegistryDto(CmsPlatform.CoreVersion, _access.Context.Environment, roles, navigation, resources, collections,
            enabled.Select(s => s.Definition.Key).ToList());
    }

    public async Task<List<CmsMigrationDto>> MigrationsAsync(CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SystemMigrations, CmsActions.Read, ct);
        return await _db.CmsSchemaMigrations.AsNoTracking().OrderBy(m => m.Id)
            .Select(m => new CmsMigrationDto(m.Id, m.Description, m.AppliedAtUtc, m.Mode)).ToListAsync(ct);
    }
}
