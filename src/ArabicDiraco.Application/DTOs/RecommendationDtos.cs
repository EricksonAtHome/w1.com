using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

public record HomeFeedDto(
    List<HomeFeedSectionDto> Sections,
    DateTime GeneratedAtUtc,
    bool IsPersonalized
);

public record HomeFeedSectionDto(
    string Title,
    string ContentType,
    List<UnifiedContentItemDto> Items,
    int TotalItems,
    string? RankingMetadata = null
);

public record RecommendationScoreBreakdownDto(
    double CreatorAffinity,
    double CategoryAffinity,
    double TagAffinity,
    double Freshness,
    double Popularity,
    double Engagement,
    double TotalScore,
    string PrimaryReason
);

public record DismissRecommendationRequest(
    ContentType ContentType,
    Guid ContentId,
    string? Reason = null
);

public record FollowingFeedDto(
    List<UnifiedContentItemDto> Items,
    int TotalCount,
    DateTime GeneratedAtUtc
);
