using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Services;

namespace ArabicDiraco.Api.Controllers.v1;

/// <summary>
/// Public, read-only content for websites managed by the ArabicDiraco CMS (for example the DIRACO corporate site).
/// Only published pages and entries are returned.
/// </summary>
[ApiController]
[Route("api/v1/sites/{key}")]
[EnableRateLimiting("public")]
[Produces("application/json")]
public class SitesController : ControllerBase
{
    private readonly SiteContentService _sites;

    public SitesController(SiteContentService sites)
    {
        _sites = sites;
    }

    /// <summary>Site settings: identity, contact details, navigation, footer and default SEO.</summary>
    [HttpGet]
    public async Task<IActionResult> GetSite(string key, [FromQuery] string? lang, CancellationToken ct)
    {
        var result = await _sites.GetSiteAsync(key, ct, Language(lang));
        return result.IsFailure ? NotFound(new { error = result.Error }) : Ok(result.Value);
    }

    /// <summary>Published pages (slug and title only), for menus and sitemaps.</summary>
    [HttpGet("pages")]
    public async Task<IActionResult> GetPages(string key, [FromQuery] string? lang, CancellationToken ct)
    {
        var result = await _sites.GetPagesAsync(key, includeDrafts: false, ct, Language(lang));
        return result.IsFailure ? NotFound(new { error = result.Error }) : Ok(result.Value);
    }

    /// <summary>A published page by its slug, e.g. "home", "about" or "corporate/governance".</summary>
    [HttpGet("pages/{**slug}")]
    public async Task<IActionResult> GetPage(string key, string slug, [FromQuery] string? lang, CancellationToken ct)
    {
        var result = await _sites.GetPageBySlugAsync(key, slug, ct, Language(lang));
        return result.IsFailure ? NotFound(new { error = result.Error }) : Ok(result.Value);
    }

    /// <summary>Published entries of a collection, e.g. "divisions", "news" or "leadership".</summary>
    [HttpGet("entries")]
    public async Task<IActionResult> GetEntries(
        string key,
        [FromQuery] string? collection,
        [FromQuery] bool featured = false,
        [FromQuery] int limit = 0,
        [FromQuery] string? lang = null,
        CancellationToken ct = default)
    {
        var result = await _sites.GetEntriesAsync(key, collection, includeDrafts: false, featured, limit, ct, Language(lang));
        return result.IsFailure ? NotFound(new { error = result.Error }) : Ok(result.Value);
    }

    /// <summary>A published entry by collection and slug.</summary>
    [HttpGet("entries/{collection}/{slug}")]
    public async Task<IActionResult> GetEntry(string key, string collection, string slug, [FromQuery] string? lang, CancellationToken ct)
    {
        var result = await _sites.GetEntryBySlugAsync(key, collection, slug, ct, Language(lang));
        return result.IsFailure ? NotFound(new { error = result.Error }) : Ok(result.Value);
    }

    /// <summary>
    /// The language to show: "ar" for Arabic, anything else English (texts that are not translated stay English).
    /// Visitors never receive the stored translations themselves.
    /// </summary>
    private static string Language(string? lang) => SiteTranslations.NormalizeLanguage(lang) ?? "en";
}

/// <summary>
/// CMS administration of websites: settings, pages and collection entries, drafts included.
/// </summary>
[ApiController]
[Route("api/v1/admin/sites")]
[Authorize(Policy = "Editorial")]
[Produces("application/json")]
public class AdminSitesController : ControllerBase
{
    private readonly SiteContentService _sites;

    public AdminSitesController(SiteContentService sites)
    {
        _sites = sites;
    }

    [HttpGet]
    public async Task<IActionResult> GetSites(CancellationToken ct) => Ok(await _sites.GetSitesAsync(ct));

    [HttpGet("{key}")]
    public async Task<IActionResult> GetSite(string key, CancellationToken ct)
    {
        var result = await _sites.GetSiteAsync(key, ct);
        return result.IsFailure ? NotFound(new { error = result.Error }) : Ok(result.Value);
    }

    /// <summary>Create or update a site's global settings.</summary>
    [HttpPut("{key}")]
    public async Task<IActionResult> SaveSite(string key, [FromBody] UpsertSiteRequest request, CancellationToken ct)
    {
        var result = await _sites.UpsertSiteAsync(key, request, ct);
        return result.IsFailure ? BadRequest(new { error = result.Error }) : Ok(result.Value);
    }

    // Pages

    [HttpGet("{key}/pages")]
    public async Task<IActionResult> GetPages(string key, CancellationToken ct)
    {
        var result = await _sites.GetPagesAsync(key, includeDrafts: true, ct);
        return result.IsFailure ? NotFound(new { error = result.Error }) : Ok(result.Value);
    }

    [HttpGet("{key}/pages/{id:guid}")]
    public async Task<IActionResult> GetPage(string key, Guid id, CancellationToken ct)
    {
        var result = await _sites.GetPageByIdAsync(key, id, ct);
        return result.IsFailure ? NotFound(new { error = result.Error }) : Ok(result.Value);
    }

    [HttpPost("{key}/pages")]
    public async Task<IActionResult> CreatePage(string key, [FromBody] UpsertSitePageRequest request, CancellationToken ct)
    {
        var result = await _sites.SavePageAsync(key, null, request, ct);
        return result.IsFailure ? BadRequest(new { error = result.Error }) : Ok(result.Value);
    }

    [HttpPut("{key}/pages/{id:guid}")]
    public async Task<IActionResult> UpdatePage(string key, Guid id, [FromBody] UpsertSitePageRequest request, CancellationToken ct)
    {
        var result = await _sites.SavePageAsync(key, id, request, ct);
        return result.IsFailure ? BadRequest(new { error = result.Error }) : Ok(result.Value);
    }

    [HttpDelete("{key}/pages/{id:guid}")]
    public async Task<IActionResult> DeletePage(string key, Guid id, CancellationToken ct)
    {
        var result = await _sites.DeletePageAsync(key, id, ct);
        return result.IsFailure ? NotFound(new { error = result.Error }) : NoContent();
    }

    // Collection entries

    [HttpGet("{key}/collections")]
    public async Task<IActionResult> GetCollectionCounts(string key, CancellationToken ct)
    {
        var result = await _sites.GetCollectionCountsAsync(key, ct);
        return result.IsFailure ? NotFound(new { error = result.Error }) : Ok(result.Value);
    }

    [HttpGet("{key}/entries")]
    public async Task<IActionResult> GetEntries(string key, [FromQuery] string? collection, CancellationToken ct)
    {
        var result = await _sites.GetEntriesAsync(key, collection, includeDrafts: true, featuredOnly: false, limit: 0, ct);
        return result.IsFailure ? NotFound(new { error = result.Error }) : Ok(result.Value);
    }

    [HttpGet("{key}/entries/{id:guid}")]
    public async Task<IActionResult> GetEntry(string key, Guid id, CancellationToken ct)
    {
        var result = await _sites.GetEntryByIdAsync(key, id, ct);
        return result.IsFailure ? NotFound(new { error = result.Error }) : Ok(result.Value);
    }

    [HttpPost("{key}/entries")]
    public async Task<IActionResult> CreateEntry(string key, [FromBody] UpsertSiteEntryRequest request, CancellationToken ct)
    {
        var result = await _sites.SaveEntryAsync(key, null, request, ct);
        return result.IsFailure ? BadRequest(new { error = result.Error }) : Ok(result.Value);
    }

    [HttpPut("{key}/entries/{id:guid}")]
    public async Task<IActionResult> UpdateEntry(string key, Guid id, [FromBody] UpsertSiteEntryRequest request, CancellationToken ct)
    {
        var result = await _sites.SaveEntryAsync(key, id, request, ct);
        return result.IsFailure ? BadRequest(new { error = result.Error }) : Ok(result.Value);
    }

    [HttpDelete("{key}/entries/{id:guid}")]
    public async Task<IActionResult> DeleteEntry(string key, Guid id, CancellationToken ct)
    {
        var result = await _sites.DeleteEntryAsync(key, id, ct);
        return result.IsFailure ? NotFound(new { error = result.Error }) : NoContent();
    }
}
