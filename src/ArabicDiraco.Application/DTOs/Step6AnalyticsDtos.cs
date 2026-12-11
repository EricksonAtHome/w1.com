using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

public record IngestAnalyticsEventRequest(
    AnalyticsEventType EventType,
    ContentType ContentType,
    Guid ContentId,
    int DurationSeconds = 0,
    string? SessionId = null,
    string? MetadataJson = null,
    string? Referrer = null
);

public record CreatorAnalyticsSummaryDto(
    Guid CreatorId,
    string Period, // 7d, 30d, 90d, 1y
    long Views,
    long Listeners,
    long Plays,
    double CompletionRate,
    long Followers,
    long Saves,
    long Likes,
    long Comments,
    int SubscriberCount,
    decimal Revenue,
    List<TopContentMetricDto> TopContent
);

public record ContentAnalyticsDto(
    Guid ContentId,
    ContentType ContentType,
    string Title,
    long TotalViews,
    long UniqueConsumers,
    double AverageConsumptionPercent,
    long Completions,
    long Likes,
    long Saves,
    long Comments,
    long Shares
);

public record PlatformAnalyticsReportDto(
    long ActiveUsers,
    long NewUsers,
    long TotalContent,
    long DailyPlays,
    long PodcastPlays,
    long ArticleViews,
    long BookReads,
    long RadioListeners,
    long CreatorCount,
    long Dau,
    long Wau,
    long Mau
);

public record PlaybackProgressUpdateRequest(
    Guid MediaId,
    ContentType ContentType,
    Guid ContentId,
    int PositionSeconds,
    int DurationSeconds,
    double PlaybackSpeed = 1.0,
    bool Completed = false
);

public record ShareContentRequest(
    string? TargetPlatform = null
);

public record ShareContentResultDto(
    Guid ContentId,
    ContentType ContentType,
    long TotalShares
);
