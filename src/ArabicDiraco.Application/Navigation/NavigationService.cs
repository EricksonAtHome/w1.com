using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Products;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Navigation;

/// <summary>
/// The menu bar and footer shared by every DIRACO website. Administrators edit one document and choose per link on
/// which sites it is shown; each website asks for its own view of it (<see cref="GetPublicAsync"/>).
/// </summary>
public sealed class NavigationService
{
    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;

    public NavigationService(IApplicationDbContext db, CmsAccessService access)
    {
        _db = db;
        _access = access;
    }

    public async Task<NavigationAdminDto> GetAdminAsync(CancellationToken ct)
    {
        await _access.RequireAsync(NavigationResources.Shared, CmsActions.Read, ct);
        var row = await _db.SharedNavigations.AsNoTracking().FirstOrDefaultAsync(n => n.Key == SharedNavigation.SharedKey, ct);
        return await ToAdminAsync(row, ct);
    }

    public async Task<NavigationAdminDto> UpdateAsync(NavigationUpdateInput input, CancellationToken ct)
    {
        await _access.RequireAsync(NavigationResources.Shared, CmsActions.Update, ct);
        if (input.Document is null) throw CmsException.Invalid("Send the navigation.", new { document = "Required." });

        var row = await _db.SharedNavigations.FirstOrDefaultAsync(n => n.Key == SharedNavigation.SharedKey, ct);
        var current = row?.Revision ?? 0;
        if (input.Revision != current)
            throw CmsException.Conflict("REVISION_CHANGED", "Someone else changed the navigation while you were editing. Reload to see their changes.",
                new { revision = current });

        var sites = await SiteKeysAsync(ct);
        var (doc, errors) = NavigationRules.Normalize(input.Document, sites);
        if (errors.Count > 0) throw CmsException.Invalid("Check the navigation.", errors);

        var before = row is null ? NavigationRules.Default() : Read(row);
        var now = DateTime.UtcNow;
        if (row is null)
        {
            row = new SharedNavigation { Key = SharedNavigation.SharedKey, CreatedAtUtc = now };
            _db.SharedNavigations.Add(row);
        }
        row.DocumentJson = CmsJson.Serialize(doc);
        row.Revision = current + 1;
        row.UpdatedAtUtc = now;
        row.UpdatedById = _access.Context.UserId;

        CmsAudit.Add(_db, _access.Context, "navigation.update", "navigation", SharedNavigation.SharedKey,
            new { revision = row.Revision, header = doc.Header.Count, footerGroups = doc.Footer.Count }, before: before, after: doc);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Two saves at once: the unique key or the revision check stopped the second one.
            throw CmsException.Conflict("REVISION_CHANGED", "Someone else changed the navigation while you were editing. Reload to see their changes.");
        }
        return await ToAdminAsync(row, ct);
    }

    /// <summary>
    /// What one website shows: <see cref="NavigationSites.Main"/> or a product key. Open to everyone, as the websites
    /// render it for visitors; a product that is not live yet still gets its view, for previews.
    /// </summary>
    public async Task<PublicNavigationDto> GetPublicAsync(string? site, string? lang, CancellationToken ct)
    {
        var key = (site ?? NavigationSites.Main).Trim().ToLowerInvariant();
        if (key != NavigationSites.Main && !await _db.Products.AsNoTracking().AnyAsync(p => p.Key == key, ct))
            throw CmsException.NotFound("The site");

        var row = await _db.SharedNavigations.AsNoTracking().FirstOrDefaultAsync(n => n.Key == SharedNavigation.SharedKey, ct);
        var doc = row is null ? NavigationRules.Default() : Read(row);
        var hosts = await _db.ProductDomains.AsNoTracking().Select(d => d.Host).ToListAsync(ct);
        var internalHosts = new HashSet<string>(hosts.Select(h => h.ToLowerInvariant()), StringComparer.Ordinal);
        if (doc.MainSiteUrl is not null && Uri.TryCreate(doc.MainSiteUrl, UriKind.Absolute, out var main)) internalHosts.Add(main.Host.ToLowerInvariant());
        return NavigationRules.ForSite(doc, key, lang, internalHosts);
    }

    private async Task<NavigationAdminDto> ToAdminAsync(SharedNavigation? row, CancellationToken ct)
    {
        var products = await _db.Products.AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => new { p.Key, p.Name, p.Status, Primary = p.Domains.Where(d => d.IsPrimary).Select(d => d.Host).FirstOrDefault() })
            .ToListAsync(ct);
        var sites = new List<NavigationSiteDto> { new(NavigationSites.Main, "Main website", "main", null, null) };
        sites.AddRange(products.Select(p => new NavigationSiteDto(p.Key, p.Name, "product", p.Status, p.Primary is null ? null : ProductHost.Display(p.Primary))));

        string? updatedBy = null;
        if (row?.UpdatedById is { } userId)
            updatedBy = await _db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync(ct);

        return new NavigationAdminDto(
            row is null ? NavigationRules.Default() : Read(row),
            row?.Revision ?? 0,
            row is null,
            NavigationRules.Default(),
            sites,
            row?.UpdatedAtUtc,
            updatedBy,
            await _access.CanAsync(NavigationResources.Shared, CmsActions.Update, ct));
    }

    private async Task<IReadOnlyCollection<string>> SiteKeysAsync(CancellationToken ct)
    {
        var keys = await _db.Products.AsNoTracking().Select(p => p.Key).ToListAsync(ct);
        keys.Add(NavigationSites.Main);
        return keys;
    }

    private static NavigationDocument Read(SharedNavigation row) => CmsJson.Deserialize(row.DocumentJson, NavigationRules.Default());
}
