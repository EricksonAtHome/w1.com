using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/search")]
[EnableRateLimiting("search")]
[Produces("application/json")]
public class SearchController : ControllerBase
{
    private readonly ISearchService _searchService;

    public SearchController(ISearchService searchService)
    {
        _searchService = searchService;
    }

    /// <summary>
    /// Unified search across News, Articles, Podcasts, Audio, Books, Radio stations, and Creators
    /// </summary>
    /// <param name="q">Search query keywords</param>
    /// <param name="type">Entity filter: all, news, podcasts, audio, books, radio, creators</param>
    /// <param name="page">Page number</param>
    /// <param name="pageSize">Page size</param>
    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] string? q, [FromQuery] string? type = "all", [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(q))
            return Ok(new { results = Array.Empty<object>() });

        // Bound parameters to prevent abuse
        q = q.Trim();
        if (q.Length > 200)
            q = q.Substring(0, 200);

        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        var results = await _searchService.SearchAsync(q, type, page, pageSize, ct);
        var formatted = results.Items.Select(r => new
        {
            type = r.Type.ToLowerInvariant(),
            id = r.Id.ToString(),
            title = r.Title,
            description = r.Description ?? string.Empty
        });

        return Ok(new { results = formatted });
    }
}

[ApiController]
[Route("api/v1/categories")]
[Produces("application/json")]
public class CategoriesController : ControllerBase
{
    private readonly IApplicationDbContext _db;

    public CategoriesController(IApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// List all categories
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetCategories(CancellationToken ct)
    {
        var categories = await _db.Categories
            .OrderBy(c => c.SortOrder)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Slug, c.Description, c.Icon, c.ParentCategoryId, c.SortOrder))
            .ToListAsync(ct);

        return Ok(categories);
    }

    /// <summary>
    /// Create new category (Admin)
    /// </summary>
    [Authorize(Roles = "Admin,SuperAdmin")]
    [HttpPost]
    public async Task<IActionResult> CreateCategory([FromBody] CreateCategoryRequest request, CancellationToken ct)
    {
        var category = new Category
        {
            Name = request.Name.Trim(),
            Slug = request.Slug.Trim().ToLowerInvariant(),
            Description = request.Description?.Trim(),
            Icon = request.Icon,
            ParentCategoryId = request.ParentCategoryId,
            SortOrder = request.SortOrder
        };

        _db.Categories.Add(category);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetCategories), new { id = category.Id }, new CategoryDto(
            category.Id, category.Name, category.Slug, category.Description, category.Icon, category.ParentCategoryId, category.SortOrder
        ));
    }
}

[ApiController]
[Route("api/v1/tags")]
[Produces("application/json")]
public class TagsController : ControllerBase
{
    private readonly IApplicationDbContext _db;

    public TagsController(IApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// List popular tags
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetTags([FromQuery] int limit = 50, CancellationToken ct = default)
    {
        var tags = await _db.Tags
            .OrderByDescending(t => t.UsageCount)
            .Take(limit)
            .Select(t => new TagDto(t.Id, t.Name, t.Slug, t.UsageCount))
            .ToListAsync(ct);

        return Ok(tags);
    }
}
