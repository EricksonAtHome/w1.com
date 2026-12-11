using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Services;

public class SearchService : ISearchService
{
    private readonly IApplicationDbContext _db;

    public SearchService(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<PagedList<SearchResultItemDto>> SearchAsync(string query, string? typeFilter, int page, int pageSize, CancellationToken ct = default)
    {
        return await SearchAdvancedAsync(query, typeFilter, null, null, null, null, null, page, pageSize, ct);
    }

    public async Task<PagedList<SearchResultItemDto>> SearchAdvancedAsync(
        string query,
        string? typeFilter = null,
        string? category = null,
        string? tag = null,
        string? creator = null,
        string? dateRange = null,
        string? sort = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var q = query?.Trim().ToLowerInvariant() ?? string.Empty;
        var results = new List<SearchResultItemDto>();

        bool searchAll = string.IsNullOrWhiteSpace(typeFilter) || typeFilter.Equals("all", StringComparison.OrdinalIgnoreCase);

        DateTime? cutoffUtc = dateRange?.ToLowerInvariant() switch
        {
            "today" or "day" => DateTime.UtcNow.AddDays(-1),
            "week" => DateTime.UtcNow.AddDays(-7),
            "month" => DateTime.UtcNow.AddDays(-30),
            "year" => DateTime.UtcNow.AddDays(-365),
            _ => null
        };

        // 1. News Articles
        if (searchAll || typeFilter.Equals("news", StringComparison.OrdinalIgnoreCase) || typeFilter.Equals("articles", StringComparison.OrdinalIgnoreCase))
        {
            var articleQuery = _db.Articles
                .Include(a => a.Author)
                .Include(a => a.ArticleCategories).ThenInclude(ac => ac.Category)
                .Include(a => a.ArticleTags).ThenInclude(at => at.Tag)
                .Where(a => a.Status == ContentPublishStatus.Published);

            if (!string.IsNullOrEmpty(q))
                articleQuery = articleQuery.Where(a => a.Title.ToLower().Contains(q) || a.Summary.ToLower().Contains(q) || a.Content.ToLower().Contains(q));

            if (!string.IsNullOrEmpty(category))
                articleQuery = articleQuery.Where(a => a.ArticleCategories.Any(ac => ac.Category.Name.ToLower() == category.ToLower() || ac.Category.Slug.ToLower() == category.ToLower()));

            if (!string.IsNullOrEmpty(tag))
                articleQuery = articleQuery.Where(a => a.ArticleTags.Any(at => at.Tag.Name.ToLower() == tag.ToLower() || at.Tag.Slug.ToLower() == tag.ToLower()));

            if (!string.IsNullOrEmpty(creator))
                articleQuery = articleQuery.Where(a => (a.Author != null && (a.Author.Username.ToLower().Contains(creator.ToLower()) || a.Author.DisplayName.ToLower().Contains(creator.ToLower()))) || a.Publisher.ToLower().Contains(creator.ToLower()));

            if (cutoffUtc.HasValue)
                articleQuery = articleQuery.Where(a => a.PublishedAtUtc >= cutoffUtc.Value);

            var articles = await articleQuery
                .Take(50)
                .Select(a => new SearchResultItemDto(
                    "Article",
                    a.Id,
                    a.Title,
                    a.Summary,
                    a.CoverImageUrl,
                    a.Author != null ? a.Author.DisplayName : a.Publisher,
                    a.PublishedAtUtc,
                    string.IsNullOrEmpty(q) || a.Title.ToLower().Contains(q) ? 1.0 : 0.6
                ))
                .ToListAsync(ct);

            results.AddRange(articles);
        }

        // 2. Podcasts
        if (searchAll || typeFilter.Equals("podcasts", StringComparison.OrdinalIgnoreCase))
        {
            var podcastQuery = _db.Podcasts
                .Include(p => p.Creator)
                .AsQueryable();

            if (!string.IsNullOrEmpty(q))
                podcastQuery = podcastQuery.Where(p => p.Title.ToLower().Contains(q) || p.Description.ToLower().Contains(q));

            if (!string.IsNullOrEmpty(category))
                podcastQuery = podcastQuery.Where(p => p.Category != null && p.Category.ToLower() == category.ToLower());

            if (!string.IsNullOrEmpty(creator))
                podcastQuery = podcastQuery.Where(p => (p.Creator != null && (p.Creator.Username.ToLower().Contains(creator.ToLower()) || p.Creator.DisplayName.ToLower().Contains(creator.ToLower()))) || p.AuthorName.ToLower().Contains(creator.ToLower()));

            if (cutoffUtc.HasValue)
                podcastQuery = podcastQuery.Where(p => p.CreatedAtUtc >= cutoffUtc.Value);

            var podcasts = await podcastQuery
                .Take(50)
                .Select(p => new SearchResultItemDto(
                    "Podcast",
                    p.Id,
                    p.Title,
                    p.Description,
                    p.CoverImageUrl,
                    p.Creator != null ? p.Creator.DisplayName : p.AuthorName,
                    p.CreatedAtUtc,
                    string.IsNullOrEmpty(q) || p.Title.ToLower().Contains(q) ? 1.0 : 0.5
                ))
                .ToListAsync(ct);

            results.AddRange(podcasts);
        }

        // 3. Audio Tracks
        if (searchAll || typeFilter.Equals("audio", StringComparison.OrdinalIgnoreCase) || typeFilter.Equals("music", StringComparison.OrdinalIgnoreCase))
        {
            var audioQuery = _db.AudioTracks
                .Include(t => t.Creator)
                .Where(t => t.Visibility == Visibility.Public && t.Status == ContentPublishStatus.Published);

            if (!string.IsNullOrEmpty(q))
                audioQuery = audioQuery.Where(t => t.Title.ToLower().Contains(q) || (t.Description != null && t.Description.ToLower().Contains(q)));

            if (!string.IsNullOrEmpty(category))
                audioQuery = audioQuery.Where(t => t.Genre != null && t.Genre.ToLower() == category.ToLower());

            if (!string.IsNullOrEmpty(creator))
                audioQuery = audioQuery.Where(t => t.Creator != null && (t.Creator.Username.ToLower().Contains(creator.ToLower()) || t.Creator.DisplayName.ToLower().Contains(creator.ToLower())));

            if (cutoffUtc.HasValue)
                audioQuery = audioQuery.Where(t => t.CreatedAtUtc >= cutoffUtc.Value);

            var tracks = await audioQuery
                .Take(50)
                .Select(t => new SearchResultItemDto(
                    "AudioTrack",
                    t.Id,
                    t.Title,
                    t.Description,
                    t.ArtworkUrl,
                    t.Creator != null ? t.Creator.DisplayName : "Creator",
                    t.CreatedAtUtc,
                    string.IsNullOrEmpty(q) || t.Title.ToLower().Contains(q) ? 1.0 : 0.5
                ))
                .ToListAsync(ct);

            results.AddRange(tracks);
        }

        // 4. Books
        if (searchAll || typeFilter.Equals("books", StringComparison.OrdinalIgnoreCase))
        {
            var bookQuery = _db.Books.AsQueryable();

            if (!string.IsNullOrEmpty(q))
                bookQuery = bookQuery.Where(b => b.Title.ToLower().Contains(q) || b.AuthorNames.ToLower().Contains(q) || b.Description.ToLower().Contains(q));

            if (!string.IsNullOrEmpty(creator))
                bookQuery = bookQuery.Where(b => b.AuthorNames.ToLower().Contains(creator.ToLower()));

            if (cutoffUtc.HasValue)
                bookQuery = bookQuery.Where(b => b.CreatedAtUtc >= cutoffUtc.Value);

            var books = await bookQuery
                .Take(50)
                .Select(b => new SearchResultItemDto(
                    "Book",
                    b.Id,
                    b.Title,
                    b.Description,
                    b.CoverImageUrl,
                    b.AuthorNames,
                    b.PublicationDate,
                    string.IsNullOrEmpty(q) || b.Title.ToLower().Contains(q) ? 1.0 : 0.5
                ))
                .ToListAsync(ct);

            results.AddRange(books);
        }

        // 5. Radio Stations
        if (searchAll || typeFilter.Equals("radio", StringComparison.OrdinalIgnoreCase))
        {
            var stationQuery = _db.RadioStations.Where(s => s.IsActive);

            if (!string.IsNullOrEmpty(q))
                stationQuery = stationQuery.Where(s => s.Name.ToLower().Contains(q) || (s.Description != null && s.Description.ToLower().Contains(q)));

            if (!string.IsNullOrEmpty(category))
                stationQuery = stationQuery.Where(s => s.Genre.ToLower() == category.ToLower());

            var stations = await stationQuery
                .Take(50)
                .Select(s => new SearchResultItemDto(
                    "RadioStation",
                    s.Id,
                    s.Name,
                    s.Description,
                    s.ArtworkUrl,
                    s.Genre,
                    s.CreatedAtUtc,
                    1.0
                ))
                .ToListAsync(ct);

            results.AddRange(stations);
        }

        // 6. Creators
        if (searchAll || typeFilter.Equals("creators", StringComparison.OrdinalIgnoreCase))
        {
            var creatorQuery = _db.CreatorProfiles
                .Include(cp => cp.User)
                .AsQueryable();

            if (!string.IsNullOrEmpty(q))
                creatorQuery = creatorQuery.Where(cp => cp.Handle.ToLower().Contains(q) || cp.User.DisplayName.ToLower().Contains(q) || cp.Bio.ToLower().Contains(q));

            var creators = await creatorQuery
                .Take(50)
                .Select(cp => new SearchResultItemDto(
                    "Creator",
                    cp.UserId,
                    cp.User.DisplayName,
                    cp.Bio,
                    cp.User.AvatarUrl,
                    cp.Handle,
                    cp.CreatedAtUtc,
                    0.9
                ))
                .ToListAsync(ct);

            results.AddRange(creators);
        }

        // Apply sorting
        IEnumerable<SearchResultItemDto> sorted = sort?.ToLowerInvariant() switch
        {
            "latest" or "recent" => results.OrderByDescending(r => r.PublishedAtUtc),
            "oldest" => results.OrderBy(r => r.PublishedAtUtc),
            _ => results.OrderByDescending(r => r.RelevanceScore).ThenByDescending(r => r.PublishedAtUtc)
        };

        var total = results.Count;
        var pagedItems = sorted
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new PagedList<SearchResultItemDto>(pagedItems, total, page, pageSize);
    }
}

public class RecommendationService : IRecommendationService
{
    private readonly IApplicationDbContext _db;
    private readonly ITrendingService _trendingService;
    private readonly ICacheService _cache;

    public RecommendationService(
        IApplicationDbContext db,
        ITrendingService trendingService,
        ICacheService cache)
    {
        _db = db;
        _trendingService = trendingService;
        _cache = cache;
    }

    public async Task<DiscoveryFeedDto> GetDiscoveryFeedAsync(Guid? userId, int limit = 20, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        // 1. Featured content
        var featuredEntities = await _db.FeaturedContents
            .Where(f => (f.StartAtUtc == null || f.StartAtUtc <= now) && (f.EndAtUtc == null || f.EndAtUtc >= now))
            .OrderBy(f => f.Position)
            .Take(10)
            .ToListAsync(ct);

        var featuredDtos = new List<FeaturedContentDto>();
        foreach (var f in featuredEntities)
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

            featuredDtos.Add(new FeaturedContentDto(
                f.Id, f.ContentType, f.ContentId, f.Position, title, description, imageUrl, f.StartAtUtc, f.EndAtUtc, f.CreatedById, f.CreatedAtUtc
            ));
        }

        // 2. Trending
        var trending = await _trendingService.GetTrendingAsync(null, "week", 10, ct);

        // 3. For You / Recommended (Anonymous vs Authenticated)
        var recommendations = await GetRecommendationsAsync(userId, limit, ct);
        var forYou = recommendations.Select(r => r.Content).ToList();

        // 4. Recent
        var recentArticles = await _db.Articles
            .Include(a => a.Author)
            .Where(a => a.Status == ContentPublishStatus.Published)
            .OrderByDescending(a => a.PublishedAtUtc)
            .Take(5)
            .Select(a => new UnifiedContentItemDto(
                "Article",
                a.Id,
                a.Title,
                a.Summary,
                a.CoverImageUrl,
                new UnifiedCreatorSummaryDto(a.AuthorUserId, a.Author != null ? a.Author.Handle : null, a.Author != null ? a.Author.DisplayName : a.Publisher, null),
                a.PublishedAtUtc,
                null,
                "Recently Published"
            ))
            .ToListAsync(ct);

        var recentAudio = await _db.AudioTracks
            .Include(t => t.Creator)
            .Where(t => t.Visibility == Visibility.Public && t.Status == ContentPublishStatus.Published)
            .OrderByDescending(t => t.CreatedAtUtc)
            .Take(5)
            .Select(t => new UnifiedContentItemDto(
                "AudioTrack",
                t.Id,
                t.Title,
                t.Description,
                t.ArtworkUrl,
                new UnifiedCreatorSummaryDto(t.CreatorUserId, t.Creator != null ? t.Creator.Handle : null, t.Creator != null ? t.Creator.DisplayName : "Creator", null),
                t.CreatedAtUtc,
                null,
                "Recently Uploaded"
            ))
            .ToListAsync(ct);

        var recent = recentArticles.Concat(recentAudio)
            .OrderByDescending(x => x.PublishedAtUtc)
            .Take(10)
            .ToList();

        return new DiscoveryFeedDto(featuredDtos, trending, forYou, recent);
    }

    public async Task<List<RecommendationItemDto>> GetRecommendationsAsync(Guid? userId, int limit = 20, CancellationToken ct = default)
    {
        var cacheKey = $"rec_{userId?.ToString() ?? "anon"}_{limit}";
        var cached = await _cache.GetAsync<List<RecommendationItemDto>>(cacheKey, ct);
        if (cached != null && cached.Count > 0)
            return cached;

        var items = new List<RecommendationItemDto>();

        // Dismissed IDs filter
        var dismissedIds = new HashSet<Guid>();
        if (userId.HasValue)
        {
            dismissedIds = (await _db.RecommendationEvents
                .Where(r => r.UserId == userId.Value && r.EventType == RecommendationEventType.Dismissed)
                .Select(r => r.ContentId)
                .ToListAsync(ct)).ToHashSet();
        }

        // Signals for authenticated users
        var followedCreatorIds = new HashSet<Guid>();
        var userInterestCategories = new Dictionary<Guid, double>();

        if (userId.HasValue)
        {
            followedCreatorIds = (await _db.Follows
                .Where(f => f.FollowerId == userId.Value && f.TargetType == FollowTargetType.Creator)
                .Select(f => f.FolloweeId)
                .ToListAsync(ct)).ToHashSet();

            var interests = await _db.UserInterests
                .Where(ui => ui.UserId == userId.Value)
                .ToListAsync(ct);

            foreach (var interest in interests)
            {
                userInterestCategories[interest.CategoryId] = interest.Weight;
            }
        }

        // 1. Followed Creators Signal
        if (followedCreatorIds.Count > 0)
        {
            var creatorArticles = await _db.Articles
                .Include(a => a.Author)
                .Where(a => followedCreatorIds.Contains(a.AuthorId) && a.Status == ContentPublishStatus.Published)
                .Where(a => !dismissedIds.Contains(a.Id))
                .OrderByDescending(a => a.PublishedAtUtc)
                .Take(5)
                .ToListAsync(ct);

            foreach (var a in creatorArticles)
            {
                var reason = $"Because you follow {a.Author?.DisplayName ?? "this creator"}";
                items.Add(new RecommendationItemDto(
                    new UnifiedContentItemDto(
                        "Article", a.Id, a.Title, a.Summary, a.CoverImageUrl,
                        new UnifiedCreatorSummaryDto(a.AuthorUserId, a.Author?.Handle, a.Author?.DisplayName ?? a.Publisher, null),
                        a.PublishedAtUtc, 0.95, reason
                    ),
                    reason,
                    0.95
                ));
            }

            var creatorAudio = await _db.AudioTracks
                .Include(t => t.Creator)
                .Where(t => followedCreatorIds.Contains(t.CreatorId) && t.Visibility == Visibility.Public && t.Status == ContentPublishStatus.Published)
                .Where(t => !dismissedIds.Contains(t.Id))
                .OrderByDescending(t => t.CreatedAtUtc)
                .Take(5)
                .ToListAsync(ct);

            foreach (var t in creatorAudio)
            {
                var reason = $"Because you follow {t.Creator?.DisplayName ?? "this creator"}";
                items.Add(new RecommendationItemDto(
                    new UnifiedContentItemDto(
                        "AudioTrack", t.Id, t.Title, t.Description, t.ArtworkUrl,
                        new UnifiedCreatorSummaryDto(t.CreatorUserId, t.Creator?.Handle, t.Creator?.DisplayName ?? "Creator", null),
                        t.CreatedAtUtc, 0.92, reason
                    ),
                    reason,
                    0.92
                ));
            }
        }

        // 2. User Interests Signal
        if (userInterestCategories.Count > 0 && items.Count < limit)
        {
            var interestCategoryIds = userInterestCategories.Keys.ToList();
            var interestArticles = await _db.Articles
                .Include(a => a.Author)
                .Include(a => a.ArticleCategories).ThenInclude(ac => ac.Category)
                .Where(a => a.Status == ContentPublishStatus.Published && a.ArticleCategories.Any(ac => interestCategoryIds.Contains(ac.CategoryId)))
                .Where(a => !dismissedIds.Contains(a.Id))
                .OrderByDescending(a => a.PublishedAtUtc)
                .Take(limit - items.Count)
                .ToListAsync(ct);

            foreach (var a in interestArticles)
            {
                if (items.Any(i => i.Content.Id == a.Id)) continue;
                var matchedCategory = a.ArticleCategories.FirstOrDefault(ac => interestCategoryIds.Contains(ac.CategoryId))?.Category?.Name ?? "your interests";
                var reason = $"Based on your interest in {matchedCategory}";

                items.Add(new RecommendationItemDto(
                    new UnifiedContentItemDto(
                        "Article", a.Id, a.Title, a.Summary, a.CoverImageUrl,
                        new UnifiedCreatorSummaryDto(a.AuthorUserId, a.Author?.Handle, a.Author?.DisplayName ?? a.Publisher, null),
                        a.PublishedAtUtc, 0.88, reason
                    ),
                    reason,
                    0.88
                ));
            }
        }

        // 3. Fallback: Popular Podcasts, Audio, Articles (Never claim personalization if not personalized)
        if (items.Count < limit)
        {
            var popularPodcasts = await _db.Podcasts
                .Include(p => p.Creator)
                .Where(p => !dismissedIds.Contains(p.Id))
                .OrderByDescending(p => p.SubscriberCount)
                .Take(limit - items.Count)
                .ToListAsync(ct);

            foreach (var p in popularPodcasts)
            {
                if (items.Any(i => i.Content.Id == p.Id)) continue;
                var reason = p.Category != null ? $"Popular in {p.Category}" : "Popular on Arabic Diraco";
                items.Add(new RecommendationItemDto(
                    new UnifiedContentItemDto(
                        "Podcast", p.Id, p.Title, p.Description, p.CoverImageUrl,
                        new UnifiedCreatorSummaryDto(p.CreatorUserId, p.Creator?.Handle, p.Creator?.DisplayName ?? p.AuthorName ?? "Creator", null),
                        p.CreatedAtUtc, 0.80, reason
                    ),
                    reason,
                    0.80
                ));
            }
        }

        if (items.Count < limit)
        {
            var popularAudio = await _db.AudioTracks
                .Include(t => t.Creator)
                .Where(t => t.Visibility == Visibility.Public && t.Status == ContentPublishStatus.Published)
                .Where(t => !dismissedIds.Contains(t.Id))
                .OrderByDescending(t => t.PlayCount + t.LikeCount * 3)
                .Take(limit - items.Count)
                .ToListAsync(ct);

            foreach (var t in popularAudio)
            {
                if (items.Any(i => i.Content.Id == t.Id)) continue;
                var reason = !string.IsNullOrEmpty(t.Genre) ? $"Popular in {t.Genre}" : "Popular in Audio";
                items.Add(new RecommendationItemDto(
                    new UnifiedContentItemDto(
                        "AudioTrack", t.Id, t.Title, t.Description, t.ArtworkUrl,
                        new UnifiedCreatorSummaryDto(t.CreatorUserId, t.Creator?.Handle, t.Creator?.DisplayName ?? "Creator", null),
                        t.CreatedAtUtc, 0.78, reason
                    ),
                    reason,
                    0.78
                ));
            }
        }

        var result = items.Take(limit).ToList();
        await _cache.SetAsync(cacheKey, result, TimeSpan.FromMinutes(5), ct);
        return result;
    }

    public async Task<HomeFeedDto> GetHomeFeedAsync(Guid? userId, CancellationToken ct = default)
    {
        var cacheKey = $"home_feed_{userId?.ToString() ?? "anon"}";
        var cached = await _cache.GetAsync<HomeFeedDto>(cacheKey, ct);
        if (cached != null)
            return cached;

        var sections = new List<HomeFeedSectionDto>();

        // 1. Breaking News
        var breakingNews = await _db.Articles
            .Include(a => a.Author)
            .Where(a => a.Status == ContentPublishStatus.Published && a.IsBreakingNews)
            .OrderByDescending(a => a.PublishedAtUtc)
            .Take(5)
            .Select(a => new UnifiedContentItemDto(
                "Article", a.Id, a.Title, a.Summary, a.CoverImageUrl,
                new UnifiedCreatorSummaryDto(a.AuthorUserId, a.Author != null ? a.Author.Handle : null, a.Author != null ? a.Author.DisplayName : a.Publisher, null),
                a.PublishedAtUtc, 1.0, "Breaking News"
            ))
            .ToListAsync(ct);

        if (breakingNews.Count > 0)
        {
            sections.Add(new HomeFeedSectionDto("Breaking News", "Article", breakingNews, breakingNews.Count));
        }

        // 2. Recommended News
        var recNews = await _db.Articles
            .Include(a => a.Author)
            .Where(a => a.Status == ContentPublishStatus.Published)
            .OrderByDescending(a => a.ViewCount + a.LikeCount * 5)
            .Take(6)
            .Select(a => new UnifiedContentItemDto(
                "Article", a.Id, a.Title, a.Summary, a.CoverImageUrl,
                new UnifiedCreatorSummaryDto(a.AuthorUserId, a.Author != null ? a.Author.Handle : null, a.Author != null ? a.Author.DisplayName : a.Publisher, null),
                a.PublishedAtUtc, 0.85, "Recommended News"
            ))
            .ToListAsync(ct);
        sections.Add(new HomeFeedSectionDto("Recommended News", "Article", recNews, recNews.Count));

        // 3. Recommended Podcasts
        var recPodcasts = await _db.Podcasts
            .Include(p => p.Creator)
            .OrderByDescending(p => p.SubscriberCount)
            .Take(6)
            .Select(p => new UnifiedContentItemDto(
                "Podcast", p.Id, p.Title, p.Description, p.CoverImageUrl,
                new UnifiedCreatorSummaryDto(p.CreatorUserId, p.Creator != null ? p.Creator.Handle : null, p.Creator != null ? p.Creator.DisplayName : p.AuthorName ?? "Host", null),
                p.CreatedAtUtc, 0.82, "Recommended Podcasts"
            ))
            .ToListAsync(ct);
        sections.Add(new HomeFeedSectionDto("Recommended Podcasts", "Podcast", recPodcasts, recPodcasts.Count));

        // 4. Continue Listening (if user authenticated)
        if (userId.HasValue)
        {
            var continueListening = await _db.ListeningHistories
                .Where(h => h.UserId == userId.Value && !h.IsCompleted && h.ProgressSeconds > 0)
                .OrderByDescending(h => h.PlayedAtUtc)
                .Take(5)
                .ToListAsync(ct);

            var continueItems = new List<UnifiedContentItemDto>();
            foreach (var h in continueListening)
            {
                if (h.ContentType == ContentType.PodcastEpisode)
                {
                    var ep = await _db.PodcastEpisodes.Include(e => e.Podcast).FirstOrDefaultAsync(e => e.Id == h.ContentId, ct);
                    if (ep != null)
                    {
                        continueItems.Add(new UnifiedContentItemDto(
                            "PodcastEpisode", ep.Id, ep.Title, ep.Description, ep.Podcast?.CoverImageUrl,
                            new UnifiedCreatorSummaryDto(ep.Podcast?.CreatorId, null, ep.Podcast?.AuthorName ?? "Host", null),
                            ep.PublishedAtUtc, 0.99, $"Resume at {h.ProgressSeconds}s"
                        ));
                    }
                }
                else if (h.ContentType == ContentType.AudioTrack)
                {
                    var track = await _db.AudioTracks.Include(t => t.Creator).FirstOrDefaultAsync(t => t.Id == h.ContentId, ct);
                    if (track != null)
                    {
                        continueItems.Add(new UnifiedContentItemDto(
                            "AudioTrack", track.Id, track.Title, track.Description, track.ArtworkUrl,
                            new UnifiedCreatorSummaryDto(track.CreatorUserId, track.Creator?.Handle, track.Creator?.DisplayName ?? "Creator", null),
                            track.CreatedAtUtc, 0.99, $"Resume at {h.ProgressSeconds}s"
                        ));
                    }
                }
            }

            if (continueItems.Count > 0)
            {
                sections.Add(new HomeFeedSectionDto("Continue Listening", "Audio", continueItems, continueItems.Count));
            }

            // 5. Continue Reading
            var continueReading = await _db.ReadingProgresses
                .Where(rp => rp.UserId == userId.Value && rp.FinishedAtUtc == null && rp.Percentage > 0)
                .Include(rp => rp.Book)
                .OrderByDescending(rp => rp.LastReadAtUtc)
                .Take(5)
                .ToListAsync(ct);

            if (continueReading.Count > 0)
            {
                var bookItems = continueReading.Select(rp => new UnifiedContentItemDto(
                    "Book", rp.BookId, rp.Book != null ? rp.Book.Title : "Book", rp.Book?.Description, rp.Book?.CoverImageUrl,
                    new UnifiedCreatorSummaryDto(rp.Book?.CreatorId, null, rp.Book != null ? rp.Book.AuthorNames : "Author", null),
                    rp.LastReadAtUtc, 0.98, $"{Math.Round(rp.Percentage)}% Read"
                )).ToList();

                sections.Add(new HomeFeedSectionDto("Continue Reading", "Book", bookItems, bookItems.Count));
            }
        }

        // 6. Trending
        var trending = await _trendingService.GetTrendingAsync(null, "week", 6, ct);
        var trendingItems = trending.Select(t => new UnifiedContentItemDto(
            t.Type, t.Id, t.Title, t.Description, t.ImageUrl,
            t.Creator,
            t.PublishedAtUtc, t.Score, "Trending Now"
        )).ToList();
        sections.Add(new HomeFeedSectionDto("Trending", "Mixed", trendingItems, trendingItems.Count));


        // 7. Featured
        var featured = await _db.FeaturedContents
            .Where(f => f.StartAtUtc == null || f.StartAtUtc <= DateTime.UtcNow)
            .OrderBy(f => f.Position)
            .Take(5)
            .ToListAsync(ct);

        var featuredItems = new List<UnifiedContentItemDto>();
        foreach (var f in featured)
        {
            if (f.ContentType == ContentType.NewsArticle)
            {
                var a = await _db.Articles.FindAsync([f.ContentId], ct);
                if (a != null)
                {
                    featuredItems.Add(new UnifiedContentItemDto("Article", a.Id, a.Title, a.Summary, a.CoverImageUrl, null, a.PublishedAtUtc, 1.0, "Editor's Choice"));
                }
            }
            else if (f.ContentType == ContentType.AudioTrack)
            {
                var t = await _db.AudioTracks.FindAsync([f.ContentId], ct);
                if (t != null)
                {
                    featuredItems.Add(new UnifiedContentItemDto("AudioTrack", t.Id, t.Title, t.Description, t.ArtworkUrl, null, t.CreatedAtUtc, 1.0, "Featured Track"));
                }
            }
        }
        if (featuredItems.Count > 0)
        {
            sections.Add(new HomeFeedSectionDto("Featured", "Mixed", featuredItems, featuredItems.Count));
        }

        // 8. New From Creators (if user follows creators)
        if (userId.HasValue)
        {
            var followedCreatorIds = await _db.Follows
                .Where(f => f.FollowerId == userId.Value && f.TargetType == FollowTargetType.Creator)
                .Select(f => f.FolloweeId)
                .ToListAsync(ct);

            if (followedCreatorIds.Count > 0)
            {
                var creatorTracks = await _db.AudioTracks
                    .Include(t => t.Creator)
                    .Where(t => followedCreatorIds.Contains(t.CreatorId) && t.Visibility == Visibility.Public && t.Status == ContentPublishStatus.Published)
                    .OrderByDescending(t => t.CreatedAtUtc)
                    .Take(5)
                    .Select(t => new UnifiedContentItemDto(
                        "AudioTrack", t.Id, t.Title, t.Description, t.ArtworkUrl,
                        new UnifiedCreatorSummaryDto(t.CreatorUserId, t.Creator != null ? t.Creator.Handle : null, t.Creator != null ? t.Creator.DisplayName : "Creator", null),
                        t.CreatedAtUtc, 0.95, "New from your creators"
                    ))
                    .ToListAsync(ct);

                if (creatorTracks.Count > 0)
                {
                    sections.Add(new HomeFeedSectionDto("New From Creators", "AudioTrack", creatorTracks, creatorTracks.Count));
                }
            }
        }

        // 9. Recommended Audio
        var recAudio = await _db.AudioTracks
            .Include(t => t.Creator)
            .Where(t => t.Visibility == Visibility.Public && t.Status == ContentPublishStatus.Published)
            .OrderByDescending(t => t.PlayCount)
            .Take(6)
            .Select(t => new UnifiedContentItemDto(
                "AudioTrack", t.Id, t.Title, t.Description, t.ArtworkUrl,
                new UnifiedCreatorSummaryDto(t.CreatorUserId, t.Creator != null ? t.Creator.Handle : null, t.Creator != null ? t.Creator.DisplayName : "Creator", null),
                t.CreatedAtUtc, 0.75, "Popular in Audio"
            ))
            .ToListAsync(ct);
        sections.Add(new HomeFeedSectionDto("Recommended Audio", "AudioTrack", recAudio, recAudio.Count));

        // 10. Recommended Books
        var recBooks = await _db.Books
            .OrderByDescending(b => b.ReadCount)
            .Take(6)
            .Select(b => new UnifiedContentItemDto(
                "Book", b.Id, b.Title, b.Description, b.CoverImageUrl,
                new UnifiedCreatorSummaryDto(b.CreatorId, null, b.AuthorNames, null),
                b.CreatedAtUtc, 0.70, "Popular Books"
            ))
            .ToListAsync(ct);
        sections.Add(new HomeFeedSectionDto("Recommended Books", "Book", recBooks, recBooks.Count));

        // 11. Radio
        var radioStations = await _db.RadioStations
            .Where(r => r.IsActive)
            .OrderByDescending(r => r.ListenersCount)
            .Take(6)
            .Select(r => new UnifiedContentItemDto(
                "RadioStation", r.Id, r.Name, r.Description, r.ArtworkUrl,
                new UnifiedCreatorSummaryDto(null, null, r.Genre, null),
                r.CreatedAtUtc, 0.65, r.CurrentProgramTitle ?? "Live Radio"
            ))
            .ToListAsync(ct);
        sections.Add(new HomeFeedSectionDto("Radio", "RadioStation", radioStations, radioStations.Count));

        var homeFeed = new HomeFeedDto(sections, DateTime.UtcNow, userId.HasValue);
        await _cache.SetAsync(cacheKey, homeFeed, TimeSpan.FromMinutes(3), ct);
        return homeFeed;
    }

    public async Task<Result> DismissRecommendationAsync(Guid? userId, ContentType contentType, Guid contentId, string? reason, CancellationToken ct = default)
    {
        var evt = new RecommendationEvent
        {
            UserId = userId,
            ContentType = contentType,
            ContentId = contentId,
            EventType = RecommendationEventType.Dismissed,
            MetadataJson = reason
        };

        _db.RecommendationEvents.Add(evt);
        await _db.SaveChangesAsync(ct);

        // Invalidate cache
        if (userId.HasValue)
        {
            await _cache.RemoveAsync($"rec_{userId.Value}_20", ct);
            await _cache.RemoveAsync($"home_feed_{userId.Value}", ct);
        }

        return Result.Success();
    }

    public async Task<FollowingFeedDto> GetFollowingFeedAsync(Guid userId, int limit = 20, CancellationToken ct = default)
    {
        var followedCreatorIds = await _db.Follows
            .Where(f => f.FollowerId == userId && f.TargetType == FollowTargetType.Creator)
            .Select(f => f.FolloweeId)
            .ToListAsync(ct);

        var subscribedPodcastIds = await _db.Subscriptions
            .Where(s => s.UserId == userId && s.TargetType == ContentType.Podcast)
            .Select(s => s.TargetId)
            .ToListAsync(ct);

        var followedRadioIds = await _db.Follows
            .Where(f => f.FollowerId == userId && f.TargetType == FollowTargetType.RadioStation)
            .Select(f => f.FolloweeId)
            .ToListAsync(ct);

        var items = new List<UnifiedContentItemDto>();

        // New articles from creators
        var articles = await _db.Articles
            .Include(a => a.Author)
            .Where(a => followedCreatorIds.Contains(a.AuthorId) && a.Status == ContentPublishStatus.Published)
            .OrderByDescending(a => a.PublishedAtUtc)
            .Take(limit)
            .Select(a => new UnifiedContentItemDto(
                "Article", a.Id, a.Title, a.Summary, a.CoverImageUrl,
                new UnifiedCreatorSummaryDto(a.AuthorUserId, a.Author != null ? a.Author.Handle : null, a.Author != null ? a.Author.DisplayName : a.Publisher, null),
                a.PublishedAtUtc, 1.0, "New article from " + (a.Author != null ? a.Author.DisplayName : a.Publisher)
            ))
            .ToListAsync(ct);
        items.AddRange(articles);

        // New episodes from podcasts
        var episodes = await _db.PodcastEpisodes
            .Include(e => e.Podcast)
            .Where(e => subscribedPodcastIds.Contains(e.PodcastId) && e.Status == ContentPublishStatus.Published)
            .OrderByDescending(e => e.PublishedAtUtc)
            .Take(limit)
            .Select(e => new UnifiedContentItemDto(
                "PodcastEpisode", e.Id, e.Title, e.Description, e.Podcast != null ? e.Podcast.CoverImageUrl : null,
                new UnifiedCreatorSummaryDto(e.Podcast != null ? e.Podcast.CreatorId : null, null, e.Podcast != null ? e.Podcast.AuthorName : "Host", null),
                e.PublishedAtUtc, 1.0, "New episode from " + (e.Podcast != null ? e.Podcast.Title : "Podcast")
            ))
            .ToListAsync(ct);
        items.AddRange(episodes);

        // New tracks from creators
        var tracks = await _db.AudioTracks
            .Include(t => t.Creator)
            .Where(t => followedCreatorIds.Contains(t.CreatorId) && t.Visibility == Visibility.Public && t.Status == ContentPublishStatus.Published)
            .OrderByDescending(t => t.CreatedAtUtc)
            .Take(limit)
            .Select(t => new UnifiedContentItemDto(
                "AudioTrack", t.Id, t.Title, t.Description, t.ArtworkUrl,
                new UnifiedCreatorSummaryDto(t.CreatorUserId, t.Creator != null ? t.Creator.Handle : null, t.Creator != null ? t.Creator.DisplayName : "Creator", null),
                t.CreatedAtUtc, 1.0, "New track from " + (t.Creator != null ? t.Creator.DisplayName : "Creator")
            ))
            .ToListAsync(ct);
        items.AddRange(tracks);


        var sorted = items.OrderByDescending(x => x.PublishedAtUtc).Take(limit).ToList();
        return new FollowingFeedDto(sorted, sorted.Count, DateTime.UtcNow);
    }

    public async Task<List<Article>> GetRecommendedNewsAsync(Guid? userId, int limit = 10, CancellationToken ct = default)
    {
        return await _db.Articles
            .Include(a => a.Author)
            .Include(a => a.ArticleCategories).ThenInclude(ac => ac.Category)
            .Where(a => a.Status == ContentPublishStatus.Published)
            .OrderByDescending(a => a.IsBreakingNews)
            .ThenByDescending(a => a.IsFeatured)
            .ThenByDescending(a => a.ViewCount + a.LikeCount * 5)
            .Take(limit)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public async Task<List<Podcast>> GetRecommendedPodcastsAsync(Guid? userId, int limit = 10, CancellationToken ct = default)
    {
        return await _db.Podcasts
            .Include(p => p.Creator)
            .OrderByDescending(p => p.SubscriberCount)
            .Take(limit)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public async Task<List<AudioTrack>> GetRecommendedAudioTracksAsync(Guid? userId, int limit = 10, CancellationToken ct = default)
    {
        return await _db.AudioTracks
            .Include(t => t.Creator)
            .Where(t => t.Visibility == Visibility.Public && t.Status == ContentPublishStatus.Published)
            .OrderByDescending(t => t.PlayCount + t.LikeCount * 3)
            .Take(limit)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public async Task<List<Book>> GetRecommendedBooksAsync(Guid? userId, int limit = 10, CancellationToken ct = default)
    {
        return await _db.Books
            .OrderByDescending(b => b.ReadCount + b.LikeCount * 2)
            .Take(limit)
            .AsNoTracking()
            .ToListAsync(ct);
    }
}

