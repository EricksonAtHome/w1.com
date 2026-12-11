using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;
using ArabicDiraco.Infrastructure.Services;

namespace ArabicDiraco.Api.BackgroundServices;

public class WebhookDeliveryBackgroundWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<WebhookDeliveryBackgroundWorker> _logger;

    public WebhookDeliveryBackgroundWorker(
        IServiceProvider serviceProvider,
        ILogger<WebhookDeliveryBackgroundWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Webhook Delivery Background Worker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessPendingDeliveriesAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error processing webhook deliveries in background worker.");
            }

            // Wait 5 seconds before next polling cycle
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }

        _logger.LogInformation("Webhook Delivery Background Worker stopped.");
    }

    private async Task ProcessPendingDeliveriesAsync(CancellationToken ct)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var deliveryClient = scope.ServiceProvider.GetRequiredService<WebhookDeliveryClient>();

        var now = DateTime.UtcNow;
        var pendingDeliveries = await db.WebhookDeliveries
            .Include(d => d.WebhookEndpoint)
            .Where(d =>
                (d.Status == WebhookDeliveryStatus.Pending) ||
                (d.Status == WebhookDeliveryStatus.Failed && d.NextRetryAtUtc <= now && d.Attempt < 5))
            .OrderBy(d => d.CreatedAtUtc)
            .Take(20)
            .ToListAsync(ct);

        if (pendingDeliveries.Count == 0) return;

        foreach (var delivery in pendingDeliveries)
        {
            if (delivery.WebhookEndpoint == null ||
                delivery.WebhookEndpoint.Status != WebhookEndpointStatus.Active ||
                delivery.WebhookEndpoint.IsDeleted)
            {
                delivery.Status = WebhookDeliveryStatus.Exhausted;
                delivery.Error = "Webhook endpoint is disabled or removed.";
                continue;
            }

            delivery.Attempt++;

            var result = await deliveryClient.DeliverAsync(
                delivery.WebhookEndpoint.Url,
                delivery.WebhookEndpoint.SecretHash,
                delivery.EventId,
                delivery.PayloadJson,
                ct
            );

            delivery.ResponseStatus = result.StatusCode;
            delivery.ResponseTimeMs = result.ResponseTimeMs;
            delivery.Error = result.Error;

            if (result.Success)
            {
                delivery.Status = WebhookDeliveryStatus.Delivered;
                delivery.DeliveredAtUtc = DateTime.UtcNow;
                delivery.NextRetryAtUtc = null;
                _logger.LogInformation("Delivered webhook {EventId} to {Url} (Attempt: {Attempt})", delivery.EventId, delivery.WebhookEndpoint.Url, delivery.Attempt);
            }
            else
            {
                if (result.ShouldRetry && delivery.Attempt < 5)
                {
                    delivery.Status = WebhookDeliveryStatus.Failed;
                    // Exponential backoff: 1 min, 5 min, 15 min, 30 min, 60 min
                    var delayMinutes = delivery.Attempt switch
                    {
                        1 => 1,
                        2 => 5,
                        3 => 15,
                        4 => 30,
                        _ => 60
                    };
                    delivery.NextRetryAtUtc = DateTime.UtcNow.AddMinutes(delayMinutes);
                    _logger.LogWarning("Webhook {EventId} failed. Scheduled retry #{Attempt} in {Delay}m. Error: {Err}",
                        delivery.EventId, delivery.Attempt, delayMinutes, result.Error);
                }
                else
                {
                    delivery.Status = WebhookDeliveryStatus.Exhausted;
                    delivery.NextRetryAtUtc = null;
                    _logger.LogError("Webhook {EventId} exhausted after {Attempt} attempts. Error: {Err}",
                        delivery.EventId, delivery.Attempt, result.Error);
                }
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
