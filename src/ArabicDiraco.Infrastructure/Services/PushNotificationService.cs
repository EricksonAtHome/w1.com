using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Services;

public class PushNotificationService : IPushNotificationService
{
    private readonly IApplicationDbContext _db;
    private readonly ILogger<PushNotificationService> _logger;

    public PushNotificationService(IApplicationDbContext db, ILogger<PushNotificationService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<bool> SendPushAsync(
        Guid userId,
        string title,
        string message,
        NotificationType type,
        Dictionary<string, string>? data = null,
        CancellationToken ct = default)
    {
        // 1. Check user notification preference
        var pref = await _db.UserNotificationPreferences.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (pref != null && !pref.PushEnabled)
        {
            _logger.LogInformation("Push notification suppressed by user preference for user {UserId}", userId);
            return false;
        }

        // Specific channel filters
        if (pref != null)
        {
            if (type == NotificationType.BreakingNews && !pref.BreakingNews) return false;
            if (type == NotificationType.NewEpisode && !pref.PodcastUpdates) return false;
            if (type == NotificationType.CreatorUpdate && !pref.CreatorUpdates) return false;
        }

        // 2. Fetch user devices with valid push tokens
        var devices = await _db.UserDevices
            .Where(d => d.UserId == userId && !string.IsNullOrEmpty(d.PushToken))
            .ToListAsync(ct);

        if (devices.Count == 0)
        {
            _logger.LogDebug("No registered push devices found for user {UserId}", userId);
            return false;
        }

        foreach (var device in devices)
        {
            // Provider adapter routing
            switch (device.DeviceType)
            {
                case DeviceType.Ios:
                    // Apple Push Notification Service (APNs) adapter simulation
                    _logger.LogInformation("Dispatched APNs push to token {TokenMask} for device {DeviceId}: {Title}",
                        MaskToken(device.PushToken), device.DeviceId, title);
                    break;

                case DeviceType.Android:
                    // Firebase Cloud Messaging (FCM) adapter simulation
                    _logger.LogInformation("Dispatched FCM push to token {TokenMask} for device {DeviceId}: {Title}",
                        MaskToken(device.PushToken), device.DeviceId, title);
                    break;

                case DeviceType.Web:
                default:
                    // WebPush adapter simulation
                    _logger.LogInformation("Dispatched WebPush to endpoint {TokenMask} for device {DeviceId}: {Title}",
                        MaskToken(device.PushToken), device.DeviceId, title);
                    break;
            }
        }

        return true;
    }

    private static string MaskToken(string? token)
    {
        if (string.IsNullOrEmpty(token)) return "***";
        return token.Length > 8 ? $"{token[..4]}...{token[^4..]}" : "***";
    }
}
