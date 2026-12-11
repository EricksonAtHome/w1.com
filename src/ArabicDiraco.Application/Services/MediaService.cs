using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Services;

public class MediaService
{
    private readonly IApplicationDbContext _db;
    private readonly IStorageService _storageService;
    private readonly IMediaProcessingQueue _queue;
    private readonly IUploadLimitService _limitService;
    private readonly IMediaModerationService _moderationService;
    private readonly ILogger<MediaService> _logger;

    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase) { ".mp3", ".wav", ".m4a", ".aac", ".flac", ".ogg" };
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
    private static readonly HashSet<string> BookExtensions = new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".epub" };
    private static readonly HashSet<string> DocumentExtensions = new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".doc", ".docx", ".txt" };
    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mov", ".mkv", ".webm" };

    private readonly IUploadValidationService? _uploadValidationService;
    private readonly IStorageQuotaService? _quotaService;
    private readonly IMediaProcessingJobService? _jobService;
    private readonly ICdnService? _cdnService;

    public MediaService(
        IApplicationDbContext db,
        IStorageService storageService,
        IMediaProcessingQueue queue,
        IUploadLimitService limitService,
        IMediaModerationService moderationService,
        ILogger<MediaService> logger,
        IUploadValidationService? uploadValidationService = null,
        IStorageQuotaService? quotaService = null,
        IMediaProcessingJobService? jobService = null,
        ICdnService? cdnService = null)
    {
        _db = db;
        _storageService = storageService;
        _queue = queue;
        _limitService = limitService;
        _moderationService = moderationService;
        _logger = logger;
        _uploadValidationService = uploadValidationService;
        _quotaService = quotaService;
        _jobService = jobService;
        _cdnService = cdnService;
    }

    public async Task<Result<MediaUploadResponse>> UploadMediaAsync(
        Stream stream,
        string fileName,
        string contentType,
        Guid ownerId,
        UserRole ownerRole,
        CancellationToken ct = default)
    {
        if (stream == null || stream.Length == 0)
            return Result<MediaUploadResponse>.Failure("No file content provided.");

        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(ext))
            return Result<MediaUploadResponse>.Failure("File must have a valid extension.");

        var mediaType = ResolveMediaType(ext, contentType);

        // Check role-based upload limits
        var maxSizeBytes = _limitService.GetMaxUploadSizeBytes(ownerRole, mediaType);
        if (stream.Length > maxSizeBytes)
        {
            var maxMb = maxSizeBytes / (1024 * 1024);
            return Result<MediaUploadResponse>.Failure($"File exceeds maximum allowed upload limit of {maxMb}MB for your account tier.");
        }

        // Check storage quota
        if (_quotaService != null)
        {
            var hasQuota = await _quotaService.HasAvailableQuotaAsync(ownerId, stream.Length, ct);
            if (!hasQuota)
            {
                return Result<MediaUploadResponse>.Failure("Upload exceeds your account storage quota.");
            }
        }

        // Validate magic bytes / file signatures
        if (_uploadValidationService != null)
        {
            var validation = await _uploadValidationService.ValidateFileAsync(stream, fileName, contentType, mediaType, ct);
            if (!validation.IsValid)
            {
                return Result<MediaUploadResponse>.Failure(validation.ErrorMessage ?? "Invalid file signature.");
            }
        }

        // Run moderation rules
        var (isAllowed, reason) = await _moderationService.ValidateContentAsync(stream, fileName, contentType, ct);
        if (!isAllowed)
        {
            _logger.LogWarning("Upload blocked by moderation for user {UserId}: {Reason}", ownerId, reason);
            return Result<MediaUploadResponse>.Failure(reason ?? "Upload failed moderation check.");
        }

        // Generate secure storage key (not original filename)
        var secureFileName = $"{Guid.NewGuid():N}{ext}";
        var mediaId = Guid.NewGuid();
        var storageKey = $"media/{mediaId}/original/{secureFileName}";

        _logger.LogInformation("Upload started for user {UserId}: {FileName} ({Length} bytes) -> {StorageKey}", ownerId, fileName, stream.Length, storageKey);

        stream.Position = 0;
        await _storageService.UploadAsync(stream, storageKey, contentType, ct);

        var media = new Media
        {
            Id = mediaId,
            OwnerId = ownerId,
            FileName = secureFileName,
            OriginalFileName = Path.GetFileName(fileName),
            StorageKey = storageKey,
            ContentType = contentType,
            FileSize = stream.Length,
            MediaType = mediaType,
            Status = MediaStatus.Processing,
            ProcessingProgress = 0,
            Visibility = Visibility.Public,
            CurrentVersionNumber = 1,
            CreatedAtUtc = DateTime.UtcNow
        };

        _db.Media.Add(media);

        // Add initial MediaVersion
        var initialVersion = new MediaVersion
        {
            MediaId = media.Id,
            VersionNumber = 1,
            StorageKey = storageKey,
            FileSize = stream.Length,
            Status = MediaStatus.Processing,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        _db.MediaVersions.Add(initialVersion);

        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Upload completed and saved to database with ID: {MediaId}", media.Id);

        // Create processing job in database
        if (_jobService != null)
        {
            var jobType = mediaType switch
            {
                MediaType.Audio => JobType.AUDIO_HLS,
                MediaType.Image => JobType.IMAGE_PROCESSING,
                MediaType.Video => JobType.VIDEO_HLS,
                _ => JobType.MEDIA_METADATA
            };
            await _jobService.CreateJobAsync(media.Id, jobType, ct);
        }

        // Queue processing asynchronously
        await _queue.EnqueueAsync(media.Id, ct);
        _logger.LogInformation("Media queued for background processing: {MediaId}", media.Id);

        return Result<MediaUploadResponse>.Success(new MediaUploadResponse(
            media.Id,
            media.Status.ToString().ToUpperInvariant(),
            media.MediaType.ToString().ToUpperInvariant()
        ));
    }

    public async Task<Result<MediaUploadResponse>> ReplaceMediaAsync(
        Guid mediaId,
        Stream stream,
        string fileName,
        string contentType,
        Guid userId,
        bool isAdmin,
        string? notes = null,
        CancellationToken ct = default)
    {
        var media = await _db.Media.FirstOrDefaultAsync(m => m.Id == mediaId, ct);
        if (media == null)
            return Result<MediaUploadResponse>.Failure("Media not found.");

        if (media.OwnerId != userId && !isAdmin)
            return Result<MediaUploadResponse>.Failure("Unauthorized to replace this media.");

        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(ext))
            return Result<MediaUploadResponse>.Failure("File must have a valid extension.");

        var mediaType = ResolveMediaType(ext, contentType);

        // Validate magic bytes
        if (_uploadValidationService != null)
        {
            var validation = await _uploadValidationService.ValidateFileAsync(stream, fileName, contentType, mediaType, ct);
            if (!validation.IsValid)
                return Result<MediaUploadResponse>.Failure(validation.ErrorMessage ?? "Invalid file signature.");
        }

        media.CurrentVersionNumber++;
        var secureFileName = $"{Guid.NewGuid():N}{ext}";
        var newStorageKey = $"media/{media.Id}/v{media.CurrentVersionNumber}/original/{secureFileName}";

        stream.Position = 0;
        await _storageService.UploadAsync(stream, newStorageKey, contentType, ct);

        // Create new inactive version until processing completes
        var newVersion = new MediaVersion
        {
            MediaId = media.Id,
            VersionNumber = media.CurrentVersionNumber,
            StorageKey = newStorageKey,
            FileSize = stream.Length,
            Status = MediaStatus.Processing,
            IsActive = false,
            Notes = notes,
            CreatedAtUtc = DateTime.UtcNow
        };
        _db.MediaVersions.Add(newVersion);

        // Set media to processing for new version without breaking old version storage key
        media.Status = MediaStatus.Processing;
        media.ProcessingProgress = 10;
        media.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        if (_jobService != null)
        {
            var jobType = mediaType == MediaType.Audio ? JobType.AUDIO_HLS : JobType.MEDIA_METADATA;
            await _jobService.CreateJobAsync(media.Id, jobType, ct);
        }

        await _queue.EnqueueAsync(media.Id, ct);

        return Result<MediaUploadResponse>.Success(new MediaUploadResponse(
            media.Id,
            media.Status.ToString().ToUpperInvariant(),
            media.MediaType.ToString().ToUpperInvariant()
        ));
    }

    public async Task<Result<MediaDetailResponse>> GetMediaDetailAsync(Guid id, Guid? currentUserId, bool isAdmin, CancellationToken ct = default)
    {
        var media = await _db.Media
            .AsNoTracking()
            .Include(m => m.Manifest)
            .Include(m => m.Versions)
            .FirstOrDefaultAsync(m => m.Id == id, ct);

        if (media == null)
            return Result<MediaDetailResponse>.Failure("Media not found.");

        if (media.Visibility == Visibility.Private && media.OwnerId != currentUserId && !isAdmin)
            return Result<MediaDetailResponse>.Failure("Unauthorized to view this media.");

        StreamingInfoDto? streaming = null;
        if (media.Manifest != null)
        {
            List<int> qualities = new();
            try
            {
                qualities = System.Text.Json.JsonSerializer.Deserialize<List<int>>(media.Manifest.AvailableQualitiesJson) ?? new();
            }
            catch { }

            var manifestUrl = _cdnService?.GetPublicUrl(media.Manifest.ManifestUrl) ?? media.Manifest.ManifestUrl;
            streaming = new StreamingInfoDto(
                media.Manifest.StreamingProtocol.ToString().ToUpperInvariant(),
                manifestUrl,
                qualities
            );
        }
        else if (!string.IsNullOrWhiteSpace(media.StreamingStorageKey))
        {
            var url = _cdnService?.GetPublicUrl(media.StreamingStorageKey) ?? media.StreamingStorageKey;
            streaming = new StreamingInfoDto("HLS", url, new List<int> { media.BitrateKbps ?? 192 });
        }

        var versions = media.Versions
            .OrderBy(v => v.VersionNumber)
            .Select(v => new MediaVersionDto(
                v.VersionNumber,
                v.StorageKey,
                v.StreamingStorageKey,
                v.FileSize,
                v.Duration,
                v.BitrateKbps,
                v.Status.ToString().ToUpperInvariant(),
                v.IsActive,
                v.CreatedAtUtc
            ))
            .ToList();

        var artworkUrl = media.ThumbnailStorageKey != null
            ? (_cdnService?.GetPublicUrl(media.ThumbnailStorageKey) ?? _storageService.GetPublicUrl(media.ThumbnailStorageKey))
            : null;

        return Result<MediaDetailResponse>.Success(new MediaDetailResponse(
            media.Id,
            media.OwnerId,
            media.FileName,
            media.OriginalFileName,
            media.ContentType,
            media.FileSize,
            media.Duration,
            media.Width,
            media.Height,
            media.MediaType.ToString().ToUpperInvariant(),
            media.Status.ToString().ToUpperInvariant(),
            media.ProcessingProgress,
            media.Visibility.ToString().ToUpperInvariant(),
            streaming,
            artworkUrl,
            media.CurrentVersionNumber,
            versions,
            media.CreatedAtUtc
        ));
    }

    public async Task<Result<MediaStatusDto>> GetMediaStatusAsync(Guid id, Guid? currentUserId, bool isAdmin, CancellationToken ct = default)
    {
        var media = await _db.Media
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id, ct);

        if (media == null)
            return Result<MediaStatusDto>.Failure("Media not found.");

        if (media.Visibility == Visibility.Private && media.OwnerId != currentUserId && !isAdmin)
            return Result<MediaStatusDto>.Failure("Unauthorized to view media status.");

        return Result<MediaStatusDto>.Success(new MediaStatusDto(
            media.Id,
            media.Status.ToString().ToUpperInvariant(),
            media.ProcessingProgress,
            media.MediaType.ToString().ToUpperInvariant(),
            media.FileSize,
            media.Duration,
            media.ProcessingError
        ));
    }

    public Task<Result<Media>> GetMediaForStreamingAsync(Guid id, Guid? currentUserId, bool isAdmin, CancellationToken ct = default)
        => GetMediaForStreamingAsync(id, currentUserId, isAdmin, null, ct);

    public async Task<Result<Media>> GetMediaForStreamingAsync(Guid id, Guid? currentUserId, bool isAdmin, string? token, CancellationToken ct = default)
    {
        var media = await _db.Media
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id, ct);

        if (media == null)
            return Result<Media>.Failure("Media not found.");

        if (media.Visibility == Visibility.Private && media.OwnerId != currentUserId && !isAdmin)
        {
            var isTokenValid = false;
            if (!string.IsNullOrWhiteSpace(token))
            {
                var keyToStream = !string.IsNullOrWhiteSpace(media.StreamingStorageKey) ? media.StreamingStorageKey : media.StorageKey;
                if (_cdnService != null && (_cdnService.ValidateSignedUrlToken(keyToStream, token) || _cdnService.ValidateSignedUrlToken(media.StorageKey, token)))
                {
                    isTokenValid = true;
                }
                else if (_storageService.ValidateMediaToken(keyToStream, token) || _storageService.ValidateMediaToken(media.StorageKey, token))
                {
                    isTokenValid = true;
                }
            }

            if (!isTokenValid)
            {
                _logger.LogWarning("Unauthorized media stream attempt for {MediaId} by user {UserId}", id, currentUserId);
                return Result<Media>.Failure("Unauthorized to stream this media.");
            }
        }

        return Result<Media>.Success(media);
    }

    public async Task<Result<bool>> DeleteMediaAsync(Guid id, Guid currentUserId, bool isAdmin, CancellationToken ct = default)
    {
        var media = await _db.Media.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (media == null)
            return Result<bool>.Failure("Media not found.");

        if (media.OwnerId != currentUserId && !isAdmin)
        {
            _logger.LogWarning("Unauthorized media delete attempt on {MediaId} by user {UserId}", id, currentUserId);
            return Result<bool>.Failure("Unauthorized to delete this media.");
        }

        media.IsDeleted = true;
        media.DeletedAtUtc = DateTime.UtcNow;
        media.Status = MediaStatus.Deleted;

        await _db.SaveChangesAsync(ct);

        // Delete storage objects
        if (!string.IsNullOrWhiteSpace(media.StorageKey))
            await _storageService.DeleteAsync(media.StorageKey, ct);

        if (!string.IsNullOrWhiteSpace(media.StreamingStorageKey))
            await _storageService.DeleteAsync(media.StreamingStorageKey, ct);

        if (!string.IsNullOrWhiteSpace(media.ThumbnailStorageKey))
            await _storageService.DeleteAsync(media.ThumbnailStorageKey, ct);

        if (!string.IsNullOrWhiteSpace(media.MediumStorageKey))
            await _storageService.DeleteAsync(media.MediumStorageKey, ct);

        _logger.LogInformation("Media deleted successfully: {MediaId}", id);
        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> RecordPlayEventAsync(Guid id, Guid? userId, RecordPlayRequest request, CancellationToken ct = default)
    {
        var media = await _db.Media.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (media == null)
            return Result<bool>.Failure("Media not found.");

        var playEvent = new MediaPlayEvent
        {
            MediaId = id,
            UserId = userId,
            StartedAtUtc = DateTime.UtcNow,
            DurationPlayedSeconds = request.DurationPlayed,
            Completed = request.Completed,
            PlaybackMilestone = request.PlaybackMilestone ?? "Start",
            SessionId = request.SessionId
        };

        _db.MediaPlayEvents.Add(playEvent);

        // Increment play count on linked AudioTrack or Episode if applicable
        var track = await _db.AudioTracks.FirstOrDefaultAsync(t => t.MediaId == id, ct);
        if (track != null)
        {
            track.PlayCount++;
        }

        var episode = await _db.PodcastEpisodes.FirstOrDefaultAsync(e => e.AudioMediaId == id, ct);
        if (episode != null)
        {
            episode.PlayCount++;
        }

        await _db.SaveChangesAsync(ct);
        return Result<bool>.Success(true);
    }

    public async Task<PagedList<MediaItemDto>> GetCreatorMediaLibraryAsync(
        Guid creatorUserId,
        MediaType? mediaType,
        MediaStatus? status,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var query = _db.Media
            .AsNoTracking()
            .Where(m => m.OwnerId == creatorUserId && !m.IsDeleted);

        if (mediaType.HasValue)
            query = query.Where(m => m.MediaType == mediaType.Value);

        if (status.HasValue)
            query = query.Where(m => m.Status == status.Value);

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(m => m.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(m => new MediaItemDto(
                m.Id,
                m.OwnerId,
                m.FileName,
                m.OriginalFileName,
                m.ContentType,
                m.FileSize,
                m.Duration,
                m.Width,
                m.Height,
                m.MediaType.ToString().ToUpperInvariant(),
                m.Status.ToString().ToUpperInvariant(),
                m.ProcessingProgress,
                m.Visibility.ToString().ToUpperInvariant(),
                $"/api/v1/media/{m.Id}/stream",
                m.ThumbnailStorageKey != null ? _storageService.GetPublicUrl(m.ThumbnailStorageKey) : null,
                m.CreatedAtUtc
            ))
            .ToListAsync(ct);

        return new PagedList<MediaItemDto>(items, total, page, pageSize);
    }

    public async Task<MediaPlaybackAnalyticsDto> GetCreatorAnalyticsAsync(Guid creatorUserId, CancellationToken ct = default)
    {
        var creatorMediaIds = await _db.Media
            .AsNoTracking()
            .Where(m => m.OwnerId == creatorUserId)
            .Select(m => m.Id)
            .ToListAsync(ct);

        if (creatorMediaIds.Count == 0)
            return new MediaPlaybackAnalyticsDto(0, 0, 0.0, 0.0);

        var playEvents = await _db.MediaPlayEvents
            .AsNoTracking()
            .Where(e => creatorMediaIds.Contains(e.MediaId))
            .ToListAsync(ct);

        var totalPlays = playEvents.Count;
        if (totalPlays == 0)
            return new MediaPlaybackAnalyticsDto(0, 0, 0.0, 0.0);

        var uniqueListeners = playEvents
            .Select(e => e.UserId?.ToString() ?? e.SessionId ?? e.Id.ToString())
            .Distinct()
            .Count();

        var completedCount = playEvents.Count(e => e.Completed || string.Equals(e.PlaybackMilestone, "Completed", StringComparison.OrdinalIgnoreCase));
        var completionRate = Math.Round((double)completedCount / totalPlays * 100.0, 1);

        var totalSeconds = playEvents.Sum(e => e.DurationPlayedSeconds);
        var totalHours = Math.Round(totalSeconds / 3600.0, 2);

        return new MediaPlaybackAnalyticsDto(totalPlays, uniqueListeners, completionRate, totalHours);
    }

    private static MediaType ResolveMediaType(string ext, string contentType)
    {
        if (AudioExtensions.Contains(ext) || contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
            return MediaType.Audio;

        if (ImageExtensions.Contains(ext) || contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return MediaType.Image;

        if (BookExtensions.Contains(ext))
            return MediaType.Book;

        if (VideoExtensions.Contains(ext) || contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
            return MediaType.Video;

        return MediaType.Document;
    }
}
