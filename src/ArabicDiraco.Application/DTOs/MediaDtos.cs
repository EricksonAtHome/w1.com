using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

public record MediaUploadResponse(
    Guid Id,
    string Status,
    string MediaType
);

public record MediaStatusDto(
    Guid Id,
    string Status,
    int Progress,
    string MediaType,
    long FileSize,
    double? Duration,
    string? ProcessingError
);

public record MediaItemDto(
    Guid Id,
    Guid OwnerId,
    string FileName,
    string OriginalFileName,
    string ContentType,
    long FileSize,
    double? Duration,
    int? Width,
    int? Height,
    string MediaType,
    string Status,
    int Progress,
    string Visibility,
    string? StreamingUrl,
    string? ThumbnailUrl,
    DateTime CreatedAt
);

public record RecordPlayRequest(
    double DurationPlayed,
    bool Completed,
    string? PlaybackMilestone,
    string? SessionId
);

public record MediaPlaybackAnalyticsDto(
    long TotalPlays,
    long UniqueListeners,
    double CompletionRate,
    double TotalListeningHours
);
