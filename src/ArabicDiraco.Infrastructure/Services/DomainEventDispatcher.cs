using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Enums;
using ArabicDiraco.Domain.Events;

namespace ArabicDiraco.Infrastructure.Services;

public class DomainEventDispatcher : IDomainEventDispatcher
{
    private readonly IApplicationDbContext _db;
    private readonly INotificationService _notificationService;
    private readonly IAuditService _auditService;
    private readonly ILogger<DomainEventDispatcher> _logger;

    public DomainEventDispatcher(
        IApplicationDbContext db,
        INotificationService notificationService,
        IAuditService auditService,
        ILogger<DomainEventDispatcher> logger)
    {
        _db = db;
        _notificationService = notificationService;
        _auditService = auditService;
        _logger = logger;
    }

    public async Task DispatchAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default) where TEvent : IDomainEvent
    {
        _logger.LogInformation("Dispatching domain event: {EventType} at {OccurredAtUtc}", typeof(TEvent).Name, domainEvent.OccurredAtUtc);

        switch (domainEvent)
        {
            case UserFollowedCreatorEvent e:
                await HandleUserFollowedCreatorAsync(e, ct);
                break;

            case CreatorVerifiedEvent e:
                await HandleCreatorVerifiedAsync(e, ct);
                break;

            case EpisodePublishedEvent e:
                await HandleEpisodePublishedAsync(e, ct);
                break;

            case ArticlePublishedEvent e:
                await _auditService.LogAsync("ArticlePublished", "Article", e.ArticleId.ToString(), new { e.Title, e.AuthorId }, ct);
                break;

            case AudioPublishedEvent e:
                await _auditService.LogAsync("AudioPublished", "AudioTrack", e.AudioTrackId.ToString(), new { e.Title, e.CreatorId }, ct);
                break;

            case CommentCreatedEvent e:
                await HandleCommentCreatedAsync(e, ct);
                break;

            case ContentLikedEvent e:
                await _auditService.LogAsync("ContentLiked", e.ContentType.ToString(), e.ContentId.ToString(), new { e.UserId }, ct);
                break;

            case ContentSavedEvent e:
                await _auditService.LogAsync("ContentSaved", e.ContentType.ToString(), e.ContentId.ToString(), new { e.UserId }, ct);
                break;

            default:
                _logger.LogDebug("Unhandled domain event: {EventType}", typeof(TEvent).Name);
                break;
        }
    }

    private async Task HandleUserFollowedCreatorAsync(UserFollowedCreatorEvent e, CancellationToken ct)
    {
        await _auditService.LogAsync("UserFollowedCreator", "User", e.CreatorUserId.ToString(), new { e.FollowerId }, ct);

        var follower = await _db.Users.FindAsync([e.FollowerId], ct);
        var followerName = follower?.DisplayName ?? "Someone";

        await _notificationService.SendNotificationAsync(
            e.CreatorUserId,
            "New Follower",
            $"{followerName} started following your profile.",
            NotificationType.NewFollower,
            ContentType.User,
            e.FollowerId,
            ct);
    }

    private async Task HandleCreatorVerifiedAsync(CreatorVerifiedEvent e, CancellationToken ct)
    {
        await _auditService.LogAsync("CreatorVerified", "CreatorProfile", e.CreatorProfileId.ToString(), new { e.UserId }, ct);

        await _notificationService.SendNotificationAsync(
            e.UserId,
            "Creator Verification Approved",
            "Congratulations! Your creator profile has been verified on Arabic Diraco.",
            NotificationType.VerificationResult,
            ContentType.User,
            e.UserId,
            ct);
    }

    private async Task HandleEpisodePublishedAsync(EpisodePublishedEvent e, CancellationToken ct)
    {
        await _auditService.LogAsync("EpisodePublished", "PodcastEpisode", e.EpisodeId.ToString(), new { e.Title, e.PodcastId }, ct);

        // Notify subscribers of the podcast
        var subscribers = await _db.Subscriptions
            .Where(s => s.TargetType == ContentType.Podcast && s.TargetId == e.PodcastId)
            .Select(s => s.UserId)
            .Take(100)
            .ToListAsync(ct);

        foreach (var subUserId in subscribers)
        {
            await _notificationService.SendNotificationAsync(
                subUserId,
                "New Episode Available",
                $"A new episode '{e.Title}' was published.",
                NotificationType.NewEpisode,
                ContentType.PodcastEpisode,
                e.EpisodeId,
                ct);
        }
    }

    private async Task HandleCommentCreatedAsync(CommentCreatedEvent e, CancellationToken ct)
    {
        await _auditService.LogAsync("CommentCreated", "Comment", e.CommentId.ToString(), new { e.UserId, e.ContentType, e.ContentId }, ct);

        if (e.ParentCommentId.HasValue)
        {
            var parent = await _db.Comments.FindAsync([e.ParentCommentId.Value], ct);
            if (parent != null && parent.UserId != e.UserId)
            {
                await _notificationService.SendNotificationAsync(
                    parent.UserId,
                    "New Reply to Your Comment",
                    "Someone replied to your comment.",
                    NotificationType.CommentReply,
                    e.ContentType,
                    e.ContentId,
                    ct);
            }
        }
    }
}
