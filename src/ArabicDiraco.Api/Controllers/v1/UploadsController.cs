using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/uploads")]
[EnableRateLimiting("uploads")]
[Produces("application/json")]
public class UploadsController : ControllerBase
{
    private readonly MediaService _mediaService;
    private readonly IApplicationDbContext _db;
    private readonly IStorageService _storageService;
    private readonly IMultipartUploadService _multipartService;
    private readonly IStorageQuotaService _storageQuotaService;
    private readonly IMediaUploadPolicy _uploadPolicy;
    private readonly IUploadValidationService _uploadValidationService;
    private readonly IMediaProcessingJobService _jobService;
    private readonly IMediaProcessingQueue _queue;
    private readonly ICurrentUserService _currentUser;
    private readonly IMediaProcessor _mediaProcessor;

    private static readonly HashSet<string> AllowedAudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".wav", ".m4a", ".aac", ".flac", ".ogg"
    };

    private static readonly HashSet<string> AllowedAudioMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "audio/mpeg", "audio/mp3", "audio/wav", "audio/x-wav", "audio/wave", "audio/m4a", "audio/mp4", "audio/x-m4a", "audio/aac", "audio/flac", "audio/ogg"
    };

    private const long MaxAudioFileSizeBytes = 100 * 1024 * 1024; // 100 MB

    public UploadsController(
        MediaService mediaService,
        IApplicationDbContext db,
        IStorageService storageService,
        IMultipartUploadService multipartService,
        IStorageQuotaService storageQuotaService,
        IMediaUploadPolicy uploadPolicy,
        IUploadValidationService uploadValidationService,
        IMediaProcessingJobService jobService,
        IMediaProcessingQueue queue,
        ICurrentUserService currentUser,
        IMediaProcessor mediaProcessor)
    {
        _mediaService = mediaService;
        _db = db;
        _storageService = storageService;
        _multipartService = multipartService;
        _storageQuotaService = storageQuotaService;
        _uploadPolicy = uploadPolicy;
        _uploadValidationService = uploadValidationService;
        _jobService = jobService;
        _queue = queue;
        _currentUser = currentUser;
        _mediaProcessor = mediaProcessor;
    }

    /// <summary>
    /// Generic scalable media upload endpoint supporting Audio, Image, Document, and Book files
    /// </summary>
    [Authorize]
    [HttpPost]
    [RequestSizeLimit(2L * 1024 * 1024 * 1024)] // 2 GB ceiling
    public async Task<IActionResult> UploadMedia([FromForm] IFormFile? file, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized(new { success = false, error = new { code = "UNAUTHORIZED", message = "User must be authenticated to upload media." } });

        if (file == null || file.Length == 0)
            return BadRequest(new { success = false, error = new { code = "VALIDATION_ERROR", message = "No file provided for upload." } });

        var role = _currentUser.Role ?? UserRole.User;
        using var stream = file.OpenReadStream();

        var result = await _mediaService.UploadMediaAsync(
            stream,
            file.FileName,
            file.ContentType,
            _currentUser.UserId.Value,
            role,
            ct
        );

        if (result.IsFailure)
            return BadRequest(new { success = false, error = new { code = "UPLOAD_FAILED", message = result.Error } });

        return Ok(new
        {
            id = result.Value.Id,
            status = result.Value.Status,
            mediaType = result.Value.MediaType
        });
    }

    /// <summary>
    /// Initialize a resumable chunked upload session for large files
    /// </summary>
    [Authorize]
    [HttpPost("resumable")]
    public async Task<IActionResult> InitializeResumableUpload([FromBody] InitResumableUploadRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized(new { success = false, error = new { code = "UNAUTHORIZED", message = "User must be authenticated." } });

        if (string.IsNullOrWhiteSpace(request.FileName) || request.FileSizeBytes <= 0)
            return BadRequest(new { success = false, error = new { code = "VALIDATION_ERROR", message = "Invalid file name or size." } });

        var role = _currentUser.Role ?? UserRole.User;
        var ext = Path.GetExtension(request.FileName).ToLowerInvariant();
        var mediaType = request.MediaType ?? ResolveMediaType(ext, request.ContentType);

        // Check size limit
        var maxSizeBytes = _uploadPolicy.GetMaxUploadSizeBytes(role, mediaType);
        if (request.FileSizeBytes > maxSizeBytes)
        {
            return BadRequest(new { success = false, error = new { code = "FILE_TOO_LARGE", message = $"File size exceeds limit of {maxSizeBytes / (1024 * 1024)}MB." } });
        }

        // Check quota
        var hasQuota = await _storageQuotaService.HasAvailableQuotaAsync(_currentUser.UserId.Value, request.FileSizeBytes, ct);
        if (!hasQuota)
        {
            return BadRequest(new { success = false, error = new { code = "QUOTA_EXCEEDED", message = "Upload exceeds your storage quota." } });
        }

        var chunkSizeBytes = 5L * 1024 * 1024; // 5 MB chunks
        var totalChunks = (int)Math.Ceiling((double)request.FileSizeBytes / chunkSizeBytes);
        var secureFileName = $"{Guid.NewGuid():N}{ext}";
        var mediaId = Guid.NewGuid();
        var storageKey = $"media/{mediaId}/original/{secureFileName}";

        var s3UploadId = await _multipartService.InitiateMultipartUploadAsync(storageKey, request.ContentType, ct);

        var resumable = new ResumableUpload
        {
            Id = Guid.NewGuid(),
            UserId = _currentUser.UserId.Value,
            FileName = request.FileName,
            ContentType = request.ContentType,
            FileSizeBytes = request.FileSizeBytes,
            ChunkSizeBytes = chunkSizeBytes,
            TotalChunks = totalChunks,
            MediaType = mediaType,
            Status = "INITIALIZED",
            StorageKey = storageKey,
            S3UploadId = s3UploadId,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(24)
        };

        _db.ResumableUploads.Add(resumable);
        await _db.SaveChangesAsync(ct);

        return Ok(new ResumableUploadResponse(
            resumable.Id,
            resumable.ChunkSizeBytes,
            resumable.TotalChunks,
            resumable.Status,
            resumable.ExpiresAtUtc
        ));
    }

    /// <summary>
    /// Upload a chunk/part for a resumable upload session
    /// </summary>
    [Authorize]
    [HttpPut("resumable/{uploadId:guid}/parts/{partNumber:int}")]
    [DisableRequestSizeLimit]
    public async Task<IActionResult> UploadPart(Guid uploadId, int partNumber, [FromForm] IFormFile? file, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized(new { success = false, error = new { code = "UNAUTHORIZED", message = "User must be authenticated." } });

        var upload = await _db.ResumableUploads.FirstOrDefaultAsync(u => u.Id == uploadId, ct);
        if (upload == null)
            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = "Resumable upload session not found." } });

        if (upload.UserId != _currentUser.UserId.Value)
            return StatusCode(StatusCodes.Status403Forbidden, new { success = false, error = new { code = "FORBIDDEN", message = "Unauthorized access to upload session." } });

        if (upload.ExpiresAtUtc < DateTime.UtcNow)
            return BadRequest(new { success = false, error = new { code = "UPLOAD_EXPIRED", message = "Upload session has expired." } });

        Stream partStream;
        long partSize;
        if (file != null)
        {
            partStream = file.OpenReadStream();
            partSize = file.Length;
        }
        else
        {
            partStream = Request.Body;
            partSize = Request.ContentLength ?? 0;
        }

        using (partStream)
        {
            var etag = await _multipartService.UploadPartAsync(upload.StorageKey, upload.S3UploadId ?? upload.Id.ToString("N"), partNumber, partStream, ct);

            var existingPart = await _db.ResumableUploadParts.FirstOrDefaultAsync(p => p.UploadId == uploadId && p.PartNumber == partNumber, ct);
            if (existingPart == null)
            {
                existingPart = new ResumableUploadPart
                {
                    UploadId = uploadId,
                    PartNumber = partNumber,
                    PartSizeBytes = partSize,
                    ETag = etag,
                    StorageKey = upload.StorageKey,
                    UploadedAtUtc = DateTime.UtcNow
                };
                _db.ResumableUploadParts.Add(existingPart);
            }
            else
            {
                existingPart.ETag = etag;
                existingPart.PartSizeBytes = partSize;
                existingPart.UploadedAtUtc = DateTime.UtcNow;
            }

            upload.Status = "UPLOADING";
            await _db.SaveChangesAsync(ct);

            return Ok(new ResumableUploadPartDto(
                uploadId,
                partNumber,
                partSize,
                etag,
                DateTime.UtcNow
            ));
        }
    }

    /// <summary>
    /// Finalize and assemble a completed resumable multipart upload
    /// </summary>
    [Authorize]
    [HttpPost("resumable/{uploadId:guid}/complete")]
    public async Task<IActionResult> CompleteResumableUpload(Guid uploadId, [FromBody] CompleteResumableUploadRequest? request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized(new { success = false, error = new { code = "UNAUTHORIZED", message = "User must be authenticated." } });

        var upload = await _db.ResumableUploads
            .Include(u => u.Parts)
            .FirstOrDefaultAsync(u => u.Id == uploadId, ct);

        if (upload == null)
            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = "Resumable upload session not found." } });

        if (upload.UserId != _currentUser.UserId.Value)
            return StatusCode(StatusCodes.Status403Forbidden, new { success = false, error = new { code = "FORBIDDEN", message = "Unauthorized access to upload session." } });

        if (upload.Status == "COMPLETED")
        {
            var existingMedia = await _db.Media.FirstOrDefaultAsync(m => m.StorageKey == upload.StorageKey, ct);
            if (existingMedia != null)
            {
                return Ok(new { success = true, mediaId = existingMedia.Id, status = existingMedia.Status.ToString().ToUpperInvariant() });
            }
        }

        var partsList = upload.Parts
            .OrderBy(p => p.PartNumber)
            .Select(p => (p.PartNumber, p.ETag ?? $"\"etag-{p.PartNumber}\""))
            .ToList();

        if (request?.Parts != null && request.Parts.Count > 0)
        {
            partsList = request.Parts.Select(p => (p.PartNumber, p.ETag)).ToList();
        }

        var completed = await _multipartService.CompleteMultipartUploadAsync(upload.StorageKey, upload.S3UploadId ?? upload.Id.ToString("N"), partsList, ct);
        if (!completed)
            return BadRequest(new { success = false, error = new { code = "COMPLETION_FAILED", message = "Could not complete multipart assembly." } });

        // Validate magic bytes of assembled file
        var assembledStream = await _storageService.DownloadAsync(upload.StorageKey, ct);
        if (assembledStream != null)
        {
            using (assembledStream)
            {
                var valResult = await _uploadValidationService.ValidateFileAsync(assembledStream, upload.FileName, upload.ContentType, upload.MediaType, ct);
                if (!valResult.IsValid)
                {
                    await _storageService.DeleteAsync(upload.StorageKey, ct);
                    return BadRequest(new { success = false, error = new { code = "INVALID_SIGNATURE", message = valResult.ErrorMessage } });
                }
            }
        }

        upload.Status = "COMPLETED";
        upload.CompletedAtUtc = DateTime.UtcNow;

        var media = new Media
        {
            OwnerId = upload.UserId,
            FileName = Path.GetFileName(upload.StorageKey),
            OriginalFileName = upload.FileName,
            StorageKey = upload.StorageKey,
            ContentType = upload.ContentType,
            FileSize = upload.FileSizeBytes,
            MediaType = upload.MediaType,
            Status = MediaStatus.Processing,
            ProcessingProgress = 0,
            Visibility = Visibility.Public,
            CurrentVersionNumber = 1,
            CreatedAtUtc = DateTime.UtcNow
        };
        _db.Media.Add(media);

        var version = new MediaVersion
        {
            MediaId = media.Id,
            VersionNumber = 1,
            StorageKey = upload.StorageKey,
            FileSize = upload.FileSizeBytes,
            Status = MediaStatus.Processing,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        _db.MediaVersions.Add(version);

        await _db.SaveChangesAsync(ct);

        var jobType = upload.MediaType switch
        {
            MediaType.Audio => JobType.AUDIO_HLS,
            MediaType.Image => JobType.IMAGE_PROCESSING,
            MediaType.Video => JobType.VIDEO_HLS,
            _ => JobType.MEDIA_METADATA
        };
        await _jobService.CreateJobAsync(media.Id, jobType, ct);
        await _queue.EnqueueAsync(media.Id, ct);

        return Ok(new
        {
            success = true,
            mediaId = media.Id,
            status = media.Status.ToString().ToUpperInvariant()
        });
    }

    /// <summary>
    /// Abort and cancel a resumable upload session
    /// </summary>
    [Authorize]
    [HttpDelete("resumable/{uploadId:guid}")]
    public async Task<IActionResult> AbortResumableUpload(Guid uploadId, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized(new { success = false, error = new { code = "UNAUTHORIZED", message = "User must be authenticated." } });

        var upload = await _db.ResumableUploads
            .Include(u => u.Parts)
            .FirstOrDefaultAsync(u => u.Id == uploadId, ct);

        if (upload == null)
            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = "Resumable upload session not found." } });

        if (upload.UserId != _currentUser.UserId.Value && !_currentUser.IsInRole(UserRole.Admin) && !_currentUser.IsInRole(UserRole.SuperAdmin))
            return StatusCode(StatusCodes.Status403Forbidden, new { success = false, error = new { code = "FORBIDDEN", message = "Unauthorized access to upload session." } });

        await _multipartService.AbortMultipartUploadAsync(upload.StorageKey, upload.S3UploadId ?? upload.Id.ToString("N"), ct);

        upload.Status = "ABORTED";
        _db.ResumableUploadParts.RemoveRange(upload.Parts);
        _db.ResumableUploads.Remove(upload);
        await _db.SaveChangesAsync(ct);

        return NoContent();
    }

    /// <summary>
    /// Check processing and upload status of an uploaded media object
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetUploadStatus(Guid id, CancellationToken ct)
    {
        var isAdmin = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);
        var result = await _mediaService.GetMediaStatusAsync(id, _currentUser.UserId, isAdmin, ct);

        if (result.IsFailure)
            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = result.Error } });

        return Ok(new
        {
            id = result.Value.Id,
            status = result.Value.Status,
            progress = result.Value.Progress,
            mediaType = result.Value.MediaType,
            fileSize = result.Value.FileSize,
            duration = result.Value.Duration,
            processingError = result.Value.ProcessingError
        });
    }

    /// <summary>
    /// Upload audio track or episode audio file (backward-compatible with Step 2)
    /// </summary>
    [Authorize]
    [HttpPost("audio")]
    [RequestSizeLimit(100 * 1024 * 1024)]
    public async Task<IActionResult> UploadAudio([FromForm] IFormFile? file, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized(new { success = false, error = new { code = "UNAUTHORIZED", message = "User must be authenticated to upload audio." } });

        if (file == null || file.Length == 0)
            return BadRequest(new { success = false, error = new { code = "VALIDATION_ERROR", message = "No audio file uploaded." } });

        if (file.Length > MaxAudioFileSizeBytes)
            return BadRequest(new { success = false, error = new { code = "FILE_TOO_LARGE", message = $"Audio file exceeds maximum allowed size of {MaxAudioFileSizeBytes / (1024 * 1024)}MB." } });

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedAudioExtensions.Contains(ext))
            return BadRequest(new { success = false, error = new { code = "INVALID_FORMAT", message = $"Invalid audio file extension '{ext}'." } });

        if (string.IsNullOrWhiteSpace(file.ContentType) || !AllowedAudioMimeTypes.Contains(file.ContentType))
            return BadRequest(new { success = false, error = new { code = "INVALID_MIME_TYPE", message = $"Unsupported audio MIME type '{file.ContentType}'." } });

        using var stream = file.OpenReadStream();

        // Magic bytes validation
        var magicValidation = await _uploadValidationService.ValidateFileAsync(stream, file.FileName, file.ContentType, MediaType.Audio, ct);
        if (!magicValidation.IsValid)
            return BadRequest(new { success = false, error = new { code = "INVALID_FORMAT", message = magicValidation.ErrorMessage } });

        var safeKey = $"{Guid.NewGuid():N}{ext}";
        var storageKey = $"uploads/{safeKey}";
        stream.Position = 0;
        await _storageService.UploadAsync(stream, storageKey, file.ContentType, ct);

        stream.Position = 0;
        var metadata = await _mediaProcessor.ExtractMetadataAsync(stream, file.FileName, MediaType.Audio, ct);

        var media = new MediaUpload
        {
            UserId = _currentUser.UserId.Value,
            OriginalFileName = file.FileName,
            StoredFileName = safeKey,
            ContentType = file.ContentType,
            FileSizeBytes = file.Length,
            MediaType = MediaType.Audio,
            StorageKey = storageKey,
            PublicUrl = _storageService.GetPublicUrl(storageKey),
            StreamingUrl = $"/api/v1/audio/stream/{safeKey}",
            DurationSeconds = metadata.DurationSeconds,
            BitrateKbps = metadata.BitrateKbps,
            Codec = metadata.Codec,
            MetadataJson = metadata.WaveformDataJson,
            Status = ProcessingStatus.Ready,
            ProcessedAtUtc = DateTime.UtcNow
        };

        _db.MediaUploads.Add(media);
        await _db.SaveChangesAsync(ct);

        return Ok(new
        {
            success = true,
            id = media.Id,
            title = Path.GetFileNameWithoutExtension(file.FileName),
            originalFileName = media.OriginalFileName,
            contentType = media.ContentType,
            fileSizeBytes = media.FileSizeBytes,
            durationSeconds = media.DurationSeconds,
            url = media.PublicUrl,
            streamingUrl = media.StreamingUrl,
            createdAt = media.CreatedAtUtc
        });
    }

    private static MediaType ResolveMediaType(string ext, string contentType)
    {
        if (AllowedAudioExtensions.Contains(ext) || contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
            return MediaType.Audio;

        if (ext is ".jpg" or ".jpeg" or ".png" or ".webp" or ".gif" || contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return MediaType.Image;

        if (ext is ".pdf" or ".epub")
            return MediaType.Book;

        if (ext is ".mp4" or ".mov" or ".mkv" || contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
            return MediaType.Video;

        return MediaType.Document;
    }
}
