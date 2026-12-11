using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Events;

public interface IDomainEvent
{
    DateTime OccurredAtUtc { get; }
}

public record UserFollowedCreatorEvent(Guid FollowerId, Guid CreatorUserId) : IDomainEvent
{
    public DateTime OccurredAtUtc { get; } = DateTime.UtcNow;
}

public record EpisodePublishedEvent(Guid EpisodeId, Guid PodcastId, string Title) : IDomainEvent
{
    public DateTime OccurredAtUtc { get; } = DateTime.UtcNow;
}

public record ArticlePublishedEvent(Guid ArticleId, string Title, Guid AuthorId) : IDomainEvent
{
    public DateTime OccurredAtUtc { get; } = DateTime.UtcNow;
}

public record AudioPublishedEvent(Guid AudioTrackId, string Title, Guid CreatorId) : IDomainEvent
{
    public DateTime OccurredAtUtc { get; } = DateTime.UtcNow;
}

public record CommentCreatedEvent(Guid CommentId, Guid UserId, ContentType ContentType, Guid ContentId, Guid? ParentCommentId) : IDomainEvent
{
    public DateTime OccurredAtUtc { get; } = DateTime.UtcNow;
}

public record ContentLikedEvent(Guid UserId, ContentType ContentType, Guid ContentId) : IDomainEvent
{
    public DateTime OccurredAtUtc { get; } = DateTime.UtcNow;
}

public record ContentSavedEvent(Guid UserId, ContentType ContentType, Guid ContentId) : IDomainEvent
{
    public DateTime OccurredAtUtc { get; } = DateTime.UtcNow;
}

public record CreatorVerifiedEvent(Guid CreatorProfileId, Guid UserId) : IDomainEvent
{
    public DateTime OccurredAtUtc { get; } = DateTime.UtcNow;
}
