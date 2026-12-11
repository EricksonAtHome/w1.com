using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Services;

/// <summary>
/// Content for websites managed by the ArabicDiraco CMS: site settings, pages and collection entries.
/// </summary>
public class SiteContentService
{
    private static readonly Regex KeyPattern = new("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.Compiled);
    private static readonly Regex SlugPattern = new("^[a-z0-9]+(?:-[a-z0-9]+)*(?:/[a-z0-9]+(?:-[a-z0-9]+)*)*$", RegexOptions.Compiled);

    private readonly IApplicationDbContext _db;

    public SiteContentService(IApplicationDbContext db)
    {
        _db = db;
    }

    // ---------------------------------------------------------------- Sites

    public async Task<List<SiteDto>> GetSitesAsync(CancellationToken ct)
    {
        var sites = await _db.Sites.AsNoTracking().OrderBy(s => s.Name).ToListAsync(ct);
        return sites.Select(ToDto).ToList();
    }

    /// <summary>
    /// A site's settings. With <paramref name="lang"/> the texts are in that language (English where not translated)
    /// and the stored translations are left out; without it the translations are included for editors.
    /// </summary>
    public async Task<Result<SiteDto>> GetSiteAsync(string key, CancellationToken ct, string? lang = null)
    {
        var site = await FindSiteAsync(key, ct);
        return site is null ? Result<SiteDto>.Failure("Site not found") : Result<SiteDto>.Success(Public(ToDto(site), site.TranslationsJson, lang));
    }

    public async Task<Result<SiteDto>> UpsertSiteAsync(string key, UpsertSiteRequest request, CancellationToken ct)
    {
        key = (key ?? string.Empty).Trim().ToLowerInvariant();
        if (!KeyPattern.IsMatch(key))
            return Result<SiteDto>.Failure("Site key may only contain lowercase letters, numbers and hyphens");
        if (string.IsNullOrWhiteSpace(request.Name))
            return Result<SiteDto>.Failure("Site name is required");

        var links = new[] { request.Navigation, request.FooterLinks, request.SocialLinks };
        if (links.Any(l => l.HasValue && l.Value.ValueKind != JsonValueKind.Array))
            return Result<SiteDto>.Failure("Navigation, footer links and social links must be lists");
        var (translations, translationError) = SiteTranslations.Validate(request.Translations);
        if (translationError is not null) return Result<SiteDto>.Failure(translationError);

        var site = await _db.Sites.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (site is null)
        {
            site = new Site { Key = key };
            _db.Sites.Add(site);
        }
        else
        {
            site.UpdatedAtUtc = DateTime.UtcNow;
        }

        site.Name = request.Name.Trim();
        site.Tagline = Clean(request.Tagline);
        site.LogoUrl = Clean(request.LogoUrl);
        site.ContactEmail = Clean(request.ContactEmail);
        site.ContactPhone = Clean(request.ContactPhone);
        site.Address = Clean(request.Address);
        site.FooterText = Clean(request.FooterText);
        site.LegalNotice = Clean(request.LegalNotice);
        if (request.Navigation.HasValue) site.NavigationJson = request.Navigation.Value.GetRawText();
        if (request.FooterLinks.HasValue) site.FooterLinksJson = request.FooterLinks.Value.GetRawText();
        if (request.SocialLinks.HasValue) site.SocialLinksJson = request.SocialLinks.Value.GetRawText();
        site.DefaultSeoTitle = Clean(request.DefaultSeoTitle);
        site.DefaultSeoDescription = Clean(request.DefaultSeoDescription);
        site.DefaultOgImageUrl = Clean(request.DefaultOgImageUrl);
        if (request.Translations.HasValue) site.TranslationsJson = translations!;

        await _db.SaveChangesAsync(ct);
        return Result<SiteDto>.Success(ToDto(site));
    }

    // ---------------------------------------------------------------- Pages

    public async Task<Result<List<SitePageSummaryDto>>> GetPagesAsync(string key, bool includeDrafts, CancellationToken ct, string? lang = null)
    {
        var site = await FindSiteAsync(key, ct);
        if (site is null) return Result<List<SitePageSummaryDto>>.Failure("Site not found");

        var query = _db.SitePages.AsNoTracking().Where(p => p.SiteId == site.Id);
        if (!includeDrafts) query = query.Where(p => p.IsPublished);

        var pages = await query
            .OrderBy(p => p.SortOrder).ThenBy(p => p.Slug)
            .Select(p => new { Summary = new SitePageSummaryDto(p.Id, p.Slug, p.Title, p.Kicker, p.IsPublished, p.SortOrder, p.UpdatedAtUtc ?? p.CreatedAtUtc), p.TranslationsJson })
            .ToListAsync(ct);
        return Result<List<SitePageSummaryDto>>.Success(pages.Select(p => SiteTranslations.Localize(p.Summary, p.TranslationsJson, lang)).ToList());
    }

    public async Task<Result<SitePageDto>> GetPageBySlugAsync(string key, string slug, CancellationToken ct, string? lang = null)
    {
        var site = await FindSiteAsync(key, ct);
        if (site is null) return Result<SitePageDto>.Failure("Site not found");

        slug = NormalizeSlug(slug);
        var page = await _db.SitePages.AsNoTracking()
            .FirstOrDefaultAsync(p => p.SiteId == site.Id && p.Slug == slug && p.IsPublished, ct);
        return page is null ? Result<SitePageDto>.Failure("Page not found") : Result<SitePageDto>.Success(Public(ToDto(page), page.TranslationsJson, lang));
    }

    public async Task<Result<SitePageDto>> GetPageByIdAsync(string key, Guid id, CancellationToken ct)
    {
        var site = await FindSiteAsync(key, ct);
        if (site is null) return Result<SitePageDto>.Failure("Site not found");

        var page = await _db.SitePages.AsNoTracking().FirstOrDefaultAsync(p => p.SiteId == site.Id && p.Id == id, ct);
        return page is null ? Result<SitePageDto>.Failure("Page not found") : Result<SitePageDto>.Success(ToDto(page));
    }

    public async Task<Result<SitePageDto>> SavePageAsync(string key, Guid? id, UpsertSitePageRequest request, CancellationToken ct)
    {
        var site = await FindSiteAsync(key, ct);
        if (site is null) return Result<SitePageDto>.Failure("Site not found");

        var slug = NormalizeSlug(request.Slug);
        if (!SlugPattern.IsMatch(slug))
            return Result<SitePageDto>.Failure("Slug may only contain lowercase letters, numbers, hyphens and slashes");
        if (string.IsNullOrWhiteSpace(request.Title))
            return Result<SitePageDto>.Failure("Title is required");
        if (request.Sections.HasValue && request.Sections.Value.ValueKind != JsonValueKind.Array)
            return Result<SitePageDto>.Failure("Sections must be a list");
        var (translations, translationError) = SiteTranslations.Validate(request.Translations);
        if (translationError is not null) return Result<SitePageDto>.Failure(translationError);

        var duplicate = await _db.SitePages.AnyAsync(p => p.SiteId == site.Id && p.Slug == slug && p.Id != (id ?? Guid.Empty), ct);
        if (duplicate) return Result<SitePageDto>.Failure($"A page with the slug \"{slug}\" already exists");

        SitePage? page;
        if (id.HasValue)
        {
            page = await _db.SitePages.FirstOrDefaultAsync(p => p.SiteId == site.Id && p.Id == id.Value, ct);
            if (page is null) return Result<SitePageDto>.Failure("Page not found");
            page.UpdatedAtUtc = DateTime.UtcNow;
        }
        else
        {
            page = new SitePage { SiteId = site.Id };
            _db.SitePages.Add(page);
        }

        page.Slug = slug;
        page.Title = request.Title.Trim();
        page.Kicker = Clean(request.Kicker);
        page.Summary = Clean(request.Summary);
        page.HeroImageUrl = Clean(request.HeroImageUrl);
        page.BackHref = Clean(request.BackHref);
        page.BackLabel = Clean(request.BackLabel);
        if (request.Sections.HasValue) page.SectionsJson = request.Sections.Value.GetRawText();
        page.SeoTitle = Clean(request.SeoTitle);
        page.SeoDescription = Clean(request.SeoDescription);
        page.OgImageUrl = Clean(request.OgImageUrl);
        page.IsPublished = request.IsPublished;
        page.SortOrder = request.SortOrder;
        if (request.Translations.HasValue) page.TranslationsJson = translations!;

        await _db.SaveChangesAsync(ct);
        return Result<SitePageDto>.Success(ToDto(page));
    }

    public async Task<Result> DeletePageAsync(string key, Guid id, CancellationToken ct)
    {
        var site = await FindSiteAsync(key, ct);
        if (site is null) return Result.Failure("Site not found");

        var page = await _db.SitePages.FirstOrDefaultAsync(p => p.SiteId == site.Id && p.Id == id, ct);
        if (page is null) return Result.Failure("Page not found");

        page.IsDeleted = true;
        page.DeletedAtUtc = DateTime.UtcNow;
        // Free the slug so a new page can use it.
        page.Slug = $"{page.Slug}--deleted-{page.Id:N}";
        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }

    // ---------------------------------------------------------------- Entries

    public async Task<Result<List<SiteCollectionCountDto>>> GetCollectionCountsAsync(string key, CancellationToken ct)
    {
        var site = await FindSiteAsync(key, ct);
        if (site is null) return Result<List<SiteCollectionCountDto>>.Failure("Site not found");

        var counts = await _db.SiteEntries.AsNoTracking()
            .Where(e => e.SiteId == site.Id)
            .GroupBy(e => e.Collection)
            .Select(g => new SiteCollectionCountDto(g.Key, g.Count()))
            .ToListAsync(ct);
        return Result<List<SiteCollectionCountDto>>.Success(counts);
    }

    public async Task<Result<List<SiteEntryDto>>> GetEntriesAsync(
        string key, string? collection, bool includeDrafts, bool featuredOnly, int limit, CancellationToken ct, string? lang = null)
    {
        var site = await FindSiteAsync(key, ct);
        if (site is null) return Result<List<SiteEntryDto>>.Failure("Site not found");

        var query = _db.SiteEntries.AsNoTracking().Where(e => e.SiteId == site.Id);
        if (!string.IsNullOrWhiteSpace(collection))
        {
            var c = collection.Trim().ToLowerInvariant();
            query = query.Where(e => e.Collection == c);
        }
        if (!includeDrafts) query = query.Where(e => e.IsPublished);
        if (featuredOnly) query = query.Where(e => e.IsFeatured);

        query = query
            .OrderBy(e => e.SortOrder)
            .ThenByDescending(e => e.PublishedAtUtc ?? e.CreatedAtUtc)
            .ThenBy(e => e.Title);
        if (limit > 0) query = query.Take(Math.Min(limit, 500));

        var entries = await query.ToListAsync(ct);
        return Result<List<SiteEntryDto>>.Success(entries.Select(e => Public(ToDto(e), e.TranslationsJson, lang)).ToList());
    }

    public async Task<Result<SiteEntryDto>> GetEntryBySlugAsync(string key, string collection, string slug, CancellationToken ct, string? lang = null)
    {
        var site = await FindSiteAsync(key, ct);
        if (site is null) return Result<SiteEntryDto>.Failure("Site not found");

        var c = (collection ?? string.Empty).Trim().ToLowerInvariant();
        var s = NormalizeSlug(slug);
        var entry = await _db.SiteEntries.AsNoTracking()
            .FirstOrDefaultAsync(e => e.SiteId == site.Id && e.Collection == c && e.Slug == s && e.IsPublished, ct);
        return entry is null ? Result<SiteEntryDto>.Failure("Entry not found") : Result<SiteEntryDto>.Success(Public(ToDto(entry), entry.TranslationsJson, lang));
    }

    public async Task<Result<SiteEntryDto>> GetEntryByIdAsync(string key, Guid id, CancellationToken ct)
    {
        var site = await FindSiteAsync(key, ct);
        if (site is null) return Result<SiteEntryDto>.Failure("Site not found");

        var entry = await _db.SiteEntries.AsNoTracking().FirstOrDefaultAsync(e => e.SiteId == site.Id && e.Id == id, ct);
        return entry is null ? Result<SiteEntryDto>.Failure("Entry not found") : Result<SiteEntryDto>.Success(ToDto(entry));
    }

    public async Task<Result<SiteEntryDto>> SaveEntryAsync(string key, Guid? id, UpsertSiteEntryRequest request, CancellationToken ct)
    {
        var site = await FindSiteAsync(key, ct);
        if (site is null) return Result<SiteEntryDto>.Failure("Site not found");

        var collection = (request.Collection ?? string.Empty).Trim().ToLowerInvariant();
        if (!KeyPattern.IsMatch(collection))
            return Result<SiteEntryDto>.Failure("Collection may only contain lowercase letters, numbers and hyphens");
        var slug = NormalizeSlug(request.Slug);
        if (!KeyPattern.IsMatch(slug))
            return Result<SiteEntryDto>.Failure("Slug may only contain lowercase letters, numbers and hyphens");
        if (string.IsNullOrWhiteSpace(request.Title))
            return Result<SiteEntryDto>.Failure("Title is required");
        if (request.Fields.HasValue && request.Fields.Value.ValueKind != JsonValueKind.Array)
            return Result<SiteEntryDto>.Failure("Fields must be a list");
        var (translations, translationError) = SiteTranslations.Validate(request.Translations);
        if (translationError is not null) return Result<SiteEntryDto>.Failure(translationError);

        var duplicate = await _db.SiteEntries.AnyAsync(
            e => e.SiteId == site.Id && e.Collection == collection && e.Slug == slug && e.Id != (id ?? Guid.Empty), ct);
        if (duplicate) return Result<SiteEntryDto>.Failure($"An item with the slug \"{slug}\" already exists in {collection}");

        SiteEntry? entry;
        if (id.HasValue)
        {
            entry = await _db.SiteEntries.FirstOrDefaultAsync(e => e.SiteId == site.Id && e.Id == id.Value, ct);
            if (entry is null) return Result<SiteEntryDto>.Failure("Entry not found");
            entry.UpdatedAtUtc = DateTime.UtcNow;
        }
        else
        {
            entry = new SiteEntry { SiteId = site.Id };
            _db.SiteEntries.Add(entry);
        }

        entry.Collection = collection;
        entry.Slug = slug;
        entry.Title = request.Title.Trim();
        entry.Kicker = Clean(request.Kicker);
        entry.Summary = Clean(request.Summary);
        entry.Body = Clean(request.Body);
        entry.ImageUrl = Clean(request.ImageUrl);
        entry.Link = Clean(request.Link);
        if (request.Fields.HasValue) entry.FieldsJson = request.Fields.Value.GetRawText();
        entry.SeoTitle = Clean(request.SeoTitle);
        entry.SeoDescription = Clean(request.SeoDescription);
        entry.IsPublished = request.IsPublished;
        entry.IsFeatured = request.IsFeatured;
        entry.SortOrder = request.SortOrder;
        if (request.Translations.HasValue) entry.TranslationsJson = translations!;
        entry.PublishedAtUtc = request.PublishedAtUtc?.ToUniversalTime()
            ?? entry.PublishedAtUtc
            ?? (request.IsPublished ? DateTime.UtcNow : null);

        await _db.SaveChangesAsync(ct);
        return Result<SiteEntryDto>.Success(ToDto(entry));
    }

    public async Task<Result> DeleteEntryAsync(string key, Guid id, CancellationToken ct)
    {
        var site = await FindSiteAsync(key, ct);
        if (site is null) return Result.Failure("Site not found");

        var entry = await _db.SiteEntries.FirstOrDefaultAsync(e => e.SiteId == site.Id && e.Id == id, ct);
        if (entry is null) return Result.Failure("Entry not found");

        entry.IsDeleted = true;
        entry.DeletedAtUtc = DateTime.UtcNow;
        entry.Slug = $"{entry.Slug}--deleted-{entry.Id:N}";
        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }

    // ---------------------------------------------------------------- Helpers

    private Task<Site?> FindSiteAsync(string key, CancellationToken ct)
    {
        var k = (key ?? string.Empty).Trim().ToLowerInvariant();
        return _db.Sites.AsNoTracking().FirstOrDefaultAsync(s => s.Key == k, ct);
    }

    private static string NormalizeSlug(string? slug) =>
        (slug ?? string.Empty).Trim().Trim('/').ToLowerInvariant();

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static JsonElement Parse(string? json)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "[]" : json);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            using var empty = JsonDocument.Parse("[]");
            return empty.RootElement.Clone();
        }
    }

    /// <summary>
    /// Content for a visitor (any <paramref name="lang"/>, "en" included): in that language, without the stored
    /// translations. Editors pass no language and get the content with its translations.
    /// </summary>
    private static SiteDto Public(SiteDto dto, string? translationsJson, string? lang) =>
        lang is null ? dto : SiteTranslations.Localize(dto, translationsJson, lang) with { Translations = SiteTranslations.Empty() };

    private static SitePageDto Public(SitePageDto dto, string? translationsJson, string? lang) =>
        lang is null ? dto : SiteTranslations.Localize(dto, translationsJson, lang) with { Translations = SiteTranslations.Empty() };

    private static SiteEntryDto Public(SiteEntryDto dto, string? translationsJson, string? lang) =>
        lang is null ? dto : SiteTranslations.Localize(dto, translationsJson, lang) with { Translations = SiteTranslations.Empty() };

    private static SiteDto ToDto(Site s) => new(
        s.Id, s.Key, s.Name, s.Tagline, s.LogoUrl, s.ContactEmail, s.ContactPhone, s.Address,
        s.FooterText, s.LegalNotice,
        Parse(s.NavigationJson), Parse(s.FooterLinksJson), Parse(s.SocialLinksJson),
        s.DefaultSeoTitle, s.DefaultSeoDescription, s.DefaultOgImageUrl,
        s.UpdatedAtUtc ?? s.CreatedAtUtc, SiteTranslations.ToElement(s.TranslationsJson));

    private static SitePageDto ToDto(SitePage p) => new(
        p.Id, p.Slug, p.Title, p.Kicker, p.Summary, p.HeroImageUrl, p.BackHref, p.BackLabel,
        Parse(p.SectionsJson), p.SeoTitle, p.SeoDescription, p.OgImageUrl,
        p.IsPublished, p.SortOrder, p.UpdatedAtUtc ?? p.CreatedAtUtc, SiteTranslations.ToElement(p.TranslationsJson));

    private static SiteEntryDto ToDto(SiteEntry e) => new(
        e.Id, e.Collection, e.Slug, e.Title, e.Kicker, e.Summary, e.Body, e.ImageUrl, e.Link,
        Parse(e.FieldsJson), e.SeoTitle, e.SeoDescription,
        e.IsPublished, e.IsFeatured, e.SortOrder, e.PublishedAtUtc, e.UpdatedAtUtc ?? e.CreatedAtUtc, SiteTranslations.ToElement(e.TranslationsJson));
}
