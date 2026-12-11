using ArabicDiraco.Domain.Common;

namespace ArabicDiraco.Domain.Entities;

public class MediaPlayEvent : BaseEntity
{
    public Guid MediaId { get; set; }
    public Media Media { get; set; } = null!;

    public Guid? UserId { get; set; }
    public User? User { get; set; }

    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public double DurationPlayedSeconds { get; set; }
    public bool Completed { get; set; }
    public string PlaybackMilestone { get; set; } = "Start"; // Start, 25%, 50%, 75%, Completed
    public string? SessionId { get; set; }
}
