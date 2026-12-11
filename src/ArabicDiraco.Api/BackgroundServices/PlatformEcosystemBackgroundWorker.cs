using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.BackgroundServices;

public class PlatformEcosystemBackgroundWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<PlatformEcosystemBackgroundWorker> _logger;

    public PlatformEcosystemBackgroundWorker(
        IServiceProvider serviceProvider,
        ILogger<PlatformEcosystemBackgroundWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("PlatformEcosystemBackgroundWorker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
                var now = DateTime.UtcNow;

                // 1. Process Expired Subscriptions
                var expiredSubs = await db.CreatorSubscriptions
                    .Where(s => (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trial) && s.ExpiresAtUtc < now)
                    .ToListAsync(stoppingToken);

                foreach (var s in expiredSubs)
                {
                    s.Status = SubscriptionStatus.Expired;
                    s.UpdatedAtUtc = now;
                }

                // 2. Cleanup Expired Entitlements
                var expiredEntitlements = await db.ContentEntitlements
                    .Where(e => e.ExpiresAtUtc.HasValue && e.ExpiresAtUtc.Value < now)
                    .ToListAsync(stoppingToken);

                if (expiredEntitlements.Count > 0)
                {
                    db.ContentEntitlements.RemoveRange(expiredEntitlements);
                }

                // 3. Analytics Aggregation: Rollup DailyContentStats & DailyCreatorStats
                var today = DateOnly.FromDateTime(now);
                var recentEvents = await db.AnalyticsEvents
                    .Where(e => e.TimestampUtc >= now.AddHours(-1))
                    .ToListAsync(stoppingToken);

                var eventsByContent = recentEvents.GroupBy(e => (e.ContentType, e.ContentId));
                foreach (var grp in eventsByContent)
                {
                    var stat = await db.DailyContentStats
                        .FirstOrDefaultAsync(s => s.ContentId == grp.Key.ContentId && s.ContentType == grp.Key.ContentType && s.Date == today, stoppingToken);

                    if (stat == null)
                    {
                        stat = new DailyContentStats
                        {
                            ContentId = grp.Key.ContentId,
                            ContentType = grp.Key.ContentType,
                            Date = today
                        };
                        db.DailyContentStats.Add(stat);
                    }

                    stat.ViewsCount += grp.Count(e => e.EventType == AnalyticsEventType.ArticleView);
                    stat.PlaysCount += grp.Count(e => e.EventType == AnalyticsEventType.AudioPlay || e.EventType == AnalyticsEventType.PodcastPlay);
                    stat.UniqueUsersCount = grp.Where(e => e.UserId.HasValue).Select(e => e.UserId).Distinct().Count();
                    stat.UpdatedAtUtc = now;
                }

                // 4. Update Creator Profile Metrics
                var creators = await db.CreatorProfiles.ToListAsync(stoppingToken);
                foreach (var c in creators)
                {
                    var plays = await db.AudioTracks.Where(t => t.CreatorId == c.UserId).SumAsync(t => (long)t.PlayCount, stoppingToken);
                    var articleViews = await db.Articles.Where(a => a.AuthorId == c.UserId).SumAsync(a => a.ViewCount, stoppingToken);
                    c.TotalPlays = plays;
                    c.TotalViews = articleViews;
                }

                await db.SaveChangesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred during PlatformEcosystem background maintenance cycle.");
            }

            // Wait before next cycle
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }
}
