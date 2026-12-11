using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Events;
using ArabicDiraco.Infrastructure.Services;

namespace ArabicDiraco.Api.BackgroundServices;

/// <summary>
/// Delivers platform events from the transactional outbox to their consumers (see <see cref="PlatformEventProcessor"/>).
/// Several API instances may run it at once: events are claimed with a lease. Set
/// <c>PlatformEvents:WorkerEnabled</c> to false to run delivery elsewhere (or, in tests, by hand).
/// </summary>
public class OutboxProcessingWorker : BackgroundService
{
    private const int BatchSize = 20;
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(2);

    private readonly PlatformEventProcessor _processor;
    private readonly IConfiguration _configuration;
    private readonly ILogger<OutboxProcessingWorker> _logger;
    private readonly string _workerId = NewWorkerId();

    public OutboxProcessingWorker(PlatformEventProcessor processor, IConfiguration configuration, ILogger<OutboxProcessingWorker> logger)
    {
        _processor = processor;
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>Machine, process and a random part, so two instances never share an id; at most 100 characters.</summary>
    private static string NewWorkerId()
    {
        var id = $"{Environment.MachineName}:{Environment.ProcessId}:{Guid.NewGuid():N}";
        return id.Length <= 100 ? id : id[^100..];
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_configuration.GetValue("PlatformEvents:WorkerEnabled", true))
        {
            _logger.LogInformation("Platform event delivery is turned off on this instance (PlatformEvents:WorkerEnabled=false).");
            return;
        }

        _logger.LogInformation("Platform event delivery started as {WorkerId} with {Consumers} consumer(s).", _workerId, _processor.Consumers.Count);
        while (!stoppingToken.IsCancellationRequested)
        {
            var handled = 0;
            try
            {
                using var activity = ArabicDiracoTelemetry.StartActivity("ProcessPlatformEvents");
                handled = await _processor.ProcessDueAsync(_workerId, BatchSize, stoppingToken);
                if (handled > 0) ArabicDiracoTelemetry.OutboxEventsProcessed.Add(handled);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                ArabicDiracoTelemetry.OutboxEventsFailed.Add(1);
                _logger.LogError(ex, "Platform event delivery failed; it tries again shortly.");
            }

            // A full batch means more may be waiting: go on at once.
            if (handled < BatchSize)
            {
                try { await Task.Delay(IdleDelay, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }
    }
}
