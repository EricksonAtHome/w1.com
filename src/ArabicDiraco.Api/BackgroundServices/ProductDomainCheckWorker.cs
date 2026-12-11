using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Products;

namespace ArabicDiraco.Api.BackgroundServices;

/// <summary>
/// Every 10 minutes, checks up to 25 product domains that were not checked within <c>Products:CheckIntervalHours</c>:
/// whether they reach the portal and how their certificate stands. Status changes are written to the audit trail.
/// </summary>
public sealed class ProductDomainCheckWorker : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);
    private const int PerRun = 25;
    private readonly IServiceProvider _services;
    private readonly ILogger<ProductDomainCheckWorker> _logger;

    public ProductDomainCheckWorker(IServiceProvider services, ILogger<ProductDomainCheckWorker> logger)
    {
        _services = services;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _services.CreateScope();
                var sp = scope.ServiceProvider;
                if (await sp.GetRequiredService<CmsModuleService>().IsEnabledAsync(ProductService.ModuleKey, stoppingToken))
                {
                    var checkedCount = await ProductService.CheckDueAsync(sp.GetRequiredService<IApplicationDbContext>(),
                        sp.GetRequiredService<ICmsRequestContext>(), sp.GetRequiredService<IProductDomainProbe>(),
                        sp.GetRequiredService<ProductOptions>(), PerRun, stoppingToken);
                    if (checkedCount > 0) _logger.LogInformation("Checked {Count} product domain(s).", checkedCount);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // The product tables may not exist yet (first-run setup); try again later.
                _logger.LogDebug(ex, "Product domain check run skipped.");
            }

            try { await Task.Delay(Interval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
