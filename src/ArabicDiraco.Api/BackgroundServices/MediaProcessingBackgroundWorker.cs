using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ArabicDiraco.Application.Common;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;
using ArabicDiraco.Infrastructure.Services;

namespace ArabicDiraco.Api.BackgroundServices;

public class MediaProcessingBackgroundWorker : BackgroundService
{
    private readonly IMediaProcessingQueue _queue;
    private readonly IServiceProvider _serviceProvider;
    private readonly IOptionsMonitor<WorkerOptions> _workerOptions;
    private readonly IOptionsMonitor<MediaOptions> _mediaOptions;
    private readonly ILogger<MediaProcessingBackgroundWorker> _logger;
    private readonly string _workerId = $"worker_{Guid.NewGuid():N}";
    private DateTime _lastStuckCheckUtc = DateTime.MinValue;

    public MediaProcessingBackgroundWorker(
        IMediaProcessingQueue queue,
        IServiceProvider serviceProvider,
        IOptionsMonitor<WorkerOptions> workerOptions,
        IOptionsMonitor<MediaOptions> mediaOptions,
        ILogger<MediaProcessingBackgroundWorker> logger)
    {
        _queue = queue;
        _serviceProvider = serviceProvider;
        _workerOptions = workerOptions;
        _mediaOptions = mediaOptions;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("MediaProcessingBackgroundWorker started with ID {WorkerId}.", _workerId);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // 1. Periodically detect and reclaim stuck jobs
                if (DateTime.UtcNow - _lastStuckCheckUtc > TimeSpan.FromMinutes(1))
                {
                    _lastStuckCheckUtc = DateTime.UtcNow;
                    using var reclaimScope = _serviceProvider.CreateScope();
                    var reclaimJobService = reclaimScope.ServiceProvider.GetRequiredService<IMediaProcessingJobService>();
                    var timeout = TimeSpan.FromMinutes(_workerOptions.CurrentValue.JobHeartbeatTimeoutMinutes);
                    await reclaimJobService.ReclaimStuckJobsAsync(timeout, stoppingToken);
                }

                // 2. Wait for either a queued signal or run periodic check
                var dequeuedTask = _queue.DequeueAsync(stoppingToken).AsTask();
                var delayTask = Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

                await Task.WhenAny(dequeuedTask, delayTask);

                // 3. Process claimed jobs with concurrency limit
                while (!stoppingToken.IsCancellationRequested)
                {
                    using var scope = _serviceProvider.CreateScope();
                    var jobService = scope.ServiceProvider.GetRequiredService<IMediaProcessingJobService>();
                    var processor = scope.ServiceProvider.GetRequiredService<IMediaProcessor>();

                    var job = await jobService.ClaimNextJobAsync(_workerId, stoppingToken);
                    if (job == null)
                        break; // No more queued jobs ready for claim

                    _logger.LogInformation("Worker {WorkerId} processing job {JobId} for media {MediaId} (Priority={Priority})",
                        _workerId, job.Id, job.MediaId, job.Priority);

                    using var activity = ArabicDiracoTelemetry.StartActivity("ProcessMediaJob");

                    // Create per-job timeout linked token
                    var maxMinutes = _mediaOptions.CurrentValue.MaxProcessingTimeMinutes;
                    using var jobCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                    jobCts.CancelAfter(TimeSpan.FromMinutes(maxMinutes));

                    try
                    {
                        await jobService.UpdateProgressAsync(job.Id, 20, jobCts.Token);
                        await jobService.UpdateHeartbeatAsync(job.Id, jobCts.Token);

                        await processor.ProcessMediaAsync(job.MediaId, jobCts.Token);

                        await jobService.CompleteJobAsync(job.Id, stoppingToken);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        // Graceful shutdown: return job to RETRYABLE so another worker picks it up
                        _logger.LogWarning("Worker shutting down during job {JobId}. Releasing job back to RETRYABLE.", job.Id);
                        await jobService.FailJobAsync(job.Id, new Exception("Worker stopped during processing. Requeued."), isPermanent: false, CancellationToken.None);
                        break;
                    }
                    catch (OperationCanceledException) when (jobCts.IsCancellationRequested)
                    {
                        _logger.LogError("Job {JobId} exceeded maximum processing time of {Minutes}m.", job.Id, maxMinutes);
                        ArabicDiracoTelemetry.MediaProcessingFailures.Add(1);
                        await jobService.FailJobAsync(job.Id, new TimeoutException($"Media processing exceeded {maxMinutes}m timeout."), isPermanent: false, stoppingToken);
                    }
                    catch (Exception ex)
                    {
                        ArabicDiracoTelemetry.MediaProcessingFailures.Add(1);
                        var isPermanent = ex is FormatException or NotSupportedException or ArgumentException;
                        await jobService.FailJobAsync(job.Id, ex, isPermanent, stoppingToken);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error in MediaProcessingBackgroundWorker loop.");
                await Task.Delay(1000, stoppingToken);
            }
        }

        _logger.LogInformation("MediaProcessingBackgroundWorker {WorkerId} stopped.", _workerId);
    }
}
