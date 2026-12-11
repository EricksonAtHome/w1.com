using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

// Resumable upload DTOs
public record InitResumableUploadRequest(
    string FileName,
    string ContentType,
    long FileSizeBytes,
    MediaType? MediaType = null
);

public record ResumableUploadResponse(
    Guid UploadId,
    long ChunkSizeBytes,
    int TotalChunks,
    string Status,
    DateTime ExpiresAtUtc
);

public record CompleteResumableUploadRequest(
    List<PartCompletionDto>? Parts = null
);

public record PartCompletionDto(
    int PartNumber,
    string ETag
);

public record ResumableUploadPartDto(
    Guid UploadId,
    int PartNumber,
    long PartSizeBytes,
    string? ETag,
    DateTime UploadedAtUtc
);

// Streaming & detail DTOs
public record StreamingInfoDto(
    string Protocol,
    string ManifestUrl,
    List<int> AvailableQualities
);

public record MediaVersionDto(
    int VersionNumber,
    string StorageKey,
    string? StreamingStorageKey,
    long FileSize,
    double? Duration,
    int? BitrateKbps,
    string Status,
    bool IsActive,
    DateTime CreatedAtUtc
);

public record MediaDetailResponse(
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
    int ProcessingProgress,
    string Visibility,
    StreamingInfoDto? Streaming,
    string? ArtworkUrl,
    int CurrentVersionNumber,
    List<MediaVersionDto> Versions,
    DateTime CreatedAtUtc
);

public record ReplaceMediaRequest(
    string? Notes = null
);

// Storage & Quota DTOs
public record CreatorStorageDto(
    long UsedBytes,
    long LimitBytes,
    long RemainingBytes
);

public record AdminStorageAnalyticsDto(
    long TotalStorageBytes,
    long OriginalStorageBytes,
    long ProcessedStorageBytes,
    int TotalMediaFiles,
    int FailedJobsCount,
    int QueuedJobsCount,
    Dictionary<string, long> StorageByMediaType
);

// Admin Media DTOs
public record AdminJobDto(
    Guid Id,
    string JobType,
    string Status,
    int Attempts,
    int MaxAttempts,
    int Progress,
    string? ErrorCode,
    string? ErrorMessage,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    DateTime CreatedAtUtc
);

public record AdminMediaItemDto(
    Guid Id,
    Guid OwnerId,
    string OwnerUsername,
    string FileName,
    string OriginalFileName,
    string ContentType,
    long FileSize,
    double? Duration,
    string MediaType,
    string Status,
    int CurrentVersionNumber,
    string Visibility,
    DateTime CreatedAtUtc,
    List<AdminJobDto> RecentJobs
);

public record AdminMediaDetailDto(
    Guid Id,
    Guid OwnerId,
    string OwnerUsername,
    string FileName,
    string OriginalFileName,
    string ContentType,
    long FileSize,
    double? Duration,
    string MediaType,
    string Status,
    int ProcessingProgress,
    string? ProcessingError,
    string StorageKey,
    string? StreamingStorageKey,
    string Visibility,
    int CurrentVersionNumber,
    StreamingInfoDto? Streaming,
    List<MediaVersionDto> Versions,
    List<AdminJobDto> Jobs,
    DateTime CreatedAtUtc
);
