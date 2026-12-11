using ArabicDiraco.Application.Cms;

namespace ArabicDiraco.Api.BackgroundServices;

/// <summary>
/// Seals new audit rows into the hash chain every few seconds, and does a full pass every hour to catch rows written
/// late with an older time.
/// </summary>
public sealed class AuditChainWorker : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan FullPass = TimeSpan.FromHours(1);
    private readonly ICmsAuditChain _chain;
    private readonly ILogger<AuditChainWorker> _logger;

    public AuditChainWorker(ICmsAuditChain chain, ILogger<AuditChainWorker> logger)
    {
        _chain = chain;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var lastFull = DateTime.MinValue;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var full = DateTime.UtcNow - lastFull > FullPass;
                var sealedRows = await _chain.SealAsync(!full, stoppingToken);
                if (full) lastFull = DateTime.UtcNow;
                if (sealedRows > 0) _logger.LogDebug("Audit chain: sealed {Count} row(s).", sealedRows);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // The tables may not exist yet (first-run setup); try again later.
                _logger.LogDebug(ex, "Audit chain sealing skipped.");
            }
            try { await Task.Delay(Interval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
