using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Services;

public class TrendingService : ITrendingService
{
    private readonly IApplicationDbContext _db;
    private readonly ICacheService _cache;

    public TrendingService(IApplicationDbContext db, ICacheService cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<List<TrendingItemDto>> GetTrendingAsync(
        string? type,
        string? window = "week",
        int limit = 20,
        CancellationToken ct = default)
    {
        var cacheKey = $"trending:{type ?? "all"}:{window ?? "week"}:{limit}";
        var cached = await _cache.GetAsync<List<TrendingItemDto>>(cacheKey, ct);
        if (cached != null)
        {
            return cached;
        }

        var cutoffUtc = (window?.ToLowerInvariant()) switch
        {
            "day" => DateTime.UtcNow.AddDays(-1),
            "month" => DateTime.UtcNow.AddDays(-30),
            _ => DateTime.UtcNow.AddDays(-7) // default "week"
        };

        var items = new List<TrendingItemDto>();
        bool includeAll = string.IsNullOrWhiteSpace(type) || type.Equals("all", StringComparison.OrdinalIgnoreCase);

        // 1. Articles
        if (includeAll || type.Equals("news", StringComparison.OrdinalIgnoreCase) || type.Equals("articles", StringComparison.OrdinalIgnoreCase))
        {
            var articles = await _db.Articles
                .Include(a => a.Author)
                .Where(a => a.Status == ContentPublishStatus.Published && a.PublishedAtUtc >= cutoffUtc)
                .AsNoTracking()
                .ToListAsync(ct);

            foreach (var a in articles)
            {
                var saves = await _db.SavedItems.CountAsync(s => s.ContentType == ContentType.NewsArticle && s.ContentId == a.Id, ct);
                var hoursOld = Math.Max(1.0, (DateTime.UtcNow - (a.PublishedAtUtc ?? DateTime.UtcNow)).TotalHours);
                var rawScore = (a.ViewCount * 1.0) + (a.LikeCount * 3.0) + (saves * 2.0) + (a.CommentCount * 2.0);
                var decayedScore = rawScore / Math.Pow((hoursOld / 24.0) + 1.0, 1.2);

                items.Add(new TrendingItemDto(
                    "Article",
                    a.Id,
                    a.Title,
                    a.Summary,
                    a.CoverImageUrl,
                    new UnifiedCreatorSummaryDto(
                        a.AuthorUserId,
                        a.Author?.Handle,
                        a.Author?.DisplayName ?? a.Publisher,
                        null
                    ),
                    Math.Round(decayedScore, 2),
                    a.ViewCount,
                    a.LikeCount,
                    saves,
                    a.PublishedAtUtc
                ));
            }
        }

        // 2. Podcast Episodes
        if (includeAll || type.Equals("podcasts", StringComparison.OrdinalIgnoreCase) || type.Equals("episodes", StringComparison.OrdinalIgnoreCase))
        {
            var episodes = await _db.PodcastEpisodes
                .Include(e => e.Podcast).ThenInclude(p => p.Creator)
                .Where(e => e.Status == ContentPublishStatus.Published && e.PublishedAtUtc >= cutoffUtc)
                .AsNoTracking()
                .ToListAsync(ct);

            foreach (var e in episodes)
            {
                var saves = await _db.SavedItems.CountAsync(s => s.ContentType == ContentType.PodcastEpisode && s.ContentId == e.Id, ct);
                var hoursOld = Math.Max(1.0, (DateTime.UtcNow - (e.PublishedAtUtc ?? DateTime.UtcNow)).TotalHours);
                var rawScore = (e.PlayCount * 1.0) + (e.LikeCount * 3.0) + (saves * 2.0) + (e.CommentCount * 2.0);
                var decayedScore = rawScore / Math.Pow((hoursOld / 24.0) + 1.0, 1.2);

                items.Add(new TrendingItemDto(
                    "PodcastEpisode",
                    e.Id,
                    e.Title,
                    e.Description,
                    e.Podcast?.CoverImageUrl,
                    new UnifiedCreatorSummaryDto(
                        e.Podcast?.CreatorUserId,
                        e.Podcast?.Creator?.Handle,
                        e.Podcast?.Creator?.DisplayName ?? e.Podcast?.AuthorName,
                        null
                    ),
                    Math.Round(decayedScore, 2),
                    e.PlayCount,
                    e.LikeCount,
                    saves,
                    e.PublishedAtUtc
                ));
            }
        }

        // 3. Audio Tracks
        if (includeAll || type.Equals("audio", StringComparison.OrdinalIgnoreCase) || type.Equals("music", StringComparison.OrdinalIgnoreCase))
        {
            var tracks = await _db.AudioTracks
                .Include(t => t.Creator)
                .Where(t => t.Visibility == Visibility.Public && t.Status == ContentPublishStatus.Published && t.CreatedAtUtc >= cutoffUtc)
                .AsNoTracking()
                .ToListAsync(ct);

            foreach (var t in tracks)
            {
                var saves = await _db.SavedItems.CountAsync(s => s.ContentType == ContentType.AudioTrack && s.ContentId == t.Id, ct);
                var hoursOld = Math.Max(1.0, (DateTime.UtcNow - t.CreatedAtUtc).TotalHours);
                var rawScore = (t.PlayCount * 1.0) + (t.LikeCount * 3.0) + (saves * 2.0) + (t.CommentCount * 2.0);
                var decayedScore = rawScore / Math.Pow((hoursOld / 24.0) + 1.0, 1.2);

                items.Add(new TrendingItemDto(
                    "AudioTrack",
                    t.Id,
                    t.Title,
                    t.Description,
                    t.ArtworkUrl,
                    new UnifiedCreatorSummaryDto(
                        t.CreatorUserId,
                        t.Creator?.Handle,
                        t.Creator?.DisplayName ?? "Creator",
                        null
                    ),
                    Math.Round(decayedScore, 2),
                    t.PlayCount,
                    t.LikeCount,
                    saves,
                    t.CreatedAtUtc
                ));
            }
        }

        // 4. Books
        if (includeAll || type.Equals("books", StringComparison.OrdinalIgnoreCase))
        {
            var books = await _db.Books
                .Where(b => b.CreatedAtUtc >= cutoffUtc)
                .AsNoTracking()
                .ToListAsync(ct);

            foreach (var b in books)
            {
                var saves = await _db.SavedItems.CountAsync(s => s.ContentType == ContentType.Book && s.ContentId == b.Id, ct);
                var hoursOld = Math.Max(1.0, (DateTime.UtcNow - b.CreatedAtUtc).TotalHours);
                var rawScore = (b.ReadCount * 1.0) + (b.LikeCount * 3.0) + (saves * 2.0);
                var decayedScore = rawScore / Math.Pow((hoursOld / 24.0) + 1.0, 1.2);

                items.Add(new TrendingItemDto(
                    "Book",
                    b.Id,
                    b.Title,
                    b.Description,
                    b.CoverImageUrl,
                    new UnifiedCreatorSummaryDto(
                        null,
                        null,
                        b.AuthorNames,
                        null
                    ),
                    Math.Round(decayedScore, 2),
                    b.ReadCount,
                    b.LikeCount,
                    saves,
                    b.PublicationDate
                ));
            }
        }

        var result = items
            .OrderByDescending(i => i.Score)
            .Take(limit)
            .ToList();

        // Cache for 5 minutes
        await _cache.SetAsync(cacheKey, result, TimeSpan.FromMinutes(5), ct);

        return result;
    }
}
