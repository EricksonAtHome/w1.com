using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/discovery")]
[Produces("application/json")]
public class DiscoveryController : ControllerBase
{
    private readonly IRecommendationService _recommendationService;
    private readonly ITrendingService _trendingService;
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public DiscoveryController(
        IRecommendationService recommendationService,
        ITrendingService trendingService,
        IApplicationDbContext db,
        ICurrentUserService currentUser)
    {
        _recommendationService = recommendationService;
        _trendingService = trendingService;
        _db = db;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Get personalized discovery feed (featured, trending, for you, recent)
    /// </summary>
    [HttpGet("feed")]
    public async Task<IActionResult> GetFeed([FromQuery] int limit = 20, CancellationToken ct = default)
    {
        var feed = await _recommendationService.GetDiscoveryFeedAsync(_currentUser.UserId, limit, ct);
        return Ok(feed);
    }

    /// <summary>
    /// Get trending content with multi-factor scoring and recency decay
    /// </summary>
    [HttpGet("trending")]
    public async Task<IActionResult> GetTrending(
        [FromQuery] string? type,
        [FromQuery] string? window = "week",
        [FromQuery] int limit = 20,
        CancellationToken ct = default)
    {
        var trending = await _trendingService.GetTrendingAsync(type, window, limit, ct);
        return Ok(trending);
    }

    /// <summary>
    /// Get active editorially curated featured items
    /// </summary>
    [HttpGet("featured")]
    public async Task<IActionResult> GetFeatured(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var featured = await _db.FeaturedContents
            .Where(f => (f.StartAtUtc == null || f.StartAtUtc <= now) && (f.EndAtUtc == null || f.EndAtUtc >= now))
            .OrderBy(f => f.Position)
            .Take(20)
            .ToListAsync(ct);

        var dtoList = new List<FeaturedContentDto>();
        foreach (var f in featured)
        {
            string? title = null;
            string? description = null;
            string? imageUrl = null;

            if (f.ContentType == ContentType.NewsArticle)
            {
                var a = await _db.Articles.FindAsync([f.ContentId], ct);
                if (a != null) { title = a.Title; description = a.Summary; imageUrl = a.CoverImageUrl; }
            }
            else if (f.ContentType == ContentType.Podcast)
            {
                var p = await _db.Podcasts.FindAsync([f.ContentId], ct);
                if (p != null) { title = p.Title; description = p.Description; imageUrl = p.CoverImageUrl; }
            }
            else if (f.ContentType == ContentType.PodcastEpisode)
            {
                var ep = await _db.PodcastEpisodes.Include(e => e.Podcast).FirstOrDefaultAsync(e => e.Id == f.ContentId, ct);
                if (ep != null) { title = ep.Title; description = ep.Description; imageUrl = ep.Podcast?.CoverImageUrl; }
            }
            else if (f.ContentType == ContentType.AudioTrack)
            {
                var t = await _db.AudioTracks.FindAsync([f.ContentId], ct);
                if (t != null) { title = t.Title; description = t.Description; imageUrl = t.ArtworkUrl; }
            }
            else if (f.ContentType == ContentType.Book)
            {
                var b = await _db.Books.FindAsync([f.ContentId], ct);
                if (b != null) { title = b.Title; description = b.Description; imageUrl = b.CoverImageUrl; }
            }

            dtoList.Add(new FeaturedContentDto(
                f.Id, f.ContentType, f.ContentId, f.Position, title, description, imageUrl, f.StartAtUtc, f.EndAtUtc, f.CreatedById, f.CreatedAtUtc
            ));
        }

        return Ok(dtoList);
    }

    /// <summary>
    /// Get personalized recommendations with explainability reasons
    /// </summary>
    [HttpGet("recommendations")]
    public async Task<IActionResult> GetRecommendations([FromQuery] int limit = 20, CancellationToken ct = default)
    {
        var recommendations = await _recommendationService.GetRecommendationsAsync(_currentUser.UserId, limit, ct);
        return Ok(recommendations);
    }

    /// <summary>
    /// Discover creators with optional search and pagination
    /// </summary>
    [HttpGet("creators")]
    public async Task<IActionResult> GetCreators(
        [FromQuery] string? query = null,
        [FromQuery] int limit = 20,
        [FromQuery] int offset = 0,
        CancellationToken ct = default)
    {
        var q = _db.CreatorProfiles.Include(c => c.User).AsQueryable();
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim().ToLower();
            q = q.Where(c => c.DisplayName.ToLower().Contains(term) ||
                             c.User.Username.ToLower().Contains(term) ||
                             (c.Bio != null && c.Bio.ToLower().Contains(term)));
        }

        var creators = await q
            .OrderByDescending(c => c.FollowerCount)
            .Skip(offset)
            .Take(limit)
            .Select(c => new CreatorProfileSummaryDto(
                c.Id,
                c.UserId,
                c.User.Username,
                c.DisplayName,
                c.Bio,
                c.User.AvatarUrl,
                c.IsVerified,
                c.VerificationStatus,
                c.FollowerCount
            ))
            .ToListAsync(ct);

        return Ok(creators);
    }

    /// <summary>
    /// Discover podcasts with optional category, language, and pagination
    /// </summary>
    [HttpGet("podcasts")]
    public async Task<IActionResult> GetPodcasts(
        [FromQuery] string? language = null,
        [FromQuery] int limit = 20,
        [FromQuery] int offset = 0,
        CancellationToken ct = default)
    {
        var q = _db.Podcasts
            .Include(p => p.Creator)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(language))
        {
            q = q.Where(p => p.Language == language);
        }

        var podcasts = await q
            .OrderByDescending(p => p.SubscriberCount)
            .Skip(offset)
            .Take(limit)
            .Select(p => new PodcastDto(
                p.Id,
                p.Title,
                p.Slug,
                p.Description,
                p.CoverImageUrl,
                p.Language,
                p.WebsiteUrl,
                p.AuthorName ?? p.Creator.DisplayName,
                p.Category,
                p.SubCategory,
                p.IsExplicit,
                p.CreatorId,
                p.Creator.DisplayName,
                p.SubscriberCount,
                p.TotalEpisodes,
                p.CreatedAtUtc,
                p.CoverMediaId
            ))
            .ToListAsync(ct);

        return Ok(podcasts);
    }

    /// <summary>
    /// Discover books with optional language and pagination
    /// </summary>
    [HttpGet("books")]
    public async Task<IActionResult> GetBooks(
        [FromQuery] string? language = null,
        [FromQuery] int limit = 20,
        [FromQuery] int offset = 0,
        CancellationToken ct = default)
    {
        var q = _db.Books
            .Where(b => b.Visibility == Visibility.Public)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(language))
        {
            q = q.Where(b => b.Language == language);
        }

        var books = await q
            .OrderByDescending(b => b.ReadCount)
            .Skip(offset)
            .Take(limit)
            .Select(b => new BookDto(
                b.Id,
                b.Title,
                b.Slug,
                b.Description,
                b.AuthorNames,
                b.Publisher,
                b.CoverImageUrl,
                b.Language,
                b.PublicationDate,
                b.Isbn,
                b.Genre,
                b.Format,
                b.FileUrl,
                b.TotalChapters,
                b.EstimatedReadingTimeMinutes,
                b.ReadCount,
                b.LikeCount,
                b.CreatedAtUtc,
                null,
                null,
                b.Visibility,
                b.CreatorId
            ))
            .ToListAsync(ct);

        return Ok(books);
    }

    /// <summary>
    /// Discover radio stations with optional genre, country, and pagination
    /// </summary>
    [HttpGet("radio")]
    public async Task<IActionResult> GetRadio(
        [FromQuery] string? genre = null,
        [FromQuery] string? country = null,
        [FromQuery] int limit = 20,
        [FromQuery] int offset = 0,
        CancellationToken ct = default)
    {
        var q = _db.RadioStations
            .Where(r => r.IsActive)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(genre))
        {
            var g = genre.Trim().ToLower();
            q = q.Where(r => r.Genre != null && r.Genre.ToLower() == g);
        }

        if (!string.IsNullOrWhiteSpace(country))
        {
            var c = country.Trim().ToUpper();
            q = q.Where(r => r.Country != null && r.Country.ToUpper() == c);
        }

        var stations = await q
            .OrderByDescending(r => r.ListenersCount)
            .Skip(offset)
            .Take(limit)
            .Select(r => new RadioStationDto(
                r.Id,
                r.Name,
                r.Slug,
                r.Description,
                r.ArtworkUrl,
                r.StreamUrl,
                r.WebsiteUrl,
                r.Genre,
                r.Country,
                r.Language,
                r.IsActive,
                r.IsLive,
                r.CurrentProgramTitle,
                r.CurrentProgramDescription,
                r.CurrentTrackTitle,
                r.CurrentArtistName,
                r.ListenersCount,
                r.CreatedAtUtc
            ))
            .ToListAsync(ct);

        return Ok(stations);
    }
}

