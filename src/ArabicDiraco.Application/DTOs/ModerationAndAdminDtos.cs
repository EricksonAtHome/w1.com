using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

public record ContentReportDto(
    Guid Id,
    Guid ReporterId,
    string ReporterName,
    ContentType ContentType,
    Guid ContentId,
    ReportReason Reason,
    string Description,
    ModerationStatus Status,
    Guid? AssignedModeratorId,
    string? ModeratorNotes,
    DateTime? ResolvedAtUtc,
    DateTime CreatedAtUtc
);

public record CreateReportRequest(
    ContentType ContentType,
    Guid ContentId,
    ReportReason Reason,
    string Description
);

public record ResolveReportRequest(
    ModerationStatus Status,
    string? ModeratorNotes,
    bool TakeDownContent = false,
    bool SuspendUser = false
);

public record UserModerationRequest(
    UserStatus Status,
    string Reason
);

public record AuditLogDto(
    Guid Id,
    Guid? UserId,
    string? UserEmail,
    string Action,
    string EntityName,
    string? EntityId,
    string? DetailsJson,
    string? IpAddress,
    DateTime TimestampUtc
);

public record PlatformStatsDto(
    long TotalUsers,
    long TotalCreators,
    long TotalArticles,
    long TotalPodcasts,
    long TotalTracks,
    long TotalBooks,
    long TotalRadioStations,
    long PendingReportsCount
);
