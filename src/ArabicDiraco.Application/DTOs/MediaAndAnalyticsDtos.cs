using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

public record MediaUploadDto(
    Guid Id,
    Guid UserId,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes,
    MediaType MediaType,
    ProcessingStatus Status,
    string? PublicUrl,
    string? StreamingUrl,
    string? ThumbnailUrl,
    int? DurationSeconds,
    int? Width,
    int? Height,
    string? ErrorMessage,
    DateTime CreatedAtUtc
);

public record NotificationDto(
    Guid Id,
    string Title,
    string Message,
    NotificationType Type,
    ContentType? TargetContentType,
    Guid? TargetContentId,
    bool IsRead,
    DateTime CreatedAtUtc
);

public record RecordAnalyticsEventRequest(
    AnalyticsEventType EventType,
    ContentType ContentType,
    Guid ContentId,
    int DurationSeconds,
    string? Referrer
);

public record CreatorAnalyticsDto(
    Guid CreatorId,
    long TotalPlays,
    long TotalViews,
    long TotalLikes,
    int TotalFollowers,
    List<TopContentMetricDto> TopContent
);

public record TopContentMetricDto(
    Guid Id,
    string Title,
    ContentType Type,
    long MetricValue
);
