using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.BackgroundServices;

public class ScheduledPublishingWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ScheduledPublishingWorker> _logger;

    public ScheduledPublishingWorker(IServiceProvider serviceProvider, ILogger<ScheduledPublishingWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Scheduled Publishing Worker is running.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
                var now = DateTime.UtcNow;

                // 1. Articles scheduled for publishing
                var pendingArticles = await db.Articles
                    .Where(a => a.Status == ContentPublishStatus.Approved &&
                                a.ScheduledPublishAtUtc.HasValue &&
                                a.ScheduledPublishAtUtc.Value <= now)
                    .ToListAsync(stoppingToken);

                foreach (var article in pendingArticles)
                {
                    article.Status = ContentPublishStatus.Published;
                    article.PublishedAtUtc = now;
                    _logger.LogInformation("Auto-published scheduled article: {Title} (ID: {Id})", article.Title, article.Id);
                }

                // 2. Podcast episodes scheduled for publishing
                var pendingEpisodes = await db.PodcastEpisodes
                    .Where(e => e.Status == ContentPublishStatus.Approved &&
                                e.ScheduledPublishAtUtc.HasValue &&
                                e.ScheduledPublishAtUtc.Value <= now)
                    .ToListAsync(stoppingToken);

                foreach (var ep in pendingEpisodes)
                {
                    ep.Status = ContentPublishStatus.Published;
                    ep.PublishedAtUtc = now;
                    _logger.LogInformation("Auto-published scheduled podcast episode: {Title} (ID: {Id})", ep.Title, ep.Id);
                }

                if (pendingArticles.Any() || pendingEpisodes.Any())
                {
                    await db.SaveChangesAsync(stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred in ScheduledPublishingWorker.");
            }

            await Task.Delay(TimeSpan.FromSeconds(60), stoppingToken);
        }
    }
}
