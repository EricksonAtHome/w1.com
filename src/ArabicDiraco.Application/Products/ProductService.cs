using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Legal;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Products;

// ---------------------------------------------------------------- Requests and results

public sealed class ProductCreateRequest
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    /// <summary>Optional first domain, which becomes the primary one.</summary>
    public string? Host { get; set; }
}

public sealed class ProductUpdateRequest
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string? MaintenanceMessage { get; set; }
    /// <summary>Product settings; keys left out keep their value, null clears one.</summary>
    public JsonObject? Settings { get; set; }
    /// <summary>The full list of enabled modules with their settings. Null leaves the modules as they are.</summary>
    public List<ProductModuleInput>? Modules { get; set; }
    /// <summary>The operating legal entity's key; an empty string clears it (only while the product isn't live).</summary>
    public string? LegalEntityKey { get; set; }
}

public sealed class ProductModuleInput
{
    public string Key { get; set; } = string.Empty;
    public JsonObject? Settings { get; set; }
}

public sealed class ProductStatusRequest
{
    public string Status { get; set; } = string.Empty;
}

public sealed class ProductDomainRequest
{
    public string Host { get; set; } = string.Empty;
    public bool? IsPrimary { get; set; }
    public bool? RedirectToPrimary { get; set; }
}

public sealed class ProductDomainUpdateRequest
{
    public bool? IsPrimary { get; set; }
    public bool? RedirectToPrimary { get; set; }
    public string? Status { get; set; }
}

public sealed record ProductDomainDto(
    Guid Id, string Host, string DisplayHost, bool IsPrimary, bool RedirectToPrimary, string Kind, string Status,
    string CheckStatus, DateTime? CheckedAtUtc, string? CheckError, DateTime? ConnectedAtUtc,
    string SslStatus, DateTime? SslExpiresAtUtc, string? SslIssuer, DateTime CreatedAtUtc);

public sealed record ProductModuleStateDto(string Key, string Name, JsonObject Settings);

/// <summary>What the signed-in user may do with the product. <c>NeedsApproval</c> lists actions they may only ask for.</summary>
public sealed record ProductAccessDto(bool CanUpdate, bool CanPublish, bool CanRetire, bool CanDelete, List<string> NeedsApproval);

public sealed record ProductDto(
    Guid Id, string Key, string Name, string? Description, string Status, string? MaintenanceMessage,
    List<ProductModuleStateDto> Modules, JsonObject Settings, List<ProductDomainDto> Domains,
    DateTime CreatedAtUtc, DateTime? UpdatedAtUtc, DateTime? LaunchedAtUtc, ProductAccessDto Access,
    ProductLegalEntityDto? LegalEntity, ProductReadinessDto Readiness);

/// <summary>The operating legal entity as the product shows it.</summary>
public sealed record ProductLegalEntityDto(string Key, string Name, string CountryCode, string Status);

public sealed record ProductSummaryDto(
    Guid Id, string Key, string Name, string? Description, string Status, string? PrimaryHost,
    int DomainCount, int ConnectedCount, int ProblemCount, List<string> Modules, DateTime CreatedAtUtc, DateTime? UpdatedAtUtc);

public sealed record ProductListDto(List<ProductSummaryDto> Items, bool CanCreate);

public sealed record ProductModuleCatalogItemDto(string Key, string Name, string Description, IReadOnlyList<CmsField> SettingsFields, bool Regulated);

public sealed record ProductCatalogDto(
    IReadOnlyList<ProductModuleCatalogItemDto> Modules, IReadOnlyList<CmsField> SettingsFields, string? PortalTarget,
    IReadOnlyList<string> PlatformDomains, IReadOnlyList<string> Statuses);

/// <summary>What a product's website needs to know about the product behind a host name. Public.</summary>
public sealed record ResolvedProductDto(
    string Host, string PrimaryHost, bool Redirect, ResolvedProductInfo Product, JsonObject Settings,
    IReadOnlyList<ResolvedProductModule> Modules);

public sealed record ResolvedProductInfo(string Key, string Name, string? Description, string Status, string? MaintenanceMessage);

public sealed record ResolvedProductModule(string Key, JsonObject Settings);

// ---------------------------------------------------------------- Domain checks

/// <summary>
/// The result of visiting <c>/.well-known/diraco-portal</c> on a host. <c>IsPortal</c> means the answer came from the
/// DIRACO portal for that same host (it echoed the check's random challenge and the host name); <c>ProductKey</c> is
/// the product the portal currently shows there, which is null while the product is not live.
/// </summary>
public sealed record ProductDomainProbeResult(
    bool Reached, bool IsPortal, string? ProductKey, string? Error, string SslStatus, DateTime? SslExpiresAtUtc, string? SslIssuer);

/// <summary>Visits a host the way a browser would and reports whether the portal answers there, and its certificate.</summary>
public interface IProductDomainProbe
{
    Task<ProductDomainProbeResult> ProbeAsync(string host, CancellationToken ct);
}

/// <summary>What the portal answers on <c>/.well-known/diraco-portal</c>.</summary>
public static class ProductPortalCheck
{
    public const string Path = "/.well-known/diraco-portal";
    public const string Marker = "diraco-portal";
}

public static class ProductDomainChecks
{
    /// <summary>Applies a probe result to the domain. Returns true when the connection or certificate status changed.</summary>
    public static bool Apply(ProductDomain domain, string productKey, ProductDomainProbeResult result, DateTime now)
    {
        var before = (domain.CheckStatus, domain.SslStatus);
        string status;
        string? error = null;
        if (!result.Reached)
        {
            status = ProductCheckStatuses.NotConnected;
            error = result.Error ?? "The address could not be reached.";
        }
        else if (!result.IsPortal)
        {
            status = ProductCheckStatuses.NotConnected;
            error = result.Error ?? "The address answers, but not with the DIRACO portal. Point it at the portal.";
        }
        else if (result.ProductKey is not null && !string.Equals(result.ProductKey, productKey, StringComparison.Ordinal))
        {
            status = ProductCheckStatuses.WrongProduct;
            error = $"The portal shows another product here (“{result.ProductKey}”).";
        }
        else status = ProductCheckStatuses.Connected;

        domain.CheckStatus = status;
        domain.CheckError = error is null ? null : CmsText.Truncate(error, 500);
        domain.CheckedAtUtc = now;
        if (status == ProductCheckStatuses.Connected) domain.ConnectedAtUtc ??= now;
        domain.SslStatus = result.SslStatus;
        domain.SslExpiresAtUtc = result.SslExpiresAtUtc;
        domain.SslIssuer = result.SslIssuer is null ? null : CmsText.Truncate(result.SslIssuer, 300);
        return before != (domain.CheckStatus, domain.SslStatus);
    }

    /// <summary>The certificate status for an expiry date of a certificate that validated.</summary>
    public static string SslStatusFor(DateTime expiresAtUtc, DateTime now) =>
        expiresAtUtc <= now ? ProductSslStatuses.Invalid :
        expiresAtUtc <= now.AddDays(ProductSslStatuses.ExpiringDays) ? ProductSslStatuses.Expiring : ProductSslStatuses.Valid;
}

// ---------------------------------------------------------------- Resolution cache

/// <summary>
/// Remembers resolved hosts for a short time, because every page view on a product domain resolves its host. Changes
/// in this API instance clear it at once; other instances see them within <see cref="Lifetime"/>.
/// </summary>
public sealed class ProductResolveCache
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);
    private readonly ConcurrentDictionary<string, (DateTime At, ResolvedProductDto? Value)> _items = new(StringComparer.Ordinal);

    public bool TryGet(string host, out ResolvedProductDto? value)
    {
        value = null;
        if (!_items.TryGetValue(host, out var item) || DateTime.UtcNow - item.At > Lifetime) return false;
        value = item.Value;
        return true;
    }

    public void Set(string host, ResolvedProductDto? value)
    {
        if (_items.Count > 5000) _items.Clear();
        _items[host] = (DateTime.UtcNow, value);
    }

    public void Clear() => _items.Clear();
}

// ---------------------------------------------------------------- Service

/// <summary>
/// The product and domain registry. Every change is checked by the permission engine (<c>products</c> to create,
/// <c>product:{key}</c> for one product) and written to the audit trail.
/// </summary>
public sealed class ProductService
{
    private static readonly HashSet<string> ReservedKeys = new(StringComparer.Ordinal)
    {
        "admin", "api", "auth", "www", "portal", "static", "assets", "cdn", "mail", "media", "status", "app", "apps", "platform", "system"
    };

    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;
    private readonly ProductOptions _options;
    private readonly IEnumerable<IProductModule> _modules;
    private readonly IProductDomainProbe _probe;
    private readonly ProductResolveCache _cache;
    private readonly CmsModuleService _platformModules;

    public ProductService(IApplicationDbContext db, CmsAccessService access, ProductOptions options, IEnumerable<IProductModule> modules,
        IProductDomainProbe probe, ProductResolveCache cache, CmsModuleService platformModules)
    {
        _db = db;
        _access = access;
        _options = options;
        _modules = modules;
        _probe = probe;
        _cache = cache;
        _platformModules = platformModules;
    }

    /// <summary>The platform module that holds the registry. Requests fail with MODULE_DISABLED while it is off.</summary>
    public const string ModuleKey = "products";

    private Task RequireModuleAsync(CancellationToken ct) => _platformModules.RequireEnabledAsync(ModuleKey, ct);

    // ---------------------------------------------------------------- Reading

    public async Task<ProductListDto> ListAsync(CancellationToken ct)
    {
        _access.RequireUserId();
        await RequireModuleAsync(ct);
        var products = await _db.Products.AsNoTracking().Include(p => p.Domains).OrderBy(p => p.Name).ToListAsync(ct);
        var items = new List<ProductSummaryDto>();
        foreach (var p in products)
        {
            if (!await _access.CanAsync(ProductResources.Product(p.Key), CmsActions.Read, ct)) continue;
            var active = p.Domains.Where(d => d.Status == ProductDomainStatuses.Active).ToList();
            var problems = active.Count(d => d.CheckStatus is ProductCheckStatuses.NotConnected or ProductCheckStatuses.WrongProduct ||
                                             d.SslStatus is ProductSslStatuses.Invalid or ProductSslStatuses.Expiring);
            items.Add(new ProductSummaryDto(p.Id, p.Key, p.Name, p.Description, p.Status,
                p.Domains.FirstOrDefault(d => d.IsPrimary)?.Host, p.Domains.Count,
                active.Count(d => d.CheckStatus == ProductCheckStatuses.Connected), problems,
                ReadModules(p).Select(m => m.Key).ToList(), p.CreatedAtUtc, p.UpdatedAtUtc));
        }
        var canCreate = await _access.CanAsync(ProductResources.Products, CmsActions.Create, ct);
        if (items.Count == 0 && !canCreate && !await _access.CanRequestAsync(ProductResources.AllProducts, CmsActions.Read, ct))
            await _access.RequireAsync(ProductResources.Products, CmsActions.Read, ct);
        return new ProductListDto(items, canCreate);
    }

    public async Task<ProductCatalogDto> CatalogAsync(CancellationToken ct)
    {
        _access.RequireUserId();
        await RequireModuleAsync(ct);
        var modules = new List<ProductModuleCatalogItemDto>();
        foreach (var m in _modules)
            modules.Add(new ProductModuleCatalogItemDto(m.Definition.Key, m.Definition.Name, m.Definition.Description, await m.SettingsFieldsAsync(_db, ct), m.Definition.Regulated));
        return new ProductCatalogDto(modules, ProductSettingsSchema.Fields, _options.PortalTarget, _options.PlatformDomains, ProductStatuses.All);
    }

    public async Task<ProductDto> GetAsync(string key, CancellationToken ct)
    {
        var product = await LoadAsync(key, CmsActions.Read, track: false, ct);
        return await ToDtoAsync(product, ct);
    }

    /// <summary>The product's latest changes and checks from the audit trail (anyone who may read the product).</summary>
    public async Task<List<CmsActivityDto>> ActivityAsync(string key, CancellationToken ct)
    {
        var product = await LoadAsync(key, CmsActions.Read, track: false, ct);
        var entityId = product.Id.ToString();
        var rows = await _db.AuditLogs.AsNoTracking()
            .Where(a => a.EntityName == "product" && a.EntityId == entityId)
            .OrderByDescending(a => a.TimestampUtc)
            .Take(100)
            .ToListAsync(ct);
        return rows.Select(a => new CmsActivityDto(a.Action, a.UserEmail, a.TimestampUtc,
            string.IsNullOrEmpty(a.DetailsJson) ? null : JsonNode.Parse(a.DetailsJson))).ToList();
    }

    /// <summary>
    /// Loads a product the user may do <paramref name="action"/> on. A product the user may not even read answers
    /// 404, exactly like one that doesn't exist, so product keys can't be discovered by guessing.
    /// </summary>
    private async Task<Product> LoadAsync(string key, string action, bool track, CancellationToken ct)
    {
        _access.RequireUserId();
        await RequireModuleAsync(ct);
        var query = _db.Products.Include(p => p.Domains).AsQueryable();
        if (!track) query = query.AsNoTracking();
        var product = await query.FirstOrDefaultAsync(p => p.Key == key, ct);
        if (product is null || !await _access.CanRequestAsync(ProductResources.Product(product.Key), CmsActions.Read, ct))
            throw CmsException.NotFound("The product");
        await _access.RequireAsync(ProductResources.Product(product.Key), action, ct);
        return product;
    }

    /// <summary>
    /// For an approval request: checks the user may ask to move the product to <paramref name="status"/> and that the
    /// move is possible now, and describes it.
    /// </summary>
    public async Task<CmsApprovalPlan> PlanStatusAsync(string key, string status, CancellationToken ct)
    {
        _access.RequireUserId();
        await RequireModuleAsync(ct);
        var product = await _db.Products.AsNoTracking().Include(p => p.Domains).FirstOrDefaultAsync(p => p.Key == key, ct);
        var resource = product is null ? null : ProductResources.Product(product.Key);
        if (product is null || !await _access.CanRequestAsync(resource!, CmsActions.Read, ct)) throw CmsException.NotFound("The product");
        var to = (status ?? string.Empty).Trim().ToLowerInvariant();
        var action = ActionFor(product.Status, to) ??
            throw CmsException.Invalid($"A product can't go from {product.Status} to {to}.", new { status = "Not possible from the current status." });
        if (!await _access.CanRequestAsync(resource!, action, ct)) throw CmsException.Forbidden();
        if (await LaunchBlockerAsync(product, to, ct) is { } reason) throw CmsException.Invalid(reason, new { status = reason });
        var title = to switch
        {
            ProductStatuses.Active when product.Status == ProductStatuses.Maintenance => $"End maintenance for “{product.Name}”",
            ProductStatuses.Active => $"Put “{product.Name}” live",
            ProductStatuses.Maintenance => $"Put “{product.Name}” in maintenance",
            ProductStatuses.Retired => $"Retire “{product.Name}”",
            _ => $"Take “{product.Name}” offline as a draft"
        };
        var host = product.Domains.FirstOrDefault(d => d.IsPrimary)?.Host;
        return new CmsApprovalPlan(resource!, action, title, host is null ? null : $"Primary domain: {ProductHost.Display(host)}.",
            new { status = product.Status }, new { status = to });
    }

    /// <summary>For an approval request: checks the user may ask to delete this draft and describes it.</summary>
    public async Task<CmsApprovalPlan> PlanDeleteAsync(string key, CancellationToken ct)
    {
        _access.RequireUserId();
        await RequireModuleAsync(ct);
        var product = await _db.Products.AsNoTracking().Include(p => p.Domains).FirstOrDefaultAsync(p => p.Key == key, ct);
        var resource = product is null ? null : ProductResources.Product(product.Key);
        if (product is null || !await _access.CanRequestAsync(resource!, CmsActions.Read, ct)) throw CmsException.NotFound("The product");
        if (!await _access.CanRequestAsync(resource!, CmsActions.Delete, ct)) throw CmsException.Forbidden();
        if (!CanDelete(product))
            throw CmsException.Conflict("PRODUCT_IN_USE", "Only a draft that never went live can be deleted. Retire this product instead.");
        return new CmsApprovalPlan(resource!, CmsActions.Delete, $"Delete the draft product “{product.Name}”",
            $"With its {product.Domains.Count} domain(s). This can't be undone.", Snapshot(product));
    }

    private async Task<ProductDto> ToDtoAsync(Product p, CancellationToken ct)
    {
        var resource = ProductResources.Product(p.Key);
        var needsApproval = new List<string>();
        foreach (var action in new[] { CmsActions.Publish, CmsActions.Delete })
            if (!await _access.CanAsync(resource, action, ct) && await _access.CanRequestAsync(resource, action, ct)) needsApproval.Add(action);
        var access = new ProductAccessDto(
            await _access.CanAsync(resource, CmsActions.Update, ct),
            await _access.CanAsync(resource, CmsActions.Publish, ct),
            await _access.CanAsync(resource, CmsActions.Delete, ct),
            await _access.CanAsync(resource, CmsActions.Delete, ct) && CanDelete(p),
            needsApproval);
        var names = _modules.ToDictionary(m => m.Definition.Key, m => m.Definition.Name, StringComparer.Ordinal);
        var entity = p.LegalEntityId is { } entityId ? await _db.LegalEntities.AsNoTracking().FirstOrDefaultAsync(e => e.Id == entityId, ct) : null;
        return new ProductDto(p.Id, p.Key, p.Name, p.Description, p.Status, p.MaintenanceMessage,
            ReadModules(p).Select(m => new ProductModuleStateDto(m.Key, names.GetValueOrDefault(m.Key, m.Key), m.Settings ?? new JsonObject())).ToList(),
            CmsJson.ParseObject(p.SettingsJson),
            p.Domains.OrderByDescending(d => d.IsPrimary).ThenBy(d => d.Host).Select(ToDto).ToList(),
            p.CreatedAtUtc, p.UpdatedAtUtc, p.LaunchedAtUtc, access,
            entity is null ? null : new ProductLegalEntityDto(entity.Key, entity.Name, entity.CountryCode, entity.Status),
            await ReadinessAsync(p, ct));
    }

    public static ProductDomainDto ToDto(ProductDomain d) => new(d.Id, d.Host, ProductHost.Display(d.Host), d.IsPrimary, d.RedirectToPrimary,
        d.Kind, d.Status, d.CheckStatus, d.CheckedAtUtc, d.CheckError, d.ConnectedAtUtc, d.SslStatus, d.SslExpiresAtUtc, d.SslIssuer, d.CreatedAtUtc);

    public static List<ProductModuleInput> ReadModules(Product p) =>
        CmsJson.Deserialize(p.ModulesJson, new List<ProductModuleInput>());

    /// <summary>A product can be deleted only while it is a draft that never went live; otherwise it is retired.</summary>
    private static bool CanDelete(Product p) => p.Status == ProductStatuses.Draft && p.LaunchedAtUtc is null;

    private static object Snapshot(Product p) => new
    {
        p.Key, p.Name, p.Description, p.Status, p.MaintenanceMessage, p.LegalEntityId,
        modules = JsonNode.Parse(string.IsNullOrWhiteSpace(p.ModulesJson) ? "[]" : p.ModulesJson),
        settings = CmsJson.ParseObject(p.SettingsJson)
    };

    private static object Snapshot(ProductDomain d) => new { d.Host, d.IsPrimary, d.RedirectToPrimary, d.Kind, d.Status };

    // ---------------------------------------------------------------- Products

    public async Task<ProductDto> CreateAsync(ProductCreateRequest request, CancellationToken ct)
    {
        var userId = _access.RequireUserId();
        await RequireModuleAsync(ct);
        await _access.RequireAsync(ProductResources.Products, CmsActions.Create, ct);
        var errors = new CmsValidationErrors();
        var key = (request.Key ?? string.Empty).Trim().ToLowerInvariant();
        if (!System.Text.RegularExpressions.Regex.IsMatch(key, "^[a-z][a-z0-9-]{1,30}[a-z0-9]$"))
            errors.AddOnce("key", "Use 3 to 32 lowercase letters, digits and dashes, starting with a letter.");
        else if (ReservedKeys.Contains(key)) errors.AddOnce("key", "This identifier is reserved. Choose another.");
        else if (await _db.Products.IgnoreQueryFilters().AnyAsync(p => p.Key == key, ct)) errors.AddOnce("key", "Another product already uses this identifier.");
        var name = CheckName(request.Name, errors);
        var description = CheckDescription(request.Description, errors);

        string? host = null;
        if (!string.IsNullOrWhiteSpace(request.Host)) host = await CheckNewHostAsync(request.Host, "host", errors, ct);
        if (errors.Count > 0) throw CmsException.Invalid("Check the product.", errors);

        var (settings, settingErrors, _) = CmsDataValidator.Validate(ProductSettingsSchema.Fields, new JsonObject(), null);
        if (settingErrors.Count > 0) throw CmsException.Invalid("Check the product settings.", settingErrors);

        var product = new Product
        {
            Key = key, Name = name!, Description = description, Status = ProductStatuses.Draft,
            SettingsJson = CmsJson.ToJson(settings), ModulesJson = "[]", CreatedById = userId, UpdatedById = userId
        };
        if (host is not null)
            product.Domains.Add(NewDomain(host, primary: true, redirect: false));
        _db.Products.Add(product);
        CmsAudit.Add(_db, _access.Context, "products.product.create", "product", product.Id.ToString(),
            new { product = key, name, host }, after: Snapshot(product));
        if (host is not null)
            CmsAudit.Add(_db, _access.Context, "products.domain.add", "product", product.Id.ToString(), new { product = key, host }, after: new { host, isPrimary = true });
        Events.PlatformEvents.Stage(_db, "product.created", 1,
            new { productId = product.Id, productKey = product.Key, name = product.Name, status = product.Status }, _access.Context);
        await _db.SaveChangesAsync(ct);
        _cache.Clear();
        return await ToDtoAsync(product, ct);
    }

    public async Task<ProductDto> UpdateAsync(string key, ProductUpdateRequest request, CancellationToken ct)
    {
        var product = await LoadAsync(key, CmsActions.Update, track: true, ct);
        var before = Snapshot(product);
        var errors = new CmsValidationErrors();
        if (request.Name is not null) product.Name = CheckName(request.Name, errors) ?? product.Name;
        if (request.Description is not null) product.Description = CheckDescription(request.Description, errors);
        if (request.MaintenanceMessage is not null)
        {
            var message = request.MaintenanceMessage.Trim();
            if (message.Length > 500) errors.AddOnce("maintenanceMessage", "Use at most 500 characters.");
            product.MaintenanceMessage = message.Length == 0 ? null : message;
        }

        if (request.Settings is not null)
        {
            var (settings, settingErrors, _) = CmsDataValidator.Validate(ProductSettingsSchema.Fields, request.Settings, CmsJson.ParseObject(product.SettingsJson));
            foreach (var (path, message) in settingErrors) errors.AddOnce($"settings.{path}", message);
            ProductSettingsSchema.CheckTogether(settings, errors);
            product.SettingsJson = CmsJson.ToJson(settings);
        }

        if (request.Modules is not null)
        {
            var current = ReadModules(product).ToDictionary(m => m.Key, StringComparer.Ordinal);
            var result = new List<ProductModuleInput>();
            for (var i = 0; i < request.Modules.Count; i++)
            {
                var input = request.Modules[i];
                var module = _modules.FirstOrDefault(m => m.Definition.Key == input.Key);
                if (module is null) { errors.AddOnce($"modules.{i}.key", "This module doesn't exist."); continue; }
                if (result.Any(r => r.Key == input.Key)) { errors.AddOnce($"modules.{i}.key", "Each module can be added once."); continue; }
                var fields = await module.SettingsFieldsAsync(_db, ct);
                var (settings, moduleErrors, _) = CmsDataValidator.Validate(fields, input.Settings ?? new JsonObject(),
                    current.GetValueOrDefault(input.Key)?.Settings);
                foreach (var (path, message) in moduleErrors) errors.AddOnce($"modules.{i}.settings.{path}", message);
                result.Add(new ProductModuleInput { Key = input.Key, Settings = settings });
            }
            // A live product can't start offering a regulated service before its legal review is approved.
            var added = result.Where(r => !current.ContainsKey(r.Key)).Select(r => r.Key).ToHashSet(StringComparer.Ordinal);
            var addedRegulated = _modules.Where(m => m.Definition.Regulated && added.Contains(m.Definition.Key)).ToList();
            if (addedRegulated.Count > 0 && ProductStatuses.IsLive(product.Status))
            {
                var now = DateTime.UtcNow;
                var reviewed = (await _db.RegulatoryRequirements.AsNoTracking().Where(r => r.ProductId == product.Id &&
                        r.Category == RegulatoryCategories.LegalReview && r.Status == RegulatoryStatuses.Approved).ToListAsync(ct))
                    .Any(r => !ProductLaunchRules.IsExpired(r, now));
                if (!reviewed)
                    foreach (var m in addedRegulated)
                        errors.AddOnce($"modules.{request.Modules.FindIndex(x => x.Key == m.Definition.Key)}.key",
                            $"{m.Definition.Name} offers a regulated service. Get a legal review approved in the regulatory register first.");
            }
            product.ModulesJson = CmsJson.Serialize(result);
        }

        if (request.LegalEntityKey is not null)
            await ApplyLegalEntityAsync(product, request.LegalEntityKey, errors, ct);

        if (errors.Count > 0) throw CmsException.Invalid("Check the product.", errors);
        product.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "products.product.update", "product", product.Id.ToString(), new { product = product.Key },
            before: before, after: Snapshot(product));
        await _db.SaveChangesAsync(ct);
        _cache.Clear();
        return await ToDtoAsync(product, ct);
    }

    /// <summary>
    /// The permission an status change needs: going live or offline is <c>publish</c>, retiring is <c>delete</c>, and
    /// switching maintenance on or off, or bringing a retired product back as a draft, is <c>update</c>.
    /// </summary>
    public static string? ActionFor(string from, string to) => (from, to) switch
    {
        (ProductStatuses.Draft, ProductStatuses.Active) => CmsActions.Publish,
        (ProductStatuses.Active, ProductStatuses.Draft) or (ProductStatuses.Maintenance, ProductStatuses.Draft) => CmsActions.Publish,
        (ProductStatuses.Active, ProductStatuses.Maintenance) or (ProductStatuses.Maintenance, ProductStatuses.Active) => CmsActions.Update,
        (ProductStatuses.Active, ProductStatuses.Retired) or (ProductStatuses.Maintenance, ProductStatuses.Retired) or (ProductStatuses.Draft, ProductStatuses.Retired) => CmsActions.Delete,
        (ProductStatuses.Retired, ProductStatuses.Draft) => CmsActions.Update,
        _ => null
    };

    /// <summary>Why the product can't move to <paramref name="to"/> now, or null when it can.</summary>
    public static string? BlockedBecause(Product product, string to)
    {
        if (to is ProductStatuses.Active or ProductStatuses.Maintenance)
        {
            if (!product.Domains.Any(d => d.Status == ProductDomainStatuses.Active))
                return "Add a domain before the product goes live.";
            if (!product.Domains.Any(d => d.IsPrimary && d.Status == ProductDomainStatuses.Active))
                return "Choose an active primary domain first.";
        }
        return null;
    }

    /// <summary>
    /// Why the product can't move to <paramref name="to"/> now. Going live (or ending maintenance) needs the whole launch
    /// checklist: domain, operating legal entity and the regulatory register (see <see cref="ProductLaunchRules"/>).
    /// </summary>
    private async Task<string?> LaunchBlockerAsync(Product product, string to, CancellationToken ct)
    {
        if (BlockedBecause(product, to) is { } reason) return reason;
        if (to != ProductStatuses.Active) return null;
        var readiness = await ReadinessAsync(product, ct);
        return readiness.Ready ? null : "Not ready to go live. " + ProductLaunchRules.FirstBlocker(readiness);
    }

    /// <summary>The product's launch checklist, evaluated now.</summary>
    public async Task<ProductReadinessDto> ReadinessAsync(Product product, CancellationToken ct)
    {
        var entity = product.LegalEntityId is { } id ? await _db.LegalEntities.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, ct) : null;
        var requirements = await _db.RegulatoryRequirements.AsNoTracking().Where(r => r.ProductId == product.Id).ToListAsync(ct);
        var enabled = ReadModules(product).Select(m => m.Key).ToHashSet(StringComparer.Ordinal);
        var regulated = _modules.Where(m => m.Definition.Regulated && enabled.Contains(m.Definition.Key)).Select(m => m.Definition.Name).ToList();
        return ProductLaunchRules.Evaluate(product, entity, requirements, regulated, DateTime.UtcNow);
    }

    public async Task<ProductDto> SetStatusAsync(string key, string status, CancellationToken ct)
    {
        var product = await LoadAsync(key, CmsActions.Read, track: true, ct);
        var to = (status ?? string.Empty).Trim().ToLowerInvariant();
        if (!ProductStatuses.All.Contains(to)) throw CmsException.Invalid("Choose draft, active, maintenance or retired.", new { status = "Unknown status." });
        if (to == product.Status) return await ToDtoAsync(product, ct);
        var action = ActionFor(product.Status, to) ??
            throw CmsException.Invalid($"A product can't go from {product.Status} to {to}.", new { status = "Not possible from the current status." });
        await _access.RequireAsync(ProductResources.Product(product.Key), action, ct);
        if (await LaunchBlockerAsync(product, to, ct) is { } reason) throw CmsException.Invalid(reason, new { status = reason });

        var from = product.Status;
        product.Status = to;
        if (to == ProductStatuses.Active) product.LaunchedAtUtc ??= DateTime.UtcNow;
        product.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "products.product.status", "product", product.Id.ToString(),
            new { product = product.Key, from, to }, before: new { status = from }, after: new { status = to });
        Events.PlatformEvents.Stage(_db, "product.status_changed", 1,
            new { productId = product.Id, productKey = product.Key, from, to }, _access.Context);
        await _db.SaveChangesAsync(ct);
        _cache.Clear();
        return await ToDtoAsync(product, ct);
    }

    public async Task DeleteAsync(string key, string? confirm, CancellationToken ct)
    {
        var product = await LoadAsync(key, CmsActions.Delete, track: true, ct);
        if (!CanDelete(product))
            throw CmsException.Conflict("PRODUCT_IN_USE", "Only a draft that never went live can be deleted. Retire this product instead.");
        if (!string.Equals(confirm, product.Key, StringComparison.Ordinal))
            throw CmsException.Invalid("Type the product's identifier to confirm.", new { confirm = $"Type {product.Key}." });
        CmsAudit.Add(_db, _access.Context, "products.product.delete", "product", product.Id.ToString(), new { product = product.Key },
            before: Snapshot(product));
        _db.ProductDomains.RemoveRange(product.Domains);
        _db.Products.Remove(product);
        await _db.SaveChangesAsync(ct);
        _cache.Clear();
    }

    /// <summary>
    /// Sets or clears the operating legal entity. Choosing one needs read access to legal entities. Changing who
    /// operates a live product is a publishing decision (<c>publish</c> on the product), and a live product can't be
    /// left without one.
    /// </summary>
    private async Task ApplyLegalEntityAsync(Product product, string key, CmsValidationErrors errors, CancellationToken ct)
    {
        var wanted = key.Trim().ToLowerInvariant();
        Guid? id = null;
        if (wanted.Length > 0)
        {
            await _access.RequireAsync(LegalResources.Entities, CmsActions.Read, ct);
            var entity = await _db.LegalEntities.AsNoTracking().FirstOrDefaultAsync(e => e.Key == wanted, ct);
            if (entity is null) { errors.AddOnce("legalEntityKey", "This legal entity doesn't exist."); return; }
            if (entity.Status != LegalEntityStatuses.Active) { errors.AddOnce("legalEntityKey", "This legal entity is inactive."); return; }
            id = entity.Id;
        }
        if (id == product.LegalEntityId) return;
        if (ProductStatuses.IsLive(product.Status))
        {
            if (id is null) { errors.AddOnce("legalEntityKey", "A live product needs an operating legal entity."); return; }
            await _access.RequireAsync(ProductResources.Product(product.Key), CmsActions.Publish, ct);
        }
        product.LegalEntityId = id;
    }

    private static string? CheckName(string? value, CmsValidationErrors errors)
    {
        var name = (value ?? string.Empty).Trim();
        if (name.Length < 2 || name.Length > 80) { errors.AddOnce("name", "Use 2 to 80 characters."); return null; }
        return name;
    }

    private static string? CheckDescription(string? value, CmsValidationErrors errors)
    {
        var description = (value ?? string.Empty).Trim();
        if (description.Length > 500) errors.AddOnce("description", "Use at most 500 characters.");
        return description.Length == 0 ? null : description;
    }

    // ---------------------------------------------------------------- Domains

    private ProductDomain NewDomain(string host, bool primary, bool redirect) => new()
    {
        Host = host,
        IsPrimary = primary,
        RedirectToPrimary = !primary && redirect,
        Kind = ProductHost.KindOf(host, _options.PlatformDomains),
        Status = ProductDomainStatuses.Active
    };

    /// <summary>Validates a host that is about to be added. Returns the normalised host, or null with an error.</summary>
    private async Task<string?> CheckNewHostAsync(string input, string field, CmsValidationErrors errors, CancellationToken ct)
    {
        var host = ProductHost.Normalize(input, out var error);
        if (host is null) { errors.AddOnce(field, error!); return null; }
        if (ProductHost.IsLocal(host) && !_options.AllowLocalHosts) { errors.AddOnce(field, "Local host names are for development only."); return null; }
        if (_options.ReservedHosts.Any(r => string.Equals(r.Trim().TrimEnd('.'), host, StringComparison.OrdinalIgnoreCase)))
        {
            errors.AddOnce(field, "This host belongs to the platform itself (API, sign-in or admin).");
            return null;
        }
        var owner = await _db.ProductDomains.AsNoTracking().IgnoreQueryFilters().Where(d => d.Host == host)
            .Select(d => new { d.Product.Key, d.Product.Name }).FirstOrDefaultAsync(ct);
        if (owner is not null)
        {
            var visible = await _access.CanAsync(ProductResources.Product(owner.Key), CmsActions.Read, ct);
            errors.AddOnce(field, visible ? $"This host already belongs to “{owner.Name}”." : "This host already belongs to another product.");
            return null;
        }
        return host;
    }

    public async Task<ProductDto> AddDomainAsync(string key, ProductDomainRequest request, CancellationToken ct)
    {
        var product = await LoadAsync(key, CmsActions.Update, track: true, ct);
        var errors = new CmsValidationErrors();
        if (product.Domains.Count >= _options.MaxDomainsPerProduct)
            errors.AddOnce("host", $"A product can have at most {_options.MaxDomainsPerProduct} domains.");
        var host = errors.Count == 0 ? await CheckNewHostAsync(request.Host, "host", errors, ct) : null;
        if (errors.Count > 0 || host is null) throw CmsException.Invalid("Check the domain.", errors);

        var primary = request.IsPrimary == true || !product.Domains.Any(d => d.IsPrimary);
        if (primary)
            foreach (var d in product.Domains) d.IsPrimary = false;
        var domain = NewDomain(host, primary, request.RedirectToPrimary == true);
        domain.ProductId = product.Id;
        _db.ProductDomains.Add(domain);
        product.Domains.Add(domain);
        product.UpdatedById = _access.Context.UserId;
        product.UpdatedAtUtc = DateTime.UtcNow;
        CmsAudit.Add(_db, _access.Context, "products.domain.add", "product", product.Id.ToString(), new { product = product.Key, host },
            after: Snapshot(domain));
        await _db.SaveChangesAsync(ct);
        _cache.Clear();
        return await ToDtoAsync(product, ct);
    }

    public async Task<ProductDto> UpdateDomainAsync(string key, Guid domainId, ProductDomainUpdateRequest request, CancellationToken ct)
    {
        var product = await LoadAsync(key, CmsActions.Update, track: true, ct);
        var domain = product.Domains.FirstOrDefault(d => d.Id == domainId) ?? throw CmsException.NotFound("The domain");
        var before = Snapshot(domain);
        var live = ProductStatuses.IsLive(product.Status);

        if (request.Status is { } status)
        {
            if (status is not (ProductDomainStatuses.Active or ProductDomainStatuses.Disabled))
                throw CmsException.Invalid("Choose active or disabled.", new { status = "Unknown status." });
            if (status == ProductDomainStatuses.Disabled && domain.IsPrimary && live)
                throw CmsException.Invalid("Choose another primary domain before disabling this one.", new { status = "This is the primary domain of a live product." });
            domain.Status = status;
        }
        if (request.IsPrimary == true && !domain.IsPrimary)
        {
            if (domain.Status != ProductDomainStatuses.Active)
                throw CmsException.Invalid("Turn the domain on before making it primary.", new { isPrimary = "This domain is disabled." });
            foreach (var d in product.Domains) d.IsPrimary = false;
            domain.IsPrimary = true;
            domain.RedirectToPrimary = false;
        }
        else if (request.IsPrimary == false && domain.IsPrimary)
            throw CmsException.Invalid("Make another domain primary instead.", new { isPrimary = "A product always has one primary domain." });
        if (request.RedirectToPrimary is { } redirect)
        {
            if (redirect && domain.IsPrimary)
                throw CmsException.Invalid("The primary domain can't redirect to itself.", new { redirectToPrimary = "This is the primary domain." });
            domain.RedirectToPrimary = redirect;
        }

        product.UpdatedById = _access.Context.UserId;
        product.UpdatedAtUtc = DateTime.UtcNow;
        CmsAudit.Add(_db, _access.Context, "products.domain.update", "product", product.Id.ToString(), new { product = product.Key, domain.Host },
            before: before, after: Snapshot(domain));
        await _db.SaveChangesAsync(ct);
        _cache.Clear();
        return await ToDtoAsync(product, ct);
    }

    public async Task<ProductDto> RemoveDomainAsync(string key, Guid domainId, CancellationToken ct)
    {
        var product = await LoadAsync(key, CmsActions.Update, track: true, ct);
        var domain = product.Domains.FirstOrDefault(d => d.Id == domainId) ?? throw CmsException.NotFound("The domain");
        var others = product.Domains.Where(d => d.Id != domain.Id).ToList();
        if (domain.IsPrimary && ProductStatuses.IsLive(product.Status))
            throw CmsException.Conflict("PRIMARY_DOMAIN", others.Count == 0
                ? "This is the only domain of a live product. Take the product offline first."
                : "This is the primary domain of a live product. Make another domain primary first.");
        if (domain.IsPrimary && others.FirstOrDefault(d => d.Status == ProductDomainStatuses.Active) is { } next)
        {
            next.IsPrimary = true;
            next.RedirectToPrimary = false;
        }
        CmsAudit.Add(_db, _access.Context, "products.domain.remove", "product", product.Id.ToString(), new { product = product.Key, domain.Host },
            before: Snapshot(domain));
        _db.ProductDomains.Remove(domain);
        product.Domains.Remove(domain);
        product.UpdatedById = _access.Context.UserId;
        product.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        _cache.Clear();
        return await ToDtoAsync(product, ct);
    }

    /// <summary>Checks now whether the domain reaches the portal for this product, and its certificate.</summary>
    public async Task<ProductDomainDto> CheckDomainAsync(string key, Guid domainId, CancellationToken ct)
    {
        var product = await LoadAsync(key, CmsActions.Read, track: true, ct);
        var domain = product.Domains.FirstOrDefault(d => d.Id == domainId) ?? throw CmsException.NotFound("The domain");
        var result = await _probe.ProbeAsync(domain.Host, ct);
        var before = new { domain.CheckStatus, domain.SslStatus };
        ProductDomainChecks.Apply(domain, product.Key, result, DateTime.UtcNow);
        CmsAudit.Add(_db, _access.Context, "products.domain.check", "product", product.Id.ToString(),
            new { product = product.Key, domain.Host, result = domain.CheckStatus, ssl = domain.SslStatus, error = domain.CheckError },
            before: before, after: new { domain.CheckStatus, domain.SslStatus },
            outcome: domain.CheckStatus == ProductCheckStatuses.Connected ? CmsAuditOutcomes.Success : CmsAuditOutcomes.Failed);
        await _db.SaveChangesAsync(ct);
        return ToDto(domain);
    }

    /// <summary>
    /// Background check: visits active domains not checked within the interval (oldest first) and records the result.
    /// Runs as the system; writes an audit row only when a status changed.
    /// </summary>
    public static async Task<int> CheckDueAsync(IApplicationDbContext db, ICmsRequestContext context, IProductDomainProbe probe,
        ProductOptions options, int max, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var due = now.AddHours(-Math.Max(1, options.CheckIntervalHours));
        var domains = await db.ProductDomains.Include(d => d.Product)
            .Where(d => d.Status == ProductDomainStatuses.Active && d.Product.Status != ProductStatuses.Retired && (d.CheckedAtUtc == null || d.CheckedAtUtc < due))
            .OrderBy(d => d.CheckedAtUtc ?? DateTime.MinValue).Take(max).ToListAsync(ct);
        foreach (var domain in domains)
        {
            var before = new { domain.CheckStatus, domain.SslStatus };
            var result = await probe.ProbeAsync(domain.Host, ct);
            if (ProductDomainChecks.Apply(domain, domain.Product.Key, result, DateTime.UtcNow))
                CmsAudit.Add(db, context, "products.domain.check", "product", domain.ProductId.ToString(),
                    new { product = domain.Product.Key, domain.Host, result = domain.CheckStatus, ssl = domain.SslStatus, error = domain.CheckError, automatic = true },
                    before: before, after: new { domain.CheckStatus, domain.SslStatus },
                    outcome: domain.CheckStatus == ProductCheckStatuses.Connected ? CmsAuditOutcomes.Success : CmsAuditOutcomes.Failed);
        }
        if (domains.Count > 0) await db.SaveChangesAsync(ct);
        return domains.Count;
    }
}

/// <summary>Finds the product behind a host name. Public: product websites call it on every page view (cached).</summary>
public sealed class ProductResolver
{
    private readonly IApplicationDbContext _db;
    private readonly IEnumerable<IProductModule> _modules;
    private readonly ProductResolveCache _cache;
    private readonly CmsModuleService _platformModules;

    public ProductResolver(IApplicationDbContext db, IEnumerable<IProductModule> modules, ProductResolveCache cache, CmsModuleService platformModules)
    {
        _db = db;
        _modules = modules;
        _cache = cache;
        _platformModules = platformModules;
    }

    /// <summary>The live product for <paramref name="input"/>, or null when no active domain of a live product has that host.</summary>
    public async Task<ResolvedProductDto?> ResolveAsync(string? input, CancellationToken ct)
    {
        var host = ProductHost.Normalize(input, out _);
        if (host is null) return null;
        if (_cache.TryGet(host, out var cached)) return cached;
        if (!await _platformModules.IsEnabledAsync(ProductService.ModuleKey, ct)) return null;

        var domain = await _db.ProductDomains.AsNoTracking().Include(d => d.Product)
            .FirstOrDefaultAsync(d => d.Host == host && d.Status == ProductDomainStatuses.Active, ct);
        ResolvedProductDto? result = null;
        if (domain is not null && ProductStatuses.IsLive(domain.Product.Status))
        {
            var product = domain.Product;
            var primary = await _db.ProductDomains.AsNoTracking()
                .FirstOrDefaultAsync(d => d.ProductId == product.Id && d.IsPrimary && d.Status == ProductDomainStatuses.Active, ct) ?? domain;
            var modules = new List<ResolvedProductModule>();
            foreach (var m in ProductService.ReadModules(product))
            {
                var module = _modules.FirstOrDefault(x => x.Definition.Key == m.Key);
                if (module is not null) modules.Add(new ResolvedProductModule(m.Key, module.PublicSettings(m.Settings ?? new JsonObject())));
            }
            result = new ResolvedProductDto(
                host, primary.Host, domain.RedirectToPrimary && !domain.IsPrimary && primary.Id != domain.Id,
                new ResolvedProductInfo(product.Key, product.Name, product.Description, product.Status,
                    product.Status == ProductStatuses.Maintenance ? product.MaintenanceMessage : null),
                CmsJson.ParseObject(product.SettingsJson), modules);
        }
        _cache.Set(host, result);
        return result;
    }
}
