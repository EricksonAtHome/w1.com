using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Services;

public class NotificationService : INotificationService
{
    private readonly IApplicationDbContext _db;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        IApplicationDbContext db,
        ILogger<NotificationService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task SendNotificationAsync(
        Guid userId,
        string title,
        string message,
        NotificationType type,
        ContentType? targetType = null,
        Guid? targetId = null,
        CancellationToken ct = default)
    {
        var notification = new Notification
        {
            UserId = userId,
            Title = title.Trim(),
            Message = message.Trim(),
            Type = type,
            TargetContentType = targetType,
            TargetContentId = targetId,
            IsRead = false
        };

        _db.Notifications.Add(notification);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("NOTIFICATION to user {UserId}: {Title} - {Message}", userId, title, message);
    }
}
