using ArabicDiraco.Domain.Common;

namespace ArabicDiraco.Domain.Entities;

public class RadioStation : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ArtworkUrl { get; set; }
    public string StreamUrl { get; set; } = string.Empty; // External direct stream URL (e.g. Icecast/Shoutcast/HLS)
    public string? WebsiteUrl { get; set; }

    public string? Genre { get; set; }
    public string? Country { get; set; }
    public string? Language { get; set; } = "en";

    public bool IsActive { get; set; } = true;
    public bool IsLive { get; set; } = true;

    public string? CurrentProgramTitle { get; set; }
    public string? CurrentProgramDescription { get; set; }
    public string? CurrentTrackTitle { get; set; }
    public string? CurrentArtistName { get; set; }

    public int ListenersCount { get; set; }

    public ICollection<RadioScheduleItem> ScheduleItems { get; set; } = new List<RadioScheduleItem>();
}

public class RadioScheduleItem : BaseEntity
{
    public Guid StationId { get; set; }
    public RadioStation Station { get; set; } = null!;

    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }

    public string ShowTitle { get; set; } = string.Empty;
    public string? ShowDescription { get; set; }
    public string? HostName { get; set; }
}
