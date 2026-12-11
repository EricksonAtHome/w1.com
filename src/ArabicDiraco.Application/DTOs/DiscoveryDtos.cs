using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

public record UnifiedCreatorSummaryDto(
    Guid? Id,
    string? Username,
    string? DisplayName,
    string? AvatarUrl
);

public record UnifiedContentItemDto(
    string Type,
    Guid Id,
    string Title,
    string? Description,
    string? ImageUrl,
    UnifiedCreatorSummaryDto? Creator,
    DateTime? PublishedAtUtc = null,
    double? RelevanceScore = null,
    string? Reason = null
);

public record TrendingItemDto(
    string Type,
    Guid Id,
    string Title,
    string? Description,
    string? ImageUrl,
    UnifiedCreatorSummaryDto? Creator,
    double Score,
    long PlaysOrViews,
    long Likes,
    long Saves,
    DateTime? PublishedAtUtc
);

public record DiscoveryFeedDto(
    List<FeaturedContentDto> Featured,
    List<TrendingItemDto> Trending,
    List<UnifiedContentItemDto> ForYou,
    List<UnifiedContentItemDto> Recent
);

public record RecommendationItemDto(
    UnifiedContentItemDto Content,
    string Reason,
    double Score
);

public record FeaturedContentDto(
    Guid Id,
    ContentType ContentType,
    Guid ContentId,
    int Position,
    string? Title,
    string? Description,
    string? ImageUrl,
    DateTime? StartAtUtc,
    DateTime? EndAtUtc,
    Guid? CreatedById,
    DateTime CreatedAtUtc
);

public record CreateFeaturedContentRequest(
    ContentType ContentType,
    Guid ContentId,
    int Position = 0,
    DateTime? StartAtUtc = null,
    DateTime? EndAtUtc = null
);

public record SavedItemDto(
    Guid Id,
    Guid UserId,
    ContentType ContentType,
    Guid ContentId,
    string Title,
    string? Description,
    string? ImageUrl,
    DateTime CreatedAtUtc
);

public record CreateSavedItemRequest(
    ContentType ContentType,
    Guid ContentId
);

public record CreatorDashboardDto(
    int Followers,
    long TotalPlays,
    long TotalLikes,
    int TotalContent,
    int PodcastCount,
    int AudioCount,
    int ArticleCount,
    int BookCount,
    List<CreatorRecentActivityDto> RecentActivity
);

public record CreatorRecentActivityDto(
    string Type,
    string Title,
    DateTime TimestampUtc,
    string? Details = null
);

public record CreatorContentItemDto(
    string Type,
    Guid Id,
    string Title,
    string Status,
    DateTime CreatedAtUtc,
    DateTime? PublishedAtUtc,
    long ViewsOrPlays,
    long Likes
);

public record CreatorVerificationRequestDto(
    Guid Id,
    Guid CreatorProfileId,
    Guid UserId,
    string Username,
    string DisplayName,
    VerificationStatus Status,
    DateTime? RequestedAtUtc,
    string? Notes = null
);

public record CreatorVerificationDecisionRequest(
    VerificationStatus Status,
    string? Notes = null
);

public record RequestVerificationRequest(
    string? Notes = null
);

public record UpdateCreatorProfileRequest(
    string? DisplayName,
    string? Username,
    string? Bio,
    Guid? AvatarMediaId,
    Guid? BannerMediaId,
    string? Website,
    string? Location
);

public record CreatorProfileSummaryDto(
    Guid Id,
    Guid UserId,
    string Username,
    string DisplayName,
    string? Bio,
    string? AvatarUrl,
    bool IsVerified,
    VerificationStatus VerificationStatus,
    int FollowerCount
);

public record CreatorDetailDto(
    Guid Id,
    Guid UserId,
    string Username,
    string DisplayName,
    string? Bio,
    string? AvatarUrl,
    string? BannerUrl,
    string? Website,
    string? Location,
    bool IsVerified,
    VerificationStatus VerificationStatus,
    int FollowerCount,
    int FollowingCount,
    DateTime CreatedAtUtc,
    List<PodcastDto> Podcasts,
    List<AudioTrackDto> Audio,
    List<ArticleDto> Articles,
    List<BookDto> Books,
    List<PlaylistDto> Playlists
);

public record FollowingListDto(
    List<CreatorProfileSummaryDto> Creators,
    List<PodcastDto> Podcasts,
    List<RadioStationDto> RadioStations
);

public record ContinueListeningDto(
    Guid Id,
    Guid? MediaId,
    ContentType ContentType,
    Guid ContentId,
    string Title,
    string? ArtworkUrl,
    string? CreatorName,
    int ProgressSeconds,
    int TotalDurationSeconds,
    bool Completed,
    DateTime LastPlayedAtUtc
);

public record ContinueReadingDto(
    Guid Id,
    Guid BookId,
    string BookTitle,
    string? CoverImageUrl,
    string Author,
    Guid? ChapterId,
    string? ChapterTitle,
    int Position,
    decimal Percentage,
    DateTime LastReadAtUtc,
    bool Completed
);

public record ReadingHistoryItemDto(
    Guid Id,
    Guid BookId,
    string BookTitle,
    string? CoverImageUrl,
    string Author,
    Guid? ChapterId,
    string? ChapterTitle,
    int Position,
    DateTime LastReadAtUtc,
    bool Completed
);
