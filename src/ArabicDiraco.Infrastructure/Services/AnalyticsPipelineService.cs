using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Services;

public class AnalyticsPipelineService : IAnalyticsPipelineService
{
    private readonly IApplicationDbContext _db;

    public AnalyticsPipelineService(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task IngestEventAsync(Guid? userId, IngestAnalyticsEventRequest request, string? clientIp, string? userAgent, CancellationToken ct = default)
    {
        var ipHash = !string.IsNullOrEmpty(clientIp)
            ? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(clientIp)))[..16]
            : null;

        var evt = new AnalyticsEvent
        {
            UserId = userId,
            EventType = request.EventType,
            ContentType = request.ContentType,
            ContentId = request.ContentId,
            DurationSeconds = request.DurationSeconds,
            SessionId = request.SessionId,
            MetadataJson = request.MetadataJson,
            Referrer = request.Referrer,
            IpHash = ipHash,
            UserAgent = userAgent != null ? (userAgent.Length > 200 ? userAgent[..200] : userAgent) : null,
            TimestampUtc = DateTime.UtcNow
        };

        _db.AnalyticsEvents.Add(evt);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<CreatorAnalyticsSummaryDto> GetCreatorAnalyticsAsync(Guid creatorUserId, string period, CancellationToken ct = default)
    {
        var cutoff = period.ToLowerInvariant() switch
        {
            "7d" => DateTime.UtcNow.AddDays(-7),
            "30d" => DateTime.UtcNow.AddDays(-30),
            "90d" => DateTime.UtcNow.AddDays(-90),
            "1y" => DateTime.UtcNow.AddDays(-365),
            _ => DateTime.UtcNow.AddDays(-30)
        };

        var profile = await _db.CreatorProfiles.FirstOrDefaultAsync(cp => cp.UserId == creatorUserId, ct);
        var followers = await _db.Follows.CountAsync(f => f.FolloweeId == creatorUserId, ct);
        var subscribers = await _db.CreatorSubscriptions.CountAsync(s => s.CreatorId == creatorUserId && s.ExpiresAtUtc >= DateTime.UtcNow, ct);

        // Content IDs belonging to this creator
        var audioIds = await _db.AudioTracks.Where(t => t.CreatorId == creatorUserId).Select(t => t.Id).ToListAsync(ct);
        var podcastIds = await _db.Podcasts.Where(p => p.CreatorId == creatorUserId).Select(p => p.Id).ToListAsync(ct);
        var episodeIds = await _db.PodcastEpisodes.Where(e => podcastIds.Contains(e.PodcastId)).Select(e => e.Id).ToListAsync(ct);
        var articleIds = await _db.Articles.Where(a => a.AuthorId == creatorUserId).Select(a => a.Id).ToListAsync(ct);
        var bookIds = await _db.Books.Where(b => b.CreatorId == creatorUserId).Select(b => b.Id).ToListAsync(ct);

        var allContentIds = audioIds.Concat(episodeIds).Concat(articleIds).Concat(bookIds).ToList();

        // Query Aggregated or Event Stats
        var plays = await _db.AnalyticsEvents
            .Where(e => allContentIds.Contains(e.ContentId) && e.TimestampUtc >= cutoff)
            .Where(e => e.EventType == AnalyticsEventType.AudioPlay || e.EventType == AnalyticsEventType.PodcastPlay)
            .CountAsync(ct);

        var views = await _db.AnalyticsEvents
            .Where(e => allContentIds.Contains(e.ContentId) && e.TimestampUtc >= cutoff)
            .Where(e => e.EventType == AnalyticsEventType.ArticleView)
            .CountAsync(ct);

        var uniqueListeners = await _db.AnalyticsEvents
            .Where(e => allContentIds.Contains(e.ContentId) && e.TimestampUtc >= cutoff && e.UserId.HasValue)
            .Select(e => e.UserId)
            .Distinct()
            .CountAsync(ct);

        var likes = await _db.Likes
            .Where(l => allContentIds.Contains(l.ContentId) && l.CreatedAtUtc >= cutoff)
            .CountAsync(ct);

        var saves = await _db.SavedItems
            .Where(s => allContentIds.Contains(s.ContentId) && s.CreatedAtUtc >= cutoff)
            .CountAsync(ct);

        var comments = await _db.Comments
            .Where(c => allContentIds.Contains(c.ContentId) && c.CreatedAtUtc >= cutoff)
            .CountAsync(ct);

        var revenue = await _db.CreatorEarnings
            .Where(e => e.CreatorId == creatorUserId && e.CreatedAtUtc >= cutoff)
            .SumAsync(e => e.NetAmount, ct);

        // Top Content
        var topTracks = await _db.AudioTracks
            .Where(t => t.CreatorId == creatorUserId)
            .OrderByDescending(t => t.PlayCount)
            .Take(3)
            .Select(t => new TopContentMetricDto(t.Id, t.Title, ContentType.AudioTrack, t.PlayCount))
            .ToListAsync(ct);

        var topEpisodes = await _db.PodcastEpisodes
            .Where(e => podcastIds.Contains(e.PodcastId))
            .OrderByDescending(e => e.PlayCount)
            .Take(3)
            .Select(e => new TopContentMetricDto(e.Id, e.Title, ContentType.PodcastEpisode, e.PlayCount))
            .ToListAsync(ct);

        var combinedTop = topTracks.Concat(topEpisodes).OrderByDescending(x => x.MetricValue).Take(5).ToList();

        var totalEvents = plays + views;
        var completedSessions = await _db.PlaybackSessions
            .Where(s => allContentIds.Contains(s.ContentId) && s.Completed && s.StartedAtUtc >= cutoff)
            .CountAsync(ct);
        double completionRate = totalEvents > 0 ? Math.Min(1.0, (double)completedSessions / totalEvents) : 0.0;

        return new CreatorAnalyticsSummaryDto(
            creatorUserId,
            period,
            views,
            uniqueListeners,
            plays,
            Math.Round(completionRate, 2),
            followers,
            saves,
            likes,
            comments,
            subscribers,
            revenue,
            combinedTop
        );
    }

    public async Task<Result<ContentAnalyticsDto>> GetContentAnalyticsAsync(Guid creatorUserId, ContentType contentType, Guid contentId, CancellationToken ct = default)
    {
        // Enforce Creator Isolation: Creator cannot view another creator's content analytics
        bool isOwner = false;
        string title = "Content";

        switch (contentType)
        {
            case ContentType.Article or ContentType.NewsArticle or ContentType.UserArticle:
                var a = await _db.Articles.FindAsync([contentId], ct);
                if (a != null) { isOwner = a.AuthorId == creatorUserId; title = a.Title; }
                break;
            case ContentType.PodcastEpisode:
                var ep = await _db.PodcastEpisodes.Include(e => e.Podcast).FirstOrDefaultAsync(e => e.Id == contentId, ct);
                if (ep != null) { isOwner = ep.Podcast?.CreatorId == creatorUserId; title = ep.Title; }
                break;
            case ContentType.AudioTrack:
                var t = await _db.AudioTracks.FindAsync([contentId], ct);
                if (t != null) { isOwner = t.CreatorId == creatorUserId; title = t.Title; }
                break;
            case ContentType.Book:
                var b = await _db.Books.FindAsync([contentId], ct);
                if (b != null) { isOwner = b.CreatorId == creatorUserId; title = b.Title; }
                break;
        }

        if (!isOwner)
            return Result<ContentAnalyticsDto>.Failure("Unauthorized. You do not have permission to access private analytics for this content.");

        var totalViews = await _db.AnalyticsEvents.CountAsync(e => e.ContentId == contentId, ct);
        var uniqueUsers = await _db.AnalyticsEvents.Where(e => e.ContentId == contentId && e.UserId.HasValue).Select(e => e.UserId).Distinct().CountAsync(ct);
        var likes = await _db.Likes.CountAsync(l => l.ContentId == contentId, ct);
        var saves = await _db.SavedItems.CountAsync(s => s.ContentId == contentId, ct);
        var comments = await _db.Comments.CountAsync(c => c.ContentId == contentId, ct);
        var completions = await _db.PlaybackSessions.CountAsync(s => s.ContentId == contentId && s.Completed, ct);

        // Shares from DailyContentStats
        var shares = await _db.DailyContentStats.Where(s => s.ContentId == contentId).SumAsync(s => s.SharesCount, ct);

        var avgProgress = await _db.ListeningHistories
            .Where(h => h.ContentId == contentId && h.TotalDurationSeconds > 0)
            .Select(h => (double)h.ProgressSeconds / h.TotalDurationSeconds)
            .DefaultIfEmpty(0.0)
            .AverageAsync(ct);

        return Result<ContentAnalyticsDto>.Success(new ContentAnalyticsDto(
            contentId,
            contentType,
            title,
            totalViews,
            uniqueUsers,
            Math.Round(avgProgress * 100, 1),
            completions,
            likes,
            saves,
            comments,
            shares
        ));
    }

    public async Task<PlatformAnalyticsReportDto> GetPlatformAnalyticsAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var today = now.Date;
        var weekAgo = now.AddDays(-7);
        var monthAgo = now.AddDays(-30);

        var activeUsers = await _db.Users.CountAsync(u => u.Status == UserStatus.Active, ct);
        var newUsers = await _db.Users.CountAsync(u => u.CreatedAtUtc >= weekAgo, ct);
        var creatorCount = await _db.CreatorProfiles.CountAsync(ct);

        var totalArticles = await _db.Articles.CountAsync(ct);
        var totalPodcasts = await _db.Podcasts.CountAsync(ct);
        var totalEpisodes = await _db.PodcastEpisodes.CountAsync(ct);
        var totalTracks = await _db.AudioTracks.CountAsync(ct);
        var totalBooks = await _db.Books.CountAsync(ct);
        var totalContent = totalArticles + totalPodcasts + totalEpisodes + totalTracks + totalBooks;

        var dailyPlays = await _db.AnalyticsEvents
            .Where(e => e.TimestampUtc >= today && (e.EventType == AnalyticsEventType.AudioPlay || e.EventType == AnalyticsEventType.PodcastPlay))
            .CountAsync(ct);

        var podcastPlays = await _db.AnalyticsEvents
            .Where(e => e.TimestampUtc >= today && e.EventType == AnalyticsEventType.PodcastPlay)
            .CountAsync(ct);

        var articleViews = await _db.AnalyticsEvents
            .Where(e => e.TimestampUtc >= today && e.EventType == AnalyticsEventType.ArticleView)
            .CountAsync(ct);

        var bookReads = await _db.AnalyticsEvents
            .Where(e => e.TimestampUtc >= today && e.EventType == AnalyticsEventType.BookRead)
            .CountAsync(ct);

        var radioListeners = await _db.AnalyticsEvents
            .Where(e => e.TimestampUtc >= today && e.EventType == AnalyticsEventType.RadioListen)
            .CountAsync(ct);

        // Retention: DAU, WAU, MAU
        var dau = await _db.AnalyticsEvents.Where(e => e.TimestampUtc >= today && e.UserId.HasValue).Select(e => e.UserId).Distinct().CountAsync(ct);
        var wau = await _db.AnalyticsEvents.Where(e => e.TimestampUtc >= weekAgo && e.UserId.HasValue).Select(e => e.UserId).Distinct().CountAsync(ct);
        var mau = await _db.AnalyticsEvents.Where(e => e.TimestampUtc >= monthAgo && e.UserId.HasValue).Select(e => e.UserId).Distinct().CountAsync(ct);

        return new PlatformAnalyticsReportDto(
            activeUsers,
            newUsers,
            totalContent,
            dailyPlays,
            podcastPlays,
            articleViews,
            bookReads,
            radioListeners,
            creatorCount,
            dau,
            wau,
            mau
        );
    }

    public async Task<long> RecordShareAsync(ContentType contentType, Guid contentId, string? targetPlatform, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var stats = await _db.DailyContentStats
            .FirstOrDefaultAsync(s => s.ContentId == contentId && s.ContentType == contentType && s.Date == today, ct);

        if (stats == null)
        {
            stats = new DailyContentStats
            {
                ContentId = contentId,
                ContentType = contentType,
                Date = today,
                SharesCount = 1
            };
            _db.DailyContentStats.Add(stats);
        }
        else
        {
            stats.SharesCount++;
            stats.UpdatedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        return await _db.DailyContentStats.Where(s => s.ContentId == contentId).SumAsync(s => s.SharesCount, ct);
    }
}
