using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class MediaProcessingJob : BaseEntity
{
    public Guid MediaId { get; set; }
    public Media Media { get; set; } = null!;

    public JobType JobType { get; set; } = JobType.AUDIO_HLS;
    public JobStatus Status { get; set; } = JobStatus.QUEUED;

    public int Attempts { get; set; } = 0;
    public int MaxAttempts { get; set; } = 3;
    public int Progress { get; set; } = 0; // 0 - 100

    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }

    public string? LockedBy { get; set; }
    public DateTime? LockedAtUtc { get; set; }

    public JobPriority Priority { get; set; } = JobPriority.NORMAL;
    public DateTime? NextRetryAtUtc { get; set; }
    public DateTime? LastHeartbeatAtUtc { get; set; }

    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}
