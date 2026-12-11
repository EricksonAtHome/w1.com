using ArabicDiraco.Application.Cms;

namespace ArabicDiraco.Api.BackgroundServices;

/// <summary>Publishes CMS records whose scheduled publish time has passed, every 30 seconds.</summary>
public sealed class CmsSchedulerWorker : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);
    private readonly IServiceProvider _services;
    private readonly ILogger<CmsSchedulerWorker> _logger;

    public CmsSchedulerWorker(IServiceProvider services, ILogger<CmsSchedulerWorker> logger)
    {
        _services = services;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _services.CreateScope();
                var records = scope.ServiceProvider.GetRequiredService<CmsRecordService>();
                var published = await records.PublishDueAsync(DateTime.UtcNow, stoppingToken);
                if (published > 0) _logger.LogInformation("CMS scheduler published {Count} record(s).", published);
                var db = scope.ServiceProvider.GetRequiredService<ArabicDiraco.Application.Interfaces.IApplicationDbContext>();
                var expired = await CmsApprovalService.ExpireDueAsync(db, DateTime.UtcNow, stoppingToken);
                if (expired > 0) _logger.LogInformation("CMS scheduler expired {Count} approval request(s).", expired);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // The CMS tables may not exist yet (first-run setup); try again later.
                _logger.LogDebug(ex, "CMS scheduler run skipped.");
            }

            try { await Task.Delay(Interval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
