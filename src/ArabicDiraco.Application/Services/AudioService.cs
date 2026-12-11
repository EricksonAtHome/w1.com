using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Services;

public class AudioService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IStorageService _storageService;
    private readonly IAuditService _auditService;
    private readonly INotificationService _notificationService;

    public AudioService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IStorageService storageService,
        IAuditService auditService,
        INotificationService notificationService)
    {
        _db = db;
        _currentUser = currentUser;
        _storageService = storageService;
        _auditService = auditService;
        _notificationService = notificationService;
    }

    public async Task<PagedList<AudioTrackDto>> GetTracksAsync(string? genre, AudioType? audioType, string? searchQuery, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        var query = _db.AudioTracks
            .Include(t => t.Creator)
            .Where(t => t.Visibility == Visibility.Public && t.Status == ContentPublishStatus.Published)
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(genre))
            query = query.Where(t => t.Genre == genre);

        if (audioType.HasValue)
            query = query.Where(t => t.AudioType == audioType.Value);

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            var s = searchQuery.Trim().ToLowerInvariant();
            query = query.Where(t => t.Title.ToLower().Contains(s) || (t.Description != null && t.Description.ToLower().Contains(s)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(t => t.PlayCount)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => MapToDto(t))
            .ToListAsync(ct);

        return new PagedList<AudioTrackDto>(items, total, page, pageSize);
    }

    public async Task<Result<AudioTrackDto>> GetTrackByIdAsync(Guid trackId, bool trackPlay = false, CancellationToken ct = default)
    {
        var track = await _db.AudioTracks
            .Include(t => t.Creator)
            .FirstOrDefaultAsync(t => t.Id == trackId, ct);

        if (track == null)
            return Result<AudioTrackDto>.Failure("Audio track not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == track.CreatorId;
        bool isStaff = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin) || _currentUser.IsInRole(UserRole.Moderator);

        if (track.Visibility == Visibility.Private && !isOwner && !isStaff)
            return Result<AudioTrackDto>.Failure("This track is private.");

        if (trackPlay)
        {
            track.PlayCount++;
            await _db.SaveChangesAsync(ct);
        }

        return Result<AudioTrackDto>.Success(MapToDto(track));
    }

    public async Task<Result<AudioTrackDto>> CreateTrackAsync(CreateAudioTrackRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<AudioTrackDto>.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var slug = GenerateSlug(request.Title);
        if (await _db.AudioTracks.AnyAsync(t => t.Slug == slug, ct))
            slug += $"-{Guid.NewGuid().ToString("N")[..6]}";

        var effectiveMediaId = request.MediaId ?? request.AudioMediaId;
        string audioUrl = request.AudioFileUrl;
        int duration = request.DurationSeconds;

        if (effectiveMediaId.HasValue)
        {
            var media = await _db.Media.FirstOrDefaultAsync(m => m.Id == effectiveMediaId.Value, ct);
            if (media != null)
            {
                if (request.Status == ContentPublishStatus.Published && media.Status != MediaStatus.Ready)
                {
                    return Result<AudioTrackDto>.Failure("Cannot publish audio track before media processing is complete (media must be in READY status).");
                }

                if (string.IsNullOrWhiteSpace(audioUrl))
                    audioUrl = $"/api/v1/media/{media.Id}/stream";

                if (duration == 0 && media.Duration.HasValue)
                    duration = (int)media.Duration.Value;
            }
        }

        var track = new AudioTrack
        {
            Title = request.Title.Trim(),
            Slug = slug,
            Description = request.Description?.Trim(),
            ArtworkUrl = request.ArtworkUrl,
            CreatorId = userId,
            MediaId = effectiveMediaId,
            ArtworkMediaId = request.ArtworkMediaId,
            AudioFileUrl = audioUrl,
            StreamingUrl = request.StreamingUrl ?? audioUrl,
            DurationSeconds = duration,
            Genre = request.Genre,
            TagsJson = request.Tags != null ? JsonSerializer.Serialize(request.Tags) : null,
            AudioType = request.AudioType,
            Visibility = request.Visibility,
            Status = request.Status,
            PublishedAt = request.Status == ContentPublishStatus.Published ? DateTime.UtcNow : null,
            WaveformDataJson = request.WaveformDataJson
        };

        _db.AudioTracks.Add(track);
        await _db.SaveChangesAsync(ct);

        // Update creator play stats
        var profile = await _db.CreatorProfiles.FirstOrDefaultAsync(cp => cp.UserId == userId, ct);
        if (profile != null)
        {
            await _db.SaveChangesAsync(ct);
        }

        await _auditService.LogAsync("AudioTrackCreated", nameof(AudioTrack), track.Id.ToString(), new { track.Title }, ct);
        return await GetTrackByIdAsync(track.Id, trackPlay: false, ct);
    }

    public async Task<Result<AudioTrackDto>> UpdateTrackAsync(Guid trackId, UpdateAudioTrackRequest request, CancellationToken ct = default)
    {
        var track = await _db.AudioTracks.FindAsync([trackId], ct);
        if (track == null)
            return Result<AudioTrackDto>.Failure("Track not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == track.CreatorId;
        bool isStaff = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);

        if (!isOwner && !isStaff)
            return Result<AudioTrackDto>.Failure("Unauthorized to modify this track.");

        if (request.MediaId.HasValue)
        {
            var media = await _db.Media.FirstOrDefaultAsync(m => m.Id == request.MediaId.Value, ct);
            if (media != null && request.Status == ContentPublishStatus.Published && media.Status != MediaStatus.Ready)
            {
                return Result<AudioTrackDto>.Failure("Cannot publish audio track before media processing is complete.");
            }
            track.MediaId = request.MediaId;
        }

        if (request.ArtworkMediaId.HasValue)
            track.ArtworkMediaId = request.ArtworkMediaId;

        if (request.Status.HasValue)
            track.Status = request.Status.Value;

        track.Title = request.Title.Trim();
        track.Description = request.Description?.Trim();
        track.ArtworkUrl = request.ArtworkUrl;
        track.Genre = request.Genre;
        track.TagsJson = request.Tags != null ? JsonSerializer.Serialize(request.Tags) : null;
        track.AudioType = request.AudioType;
        track.Visibility = request.Visibility;
        track.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("AudioTrackUpdated", nameof(AudioTrack), track.Id.ToString(), null, ct);

        return await GetTrackByIdAsync(track.Id, trackPlay: false, ct);
    }

    public async Task<Result<bool>> DeleteTrackAsync(Guid trackId, CancellationToken ct = default)
    {
        var track = await _db.AudioTracks.FindAsync([trackId], ct);
        if (track == null)
            return Result<bool>.Failure("Track not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == track.CreatorId;
        bool isStaff = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);

        if (!isOwner && !isStaff)
            return Result<bool>.Failure("Unauthorized to delete this track.");

        _db.AudioTracks.Remove(track);
        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("AudioTrackDeleted", nameof(AudioTrack), track.Id.ToString(), null, ct);

        return Result<bool>.Success(true);
    }

    public string GenerateSecureStreamUrl(Guid trackId, string storageKey)
    {
        var token = _storageService.GenerateSecureMediaToken(storageKey, TimeSpan.FromHours(4));
        return $"/api/v1/audio/{trackId}/stream?token={token}";
    }

    private static string GenerateSlug(string text)
    {
        var clean = text.ToLowerInvariant().Trim();
        var chars = clean.Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-').ToArray();
        var str = new string(chars).Replace(' ', '-');
        while (str.Contains("--"))
            str = str.Replace("--", "-");
        return string.IsNullOrWhiteSpace(str) ? Guid.NewGuid().ToString("N")[..8] : str;
    }

    public static AudioTrackDto MapToDto(AudioTrack t)
    {
        List<string> tags = new();
        if (!string.IsNullOrWhiteSpace(t.TagsJson))
        {
            try { tags = JsonSerializer.Deserialize<List<string>>(t.TagsJson) ?? new(); }
            catch { }
        }

        return new AudioTrackDto(
            t.Id,
            t.Title,
            t.Slug,
            t.Description,
            t.ArtworkUrl,
            t.CreatorId,
            t.Creator?.DisplayName ?? "Creator",
            t.AudioFileUrl,
            t.StreamingUrl,
            t.DurationSeconds,
            t.Genre,
            tags,
            t.AudioType,
            t.Visibility,
            t.Status,
            t.WaveformDataJson,
            t.PlayCount,
            t.LikeCount,
            t.CommentCount,
            t.CreatedAtUtc,
            t.MediaId,
            t.ArtworkMediaId,
            t.PublishedAt
        );
    }
}
