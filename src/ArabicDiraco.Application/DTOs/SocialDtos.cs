using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

public record CommentDto(
    Guid Id,
    Guid UserId,
    string UserName,
    string? UserAvatarUrl,
    ContentType ContentType,
    Guid ContentId,
    Guid? ParentCommentId,
    string Content,
    bool IsEdited,
    long LikeCount,
    List<CommentDto> Replies,
    DateTime CreatedAtUtc
);

public record CreateCommentRequest(
    ContentType ContentType,
    Guid ContentId,
    Guid? ParentCommentId,
    string Content
);

public record UpdateCommentRequest(
    string Content
);

public record LikeToggleResponse(
    bool IsLiked,
    long TotalLikes
);

public record FollowDto(
    Guid FollowerId,
    string FollowerName,
    Guid FolloweeId,
    string FolloweeName,
    DateTime FollowedAtUtc
);

public record FollowStatsDto(
    int FollowersCount,
    int FollowingCount,
    bool IsFollowing
);

public record SubscriptionDto(
    Guid Id,
    Guid UserId,
    ContentType TargetType,
    Guid TargetId,
    string TargetTitle,
    DateTime CreatedAtUtc
);

public record ListeningHistoryDto(
    Guid Id,
    ContentType ContentType,
    Guid ContentId,
    string Title,
    string? ArtworkUrl,
    int ProgressSeconds,
    int TotalDurationSeconds,
    bool IsCompleted,
    DateTime PlayedAtUtc
);

public record RecordListeningProgressRequest(
    ContentType ContentType,
    Guid ContentId,
    int ProgressSeconds,
    int TotalDurationSeconds,
    bool IsCompleted
);
