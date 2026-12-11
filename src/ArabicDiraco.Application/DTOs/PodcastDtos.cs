using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

public record PodcastDto(
    Guid Id,
    string Title,
    string Slug,
    string Description,
    string? CoverImageUrl,
    string? Language,
    string? WebsiteUrl,
    string? AuthorName,
    string? Category,
    string? SubCategory,
    bool IsExplicit,
    Guid CreatorId,
    string CreatorName,
    int SubscriberCount,
    int TotalEpisodes,
    DateTime CreatedAtUtc,
    Guid? CoverMediaId = null
);

public record CreatePodcastRequest(
    string Title,
    string Description,
    string? CoverImageUrl = null,
    string? Language = null,
    string? WebsiteUrl = null,
    string? AuthorName = null,
    string? Category = null,
    string? SubCategory = null,
    bool IsExplicit = false,
    Guid? CoverMediaId = null
);

public record UpdatePodcastRequest(
    string Title,
    string Description,
    string? CoverImageUrl = null,
    string? Language = null,
    string? WebsiteUrl = null,
    string? AuthorName = null,
    string? Category = null,
    string? SubCategory = null,
    bool IsExplicit = false,
    Guid? CoverMediaId = null
);

public record PodcastEpisodeDto(
    Guid Id,
    Guid PodcastId,
    string PodcastTitle,
    string Title,
    string Slug,
    string Description,
    string AudioFileUrl,
    string? StreamingUrl,
    int EpisodeNumber,
    int SeasonNumber,
    int DurationSeconds,
    long FileSizeBytes,
    bool IsExplicit,
    ContentPublishStatus Status,
    DateTime? PublishedAtUtc,
    DateTime? ScheduledPublishAtUtc,
    string? Hosts,
    string? Guests,
    long PlayCount,
    long LikeCount,
    long CommentCount,
    DateTime CreatedAtUtc,
    Guid? AudioMediaId = null
);

public record CreateEpisodeRequest(
    string Title,
    string Description,
    string AudioFileUrl = "",
    string? StreamingUrl = null,
    int EpisodeNumber = 0,
    int SeasonNumber = 0,
    int DurationSeconds = 0,
    long FileSizeBytes = 0,
    bool IsExplicit = false,
    DateTime? ScheduledPublishAtUtc = null,
    string? Hosts = null,
    string? Guests = null,
    Guid? AudioMediaId = null,
    ContentPublishStatus Status = ContentPublishStatus.Published
);

public record UpdateEpisodeRequest(
    string Title,
    string Description,
    string? AudioFileUrl = null,
    string? StreamingUrl = null,
    int EpisodeNumber = 0,
    int SeasonNumber = 0,
    int DurationSeconds = 0,
    long FileSizeBytes = 0,
    bool IsExplicit = false,
    DateTime? ScheduledPublishAtUtc = null,
    string? Hosts = null,
    string? Guests = null,
    Guid? AudioMediaId = null,
    ContentPublishStatus? Status = null
);
