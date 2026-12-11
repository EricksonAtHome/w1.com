using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Services;

public class RadioService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;

    public RadioService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IAuditService auditService)
    {
        _db = db;
        _currentUser = currentUser;
        _auditService = auditService;
    }

    public async Task<List<RadioStationDto>> GetStationsAsync(string? genre, string? country, CancellationToken ct = default)
    {
        var query = _db.RadioStations.Where(s => s.IsActive).AsNoTracking();

        if (!string.IsNullOrWhiteSpace(genre))
            query = query.Where(s => s.Genre == genre);

        if (!string.IsNullOrWhiteSpace(country))
            query = query.Where(s => s.Country == country);

        return await query
            .OrderByDescending(s => s.ListenersCount)
            .Select(s => MapToDto(s))
            .ToListAsync(ct);
    }

    public async Task<Result<RadioStationDto>> GetStationByIdAsync(Guid stationId, CancellationToken ct = default)
    {
        var station = await _db.RadioStations.FindAsync([stationId], ct);
        if (station == null)
            return Result<RadioStationDto>.Failure("Radio station not found.");

        return Result<RadioStationDto>.Success(MapToDto(station));
    }

    public async Task<Result<NowPlayingDto>> GetNowPlayingAsync(Guid stationId, CancellationToken ct = default)
    {
        var station = await _db.RadioStations.FindAsync([stationId], ct);
        if (station == null)
            return Result<NowPlayingDto>.Failure("Radio station not found.");

        return Result<NowPlayingDto>.Success(new NowPlayingDto(
            station.CurrentProgramTitle,
            station.CurrentProgramDescription,
            station.CurrentTrackTitle,
            station.CurrentArtistName,
            station.ListenersCount
        ));
    }

    public async Task<List<RadioScheduleItemDto>> GetScheduleAsync(Guid stationId, DayOfWeek? dayOfWeek, CancellationToken ct = default)
    {
        var query = _db.RadioScheduleItems.Where(s => s.StationId == stationId).AsNoTracking();

        if (dayOfWeek.HasValue)
            query = query.Where(s => s.DayOfWeek == dayOfWeek.Value);

        return await query
            .OrderBy(s => s.DayOfWeek)
            .ThenBy(s => s.StartTime)
            .Select(s => new RadioScheduleItemDto(
                s.Id,
                s.StationId,
                s.DayOfWeek,
                s.StartTime,
                s.EndTime,
                s.ShowTitle,
                s.ShowDescription,
                s.HostName
            ))
            .ToListAsync(ct);
    }

    public async Task<Result<RadioStationDto>> CreateStationAsync(CreateRadioStationRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(UserRole.Admin) && !_currentUser.IsInRole(UserRole.SuperAdmin))
            return Result<RadioStationDto>.Failure("Only administrators can create radio stations.");

        var slug = GenerateSlug(request.Name);
        var station = new RadioStation
        {
            Name = request.Name.Trim(),
            Slug = slug,
            Description = request.Description?.Trim(),
            ArtworkUrl = request.ArtworkUrl,
            StreamUrl = request.StreamUrl.Trim(),
            WebsiteUrl = request.WebsiteUrl,
            Genre = request.Genre,
            Country = request.Country,
            Language = request.Language ?? "en",
            IsActive = true,
            IsLive = true
        };

        _db.RadioStations.Add(station);
        await _db.SaveChangesAsync(ct);

        await _auditService.LogAsync("RadioStationCreated", nameof(RadioStation), station.Id.ToString(), new { station.Name }, ct);
        return Result<RadioStationDto>.Success(MapToDto(station));
    }

    public async Task<Result<RadioStationDto>> UpdateStationAsync(Guid stationId, UpdateRadioStationRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(UserRole.Admin) && !_currentUser.IsInRole(UserRole.SuperAdmin))
            return Result<RadioStationDto>.Failure("Only administrators can update radio stations.");

        var station = await _db.RadioStations.FindAsync([stationId], ct);
        if (station == null)
            return Result<RadioStationDto>.Failure("Radio station not found.");

        station.Name = request.Name.Trim();
        station.Description = request.Description?.Trim();
        station.ArtworkUrl = request.ArtworkUrl;
        station.StreamUrl = request.StreamUrl.Trim();
        station.WebsiteUrl = request.WebsiteUrl;
        station.Genre = request.Genre;
        station.Country = request.Country;
        station.Language = request.Language ?? "en";
        station.IsActive = request.IsActive;
        station.IsLive = request.IsLive;
        station.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("RadioStationUpdated", nameof(RadioStation), station.Id.ToString(), new { station.Name }, ct);
        return Result<RadioStationDto>.Success(MapToDto(station));
    }

    public async Task<Result> DeleteStationAsync(Guid stationId, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(UserRole.Admin) && !_currentUser.IsInRole(UserRole.SuperAdmin))
            return Result.Failure("Only administrators can delete radio stations.");

        var station = await _db.RadioStations.FindAsync([stationId], ct);
        if (station == null)
            return Result.Failure("Radio station not found.");

        station.IsDeleted = true;
        station.DeletedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("RadioStationDeleted", nameof(RadioStation), station.Id.ToString(), null, ct);
        return Result.Success();
    }

    public async Task<Result<RadioStationDto>> UpdateNowPlayingAsync(Guid stationId, UpdateNowPlayingRequest request, CancellationToken ct = default)
    {
        var station = await _db.RadioStations.FindAsync([stationId], ct);
        if (station == null)
            return Result<RadioStationDto>.Failure("Radio station not found.");

        if (request.CurrentProgramTitle != null) station.CurrentProgramTitle = request.CurrentProgramTitle;
        if (request.CurrentProgramDescription != null) station.CurrentProgramDescription = request.CurrentProgramDescription;
        if (request.CurrentTrackTitle != null) station.CurrentTrackTitle = request.CurrentTrackTitle;
        if (request.CurrentArtistName != null) station.CurrentArtistName = request.CurrentArtistName;
        if (request.ListenersCount.HasValue) station.ListenersCount = request.ListenersCount.Value;
        station.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return Result<RadioStationDto>.Success(MapToDto(station));
    }

    public async Task<Result<RadioScheduleItemDto>> AddScheduleItemAsync(Guid stationId, CreateScheduleItemRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(UserRole.Admin) && !_currentUser.IsInRole(UserRole.SuperAdmin))
            return Result<RadioScheduleItemDto>.Failure("Only administrators can manage radio schedules.");

        var station = await _db.RadioStations.FindAsync([stationId], ct);
        if (station == null)
            return Result<RadioScheduleItemDto>.Failure("Radio station not found.");

        var item = new RadioScheduleItem
        {
            StationId = stationId,
            DayOfWeek = request.DayOfWeek,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            ShowTitle = request.ShowTitle.Trim(),
            ShowDescription = request.ShowDescription?.Trim(),
            HostName = request.HostName?.Trim()
        };

        _db.RadioScheduleItems.Add(item);
        await _db.SaveChangesAsync(ct);

        return Result<RadioScheduleItemDto>.Success(new RadioScheduleItemDto(
            item.Id, item.StationId, item.DayOfWeek, item.StartTime, item.EndTime, item.ShowTitle, item.ShowDescription, item.HostName
        ));
    }

    private static string GenerateSlug(string text)
    {
        var clean = text.ToLowerInvariant().Trim();
        var chars = clean.Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-').ToArray();
        var str = new string(chars).Replace(' ', '-');
        return string.IsNullOrWhiteSpace(str) ? Guid.NewGuid().ToString("N")[..8] : str;
    }

    public static RadioStationDto MapToDto(RadioStation s) => new(
        s.Id,
        s.Name,
        s.Slug,
        s.Description,
        s.ArtworkUrl,
        s.StreamUrl,
        s.WebsiteUrl,
        s.Genre,
        s.Country,
        s.Language,
        s.IsActive,
        s.IsLive,
        s.CurrentProgramTitle,
        s.CurrentProgramDescription,
        s.CurrentTrackTitle,
        s.CurrentArtistName,
        s.ListenersCount,
        s.CreatedAtUtc
    );
}
