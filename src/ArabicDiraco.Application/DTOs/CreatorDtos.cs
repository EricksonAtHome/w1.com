namespace ArabicDiraco.Application.DTOs;

public record CreatorProfileDto(
    Guid Id,
    Guid UserId,
    string Handle,
    string Bio,
    string? Website,
    string? BannerImageUrl,
    string? SocialLinksJson,
    bool IsVerified,
    int FollowerCount,
    long TotalPlays,
    long TotalViews,
    DateTime CreatedAtUtc
);

public record UpsertCreatorProfileRequest(
    string Handle,
    string Bio,
    string? Website,
    string? BannerImageUrl,
    string? SocialLinksJson
);

public record CreatorMetricsDto(
    Guid CreatorId,
    int TotalFollowers,
    long TotalPlays,
    long TotalViews,
    long TotalLikes,
    int PublishedPodcasts,
    int PublishedTracks,
    int PublishedArticles
);
