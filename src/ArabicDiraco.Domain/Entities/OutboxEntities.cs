using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

/// <summary>
/// One platform event, written in the same database transaction as the change it describes (transactional outbox).
/// What happened (type, version, payload, time, source) never changes after it is written; only the delivery state does.
/// </summary>
public class OutboxMessage : BaseEntity
{
    public string Type { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    public DateTime? ProcessedAtUtc { get; set; }
    public int Attempts { get; set; } = 0;
    public int MaxAttempts { get; set; } = 5;
    public string? Error { get; set; }
    public JobPriority Priority { get; set; } = JobPriority.NORMAL;
    public DateTime? NextRetryAtUtc { get; set; }

    /// <summary>Public id of the event (<c>evt_…</c>), also sent to consumers as their idempotency key.</summary>
    public string EventId { get; set; } = string.Empty;
    /// <summary>Schema version of <see cref="Type"/> the payload follows.</summary>
    public int Version { get; set; } = 1;
    /// <summary>The module that published it, such as <c>ledger</c>.</summary>
    public string Source { get; set; } = string.Empty;
    /// <summary>Ties events of one business action together (for example an approval and what it ran).</summary>
    public string? CorrelationId { get; set; }
    /// <summary>The person who caused it, if any.</summary>
    public Guid? ActorUserId { get; set; }
    /// <summary>Publishing twice with the same type and key keeps the first event.</summary>
    public string? IdempotencyKey { get; set; }
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
    /// <summary>pending, delivered, dead_letter or no_consumers.</summary>
    public string Status { get; set; } = "pending";
    public string? LockedBy { get; set; }
    public DateTime? LockedUntilUtc { get; set; }
    /// <summary>Concurrency token: a worker claims an event by changing it, so two workers never claim the same event.</summary>
    public int LockVersion { get; set; }
    public DateTime? DeadLetteredAtUtc { get; set; }

    public ICollection<OutboxDelivery> Deliveries { get; set; } = new List<OutboxDelivery>();
}

/// <summary>The delivery of one event to one consumer. At most one per event and consumer, so a consumer succeeds once.</summary>
public class OutboxDelivery : BaseEntity
{
    public Guid OutboxMessageId { get; set; }
    public OutboxMessage? OutboxMessage { get; set; }
    public string Consumer { get; set; } = string.Empty;
    /// <summary>pending, succeeded or dead_letter.</summary>
    public string Status { get; set; } = "pending";
    public int Attempts { get; set; }
    public int MaxAttempts { get; set; } = 8;
    public string? LastError { get; set; }
    public DateTime? LastAttemptAtUtc { get; set; }
    public DateTime? NextAttemptAtUtc { get; set; }
    public DateTime? SucceededAtUtc { get; set; }
    public DateTime? DeadLetteredAtUtc { get; set; }
    public int ReplayCount { get; set; }
    public long? LastDurationMs { get; set; }
}

public class AbuseEvent : BaseEntity
{
    public Guid? UserId { get; set; }
    public AbuseEventType EventType { get; set; }
    public string Severity { get; set; } = "Medium";
    public string? DetailsJson { get; set; }
    public string? IpAddress { get; set; }
    public bool IsReviewed { get; set; } = false;
    public string? ReviewNotes { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
}
