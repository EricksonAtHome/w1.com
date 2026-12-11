using ArabicDiraco.Application.Brokerage;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Api.BackgroundServices;

/// <summary>
/// Moves the simulated market: every <c>Brokerage:Simulation:StepSeconds</c> seconds (off when 0, the default outside
/// Development), every active instrument gets a small random price move, day orders from earlier days expire, and the
/// open orders are worked at the new prices. Simulation only: nothing here touches real markets or money.
/// </summary>
public sealed class BrokerageMarketWorker : BackgroundService
{
    private readonly IServiceProvider _services;
    private readonly ILogger<BrokerageMarketWorker> _logger;
    private readonly TimeSpan _interval;

    public BrokerageMarketWorker(IServiceProvider services, ILogger<BrokerageMarketWorker> logger, IConfiguration configuration, IHostEnvironment environment)
    {
        _services = services;
        _logger = logger;
        var seconds = configuration.GetValue<int?>("Brokerage:Simulation:StepSeconds") ?? (environment.IsDevelopment() ? 30 : 0);
        _interval = seconds > 0 ? TimeSpan.FromSeconds(Math.Max(5, seconds)) : TimeSpan.Zero;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_interval == TimeSpan.Zero) return;
        try { await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken); }
        catch (OperationCanceledException) { return; }
        var random = new Random();
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _services.CreateScope();
                var sp = scope.ServiceProvider;
                if (await sp.GetRequiredService<CmsModuleService>().IsEnabledAsync(BrokeragePlatformModule.ModuleKey, stoppingToken))
                {
                    var moved = await BrokerageAdminService.StepAsync(sp.GetRequiredService<IApplicationDbContext>(), sp.GetRequiredService<BrokerageMarket>(),
                        sp.GetRequiredService<BrokerageOrderService>(), random, stoppingToken);
                    _logger.LogDebug("Simulated market step: {Count} instrument(s) moved.", moved);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // The brokerage tables may not exist yet (first-run setup); try again later.
                _logger.LogDebug(ex, "Simulated market step skipped.");
            }

            try { await Task.Delay(_interval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
