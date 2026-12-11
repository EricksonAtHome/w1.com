using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin,SuperAdmin")]
[EnableRateLimiting("admin")]
[Produces("application/json")]
public class AdminMediaController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly MediaService _mediaService;
    private readonly IMediaProcessingJobService _jobService;
    private readonly IMediaProcessingQueue _queue;
    private readonly IStorageService _storageService;
    private readonly ICdnService _cdnService;
    private readonly ILogger<AdminMediaController> _logger;

    public AdminMediaController(
        IApplicationDbContext db,
        MediaService mediaService,
        IMediaProcessingJobService jobService,
        IMediaProcessingQueue queue,
        IStorageService storageService,
        ICdnService cdnService,
        ILogger<AdminMediaController> logger)
    {
        _db = db;
        _mediaService = mediaService;
        _jobService = jobService;
        _queue = queue;
        _storageService = storageService;
        _cdnService = cdnService;
        _logger = logger;
    }

    /// <summary>
    /// List media assets across the platform with filtering and recent jobs
    /// </summary>
    [HttpGet("media")]
    public async Task<IActionResult> GetMediaList(
        [FromQuery] string? query,
        [FromQuery] MediaType? mediaType,
        [FromQuery] MediaStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var mediaQuery = _db.Media
            .AsNoTracking()
            .Include(m => m.Owner)
            .Include(m => m.ProcessingJobs)
            .Where(m => !m.IsDeleted);

        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.ToLower();
            mediaQuery = mediaQuery.Where(m => m.FileName.ToLower().Contains(q) || (m.OriginalFileName != null && m.OriginalFileName.ToLower().Contains(q)));
        }

        if (mediaType.HasValue)
            mediaQuery = mediaQuery.Where(m => m.MediaType == mediaType.Value);

        if (status.HasValue)
            mediaQuery = mediaQuery.Where(m => m.Status == status.Value);

        var total = await mediaQuery.CountAsync(ct);

        var items = await mediaQuery
            .OrderByDescending(m => m.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(m => new AdminMediaItemDto(
                m.Id,
                m.OwnerId,
                m.Owner != null ? m.Owner.Username : "Unknown",
                m.FileName,
                m.OriginalFileName ?? m.FileName,
                m.ContentType,
                m.FileSize,
                m.Duration,
                m.MediaType.ToString().ToUpperInvariant(),
                m.Status.ToString().ToUpperInvariant(),
                m.CurrentVersionNumber,
                m.Visibility.ToString().ToUpperInvariant(),
                m.CreatedAtUtc,
                m.ProcessingJobs
                    .OrderByDescending(j => j.CreatedAtUtc)
                    .Take(3)
                    .Select(j => new AdminJobDto(
                        j.Id,
                        j.JobType.ToString(),
                        j.Status.ToString().ToUpperInvariant(),
                        j.Attempts,
                        j.MaxAttempts,
                        j.Progress,
                        j.ErrorCode,
                        j.ErrorMessage,
                        j.StartedAtUtc,
                        j.CompletedAtUtc,
                        j.CreatedAtUtc
                    ))
                    .ToList()
            ))
            .ToListAsync(ct);

        return Ok(new PagedList<AdminMediaItemDto>(items, total, page, pageSize));
    }

    /// <summary>
    /// Get detailed media asset information, versions, and job history
    /// </summary>
    [HttpGet("media/{id:guid}")]
    public async Task<IActionResult> GetMediaDetail(Guid id, CancellationToken ct)
    {
        var media = await _db.Media
            .AsNoTracking()
            .Include(m => m.Owner)
            .Include(m => m.Manifest)
            .Include(m => m.Versions)
            .Include(m => m.ProcessingJobs)
            .FirstOrDefaultAsync(m => m.Id == id, ct);

        if (media == null)
            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = "Media not found." } });

        StreamingInfoDto? streaming = null;
        if (media.Manifest != null)
        {
            List<int> qualities = new();
            try
            {
                qualities = System.Text.Json.JsonSerializer.Deserialize<List<int>>(media.Manifest.AvailableQualitiesJson) ?? new();
            }
            catch { }

            streaming = new StreamingInfoDto(
                media.Manifest.StreamingProtocol.ToString().ToUpperInvariant(),
                _cdnService.GetPublicUrl(media.Manifest.ManifestUrl),
                qualities
            );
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

        var jobs = media.ProcessingJobs
            .OrderByDescending(j => j.CreatedAtUtc)
            .Select(j => new AdminJobDto(
                j.Id,
                j.JobType.ToString(),
                j.Status.ToString().ToUpperInvariant(),
                j.Attempts,
                j.MaxAttempts,
                j.Progress,
                j.ErrorCode,
                j.ErrorMessage,
                j.StartedAtUtc,
                j.CompletedAtUtc,
                j.CreatedAtUtc
            ))
            .ToList();

        return Ok(new AdminMediaDetailDto(
            media.Id,
            media.OwnerId,
            media.Owner != null ? media.Owner.Username : "Unknown",
            media.FileName,
            media.OriginalFileName ?? media.FileName,
            media.ContentType,
            media.FileSize,
            media.Duration,
            media.MediaType.ToString().ToUpperInvariant(),
            media.Status.ToString().ToUpperInvariant(),
            media.ProcessingProgress,
            media.ProcessingError,
            media.StorageKey,
            media.StreamingStorageKey,
            media.Visibility.ToString().ToUpperInvariant(),
            media.CurrentVersionNumber,
            streaming,
            versions,
            jobs,
            media.CreatedAtUtc
        ));
    }

    /// <summary>
    /// Idempotently reprocess a media asset by queueing a new job
    /// </summary>
    [HttpPost("media/{id:guid}/reprocess")]
    public async Task<IActionResult> ReprocessMedia(Guid id, CancellationToken ct)
    {
        var media = await _db.Media.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (media == null)
            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = "Media not found." } });

        media.Status = MediaStatus.Processing;
        media.ProcessingProgress = 0;
        media.ProcessingError = null;
        await _db.SaveChangesAsync(ct);

        var jobType = media.MediaType switch
        {
            MediaType.Audio => JobType.AUDIO_HLS,
            MediaType.Image => JobType.IMAGE_PROCESSING,
            MediaType.Video => JobType.VIDEO_HLS,
            _ => JobType.MEDIA_METADATA
        };

        var job = await _jobService.CreateJobAsync(media.Id, jobType, ct);
        await _queue.EnqueueAsync(media.Id, ct);

        return Ok(new { success = true, jobId = job.Id, message = "Reprocessing job scheduled." });
    }

    /// <summary>
    /// Cancel active processing job for a media asset
    /// </summary>
    [HttpPost("media/{id:guid}/cancel")]
    public async Task<IActionResult> CancelProcessing(Guid id, CancellationToken ct)
    {
        var media = await _db.Media.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (media == null)
            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = "Media not found." } });

        var activeJob = await _db.MediaProcessingJobs
            .Where(j => j.MediaId == id && (j.Status == JobStatus.QUEUED || j.Status == JobStatus.PROCESSING))
            .OrderByDescending(j => j.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

        if (activeJob != null)
        {
            await _jobService.CancelJobAsync(activeJob.Id, ct);
        }

        media.Status = MediaStatus.Failed;
        media.ProcessingError = "Processing cancelled by admin.";
        await _db.SaveChangesAsync(ct);

        return Ok(new { success = true, message = "Media processing cancelled." });
    }

    /// <summary>
    /// Delete media asset, all its versions, storage artifacts, and purge CDN
    /// </summary>
    [HttpDelete("media/{id:guid}")]
    public async Task<IActionResult> DeleteMedia(Guid id, CancellationToken ct)
    {
        var media = await _db.Media
            .Include(m => m.Versions)
            .FirstOrDefaultAsync(m => m.Id == id, ct);

        if (media == null)
            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = "Media not found." } });

        var keysToPurge = new List<string>();

        if (!string.IsNullOrWhiteSpace(media.StorageKey))
        {
            keysToPurge.Add(media.StorageKey);
            await _storageService.DeleteAsync(media.StorageKey, ct);
        }

        if (!string.IsNullOrWhiteSpace(media.StreamingStorageKey))
        {
            keysToPurge.Add(media.StreamingStorageKey);
            await _storageService.DeleteAsync(media.StreamingStorageKey, ct);
        }

        if (!string.IsNullOrWhiteSpace(media.ThumbnailStorageKey))
        {
            keysToPurge.Add(media.ThumbnailStorageKey);
            await _storageService.DeleteAsync(media.ThumbnailStorageKey, ct);
        }

        foreach (var version in media.Versions)
        {
            if (!string.IsNullOrWhiteSpace(version.StorageKey))
            {
                keysToPurge.Add(version.StorageKey);
                await _storageService.DeleteAsync(version.StorageKey, ct);
            }
            if (!string.IsNullOrWhiteSpace(version.StreamingStorageKey))
            {
                keysToPurge.Add(version.StreamingStorageKey);
                await _storageService.DeleteAsync(version.StreamingStorageKey, ct);
            }
        }

        await _cdnService.PurgeAsync(keysToPurge, ct);

        media.IsDeleted = true;
        media.DeletedAtUtc = DateTime.UtcNow;
        media.Status = MediaStatus.Deleted;
        await _db.SaveChangesAsync(ct);

        return NoContent();
    }

    /// <summary>
    /// Storage analytics and breakdown across platform
    /// </summary>
    [HttpGet("storage")]
    public async Task<IActionResult> GetStorageAnalytics(CancellationToken ct)
    {
        var media = await _db.Media
            .AsNoTracking()
            .Where(m => !m.IsDeleted)
            .ToListAsync(ct);

        var totalOriginal = media.Sum(m => m.FileSize);

        var additionalVersionBytes = await _db.MediaVersions
            .AsNoTracking()
            .Where(v => !v.Media.IsDeleted && !v.IsActive)
            .SumAsync(v => v.FileSize, ct);

        // Estimate transcoded and variant sizes from manifest/processed status
        var processedBytes = media
            .Where(m => !string.IsNullOrWhiteSpace(m.StreamingStorageKey))
            .Sum(m => (long)(m.FileSize * 0.75));

        var totalStorage = totalOriginal + additionalVersionBytes + processedBytes;

        var failedJobs = await _db.MediaProcessingJobs
            .AsNoTracking()
            .CountAsync(j => j.Status == JobStatus.FAILED, ct);

        var queuedJobs = await _db.MediaProcessingJobs
            .AsNoTracking()
            .CountAsync(j => j.Status == JobStatus.QUEUED || j.Status == JobStatus.PROCESSING, ct);

        var storageByMediaType = media
            .GroupBy(m => m.MediaType.ToString().ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.Sum(m => m.FileSize));

        var analytics = new AdminStorageAnalyticsDto(
            totalStorage,
            totalOriginal + additionalVersionBytes,
            processedBytes,
            media.Count,
            failedJobs,
            queuedJobs,
            storageByMediaType
        );

        return Ok(analytics);
    }
}
