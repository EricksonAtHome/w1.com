namespace ArabicDiraco.Application.DTOs;

public record RadioStationDto(
    Guid Id,
    string Name,
    string Slug,
    string? Description,
    string? ArtworkUrl,
    string StreamUrl,
    string? WebsiteUrl,
    string? Genre,
    string? Country,
    string? Language,
    bool IsActive,
    bool IsLive,
    string? CurrentProgramTitle,
    string? CurrentProgramDescription,
    string? CurrentTrackTitle,
    string? CurrentArtistName,
    int ListenersCount,
    DateTime CreatedAtUtc
)
{
    public string? LogoUrl => ArtworkUrl;
}

public record CreateRadioStationRequest(
    string Name,
    string? Description,
    string? ArtworkUrl,
    string StreamUrl,
    string? WebsiteUrl,
    string? Genre,
    string? Country,
    string? Language
);

public record UpdateRadioStationRequest(
    string Name,
    string? Description,
    string? ArtworkUrl,
    string StreamUrl,
    string? WebsiteUrl,
    string? Genre,
    string? Country,
    string? Language,
    bool IsActive,
    bool IsLive
);

public record UpdateNowPlayingRequest(
    string? CurrentProgramTitle,
    string? CurrentProgramDescription,
    string? CurrentTrackTitle,
    string? CurrentArtistName,
    int? ListenersCount
);

public record NowPlayingDto(
    string? CurrentProgramTitle,
    string? CurrentProgramDescription,
    string? CurrentTrackTitle,
    string? CurrentArtistName,
    int ListenersCount
);

public record RadioScheduleItemDto(
    Guid Id,
    Guid StationId,
    DayOfWeek DayOfWeek,
    TimeSpan StartTime,
    TimeSpan EndTime,
    string ShowTitle,
    string? ShowDescription,
    string? HostName
);

public record CreateScheduleItemRequest(
    DayOfWeek DayOfWeek,
    TimeSpan StartTime,
    TimeSpan EndTime,
    string ShowTitle,
    string? ShowDescription,
    string? HostName
);
