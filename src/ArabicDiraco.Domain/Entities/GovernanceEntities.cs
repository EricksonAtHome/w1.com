using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class Notification : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public NotificationType Type { get; set; }
    public ContentType? TargetContentType { get; set; }
    public Guid? TargetContentId { get; set; }

    public bool IsRead { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}

public class ContentReport : BaseEntity
{
    public Guid ReporterId { get; set; }
    public User Reporter { get; set; } = null!;

    public ContentType ContentType { get; set; }
    public Guid ContentId { get; set; }

    public ReportReason Reason { get; set; }
    public string Description { get; set; } = string.Empty;
    public ModerationStatus Status { get; set; } = ModerationStatus.Pending;

    public Guid? AssignedModeratorId { get; set; }
    public User? AssignedModerator { get; set; }
    public string? ModeratorNotes { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
}

public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public string? UserEmail { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string? DetailsJson { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;

    // Platform additions (all optional, so rows written by older code stay valid).

    /// <summary>user, ai, automation or system. Empty on older rows: read as user when <see cref="UserId"/> is set, else system.</summary>
    public string? ActorType { get; set; }
    /// <summary>The agent or workflow that acted, when <see cref="ActorType"/> is ai or automation.</summary>
    public string? ActorId { get; set; }
    /// <summary>The person an AI agent or automation acted for.</summary>
    public Guid? OnBehalfOfUserId { get; set; }
    /// <summary>success (default), denied or failed.</summary>
    public string? Outcome { get; set; }
    /// <summary>Previous value, as JSON, where it is useful and not secret.</summary>
    public string? BeforeJson { get; set; }
    /// <summary>New value, as JSON, where it is useful and not secret.</summary>
    public string? AfterJson { get; set; }
    /// <summary>The approval request this action carried out, if any.</summary>
    public Guid? ApprovalId { get; set; }
}

/// <summary>
/// One link of the tamper-evident audit chain. Each audit row gets exactly one entry, in order; the hash covers the
/// row's content and the previous entry's hash. Entries are append-only (enforced by the database).
/// </summary>
public class AuditChainEntry
{
    public long Sequence { get; set; }
    public Guid AuditLogId { get; set; }
    public string PreviousHash { get; set; } = string.Empty;
    public string Hash { get; set; } = string.Empty;
    /// <summary>Which key sealed the entry: <c>sha256</c> (no key configured) or <c>hmac:&lt;key fingerprint&gt;</c>.</summary>
    public string KeyId { get; set; } = string.Empty;
    public DateTime SealedAtUtc { get; set; } = DateTime.UtcNow;
}

public class AnalyticsEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public AnalyticsEventType EventType { get; set; }
    public ContentType ContentType { get; set; }
    public Guid ContentId { get; set; }
    public int DurationSeconds { get; set; }
    public string? SessionId { get; set; }
    public string? MetadataJson { get; set; }
    public string? Referrer { get; set; }
    public string? IpHash { get; set; }
    public string? UserAgent { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}

