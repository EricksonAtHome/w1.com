using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class UserPreference : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public string Language { get; set; } = "en";
    public string Country { get; set; } = "US";
    public string ThemePreference { get; set; } = "system";
    public bool ExplicitContentAllowed { get; set; }
    public bool AutoplayEnabled { get; set; } = true;
    public bool EmailNotificationsEnabled { get; set; } = true;
    public bool PushNotificationsEnabled { get; set; } = true;
    public bool PersonalizedRecommendationsEnabled { get; set; } = true;
}

public class UserInterest : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    public double Weight { get; set; } = 1.0;
}

public class UserNotificationPreference : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public bool PushEnabled { get; set; } = true;
    public bool EmailEnabled { get; set; } = true;
    public bool CreatorUpdates { get; set; } = true;
    public bool PodcastUpdates { get; set; } = true;
    public bool BreakingNews { get; set; } = true;
    public bool Recommendations { get; set; } = true;
}

public class RecommendationEvent : BaseEntity
{
    public Guid? UserId { get; set; }
    public User? User { get; set; }

    public ContentType ContentType { get; set; }
    public Guid ContentId { get; set; }
    public RecommendationEventType EventType { get; set; }
    public string? MetadataJson { get; set; }
}

public class PlaybackSession : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid MediaId { get; set; }
    public Media? Media { get; set; }

    public ContentType ContentType { get; set; }
    public Guid ContentId { get; set; }

    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastSeenAtUtc { get; set; } = DateTime.UtcNow;

    public int PositionSeconds { get; set; }
    public int DurationSeconds { get; set; }
    public double PlaybackSpeed { get; set; } = 1.0;
    public bool Completed { get; set; }
    public bool IsActive { get; set; } = true;
}

public class UserDevice : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public string DeviceId { get; set; } = string.Empty;
    public DeviceType DeviceType { get; set; } = DeviceType.Web;
    public string Platform { get; set; } = string.Empty;
    public string AppVersion { get; set; } = "1.0.0";
    public string? PushToken { get; set; }
    public DateTime LastActiveAtUtc { get; set; } = DateTime.UtcNow;
}
