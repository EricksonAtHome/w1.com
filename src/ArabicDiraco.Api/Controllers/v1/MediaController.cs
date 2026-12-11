using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/media")]
[Produces("application/json")]
public class MediaController : ControllerBase
{
    private readonly MediaService _mediaService;
    private readonly IStorageService _storageService;
    private readonly ICurrentUserService _currentUser;
    private readonly ICdnService? _cdnService;
    private readonly ILogger<MediaController> _logger;

    public MediaController(
        MediaService mediaService,
        IStorageService storageService,
        ICurrentUserService currentUser,
        ILogger<MediaController> logger,
        ICdnService? cdnService = null)
    {
        _mediaService = mediaService;
        _storageService = storageService;
        _currentUser = currentUser;
        _logger = logger;
        _cdnService = cdnService;
    }

    /// <summary>
    /// Get media detail including streaming manifest, available qualities, versions, and metadata
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetMediaDetail(Guid id, CancellationToken ct)
    {
        var isAdmin = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);
        var result = await _mediaService.GetMediaDetailAsync(id, _currentUser.UserId, isAdmin, ct);

        if (result.IsFailure)
        {
            if (result.Error.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, error = new { code = "FORBIDDEN", message = result.Error } });

            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = result.Error } });
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Get media processing status and progress
    /// </summary>
    [HttpGet("{id:guid}/status")]
    public async Task<IActionResult> GetMediaStatus(Guid id, CancellationToken ct)
    {
        var isAdmin = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);
        var result = await _mediaService.GetMediaStatusAsync(id, _currentUser.UserId, isAdmin, ct);

        if (result.IsFailure)
        {
            if (result.Error.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, error = new { code = "FORBIDDEN", message = result.Error } });

            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = result.Error } });
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Stream media with full HTTP Range request support for seeking and pause/resume or CDN redirect
    /// </summary>
    [HttpGet("{id:guid}/stream")]
    public async Task<IActionResult> StreamMedia(
        Guid id,
        [FromQuery] string? token,
        [FromQuery] bool? redirect,
        CancellationToken ct)
    {
        var isAdmin = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);
        var mediaResult = await _mediaService.GetMediaForStreamingAsync(id, _currentUser.UserId, isAdmin, token, ct);

        if (mediaResult.IsFailure)
        {
            if (mediaResult.Error.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, error = new { code = "FORBIDDEN", message = mediaResult.Error } });

            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = mediaResult.Error } });
        }

        var media = mediaResult.Value;

        // Prefer transcoded streaming key if available, else original storage key
        var keyToStream = !string.IsNullOrWhiteSpace(media.StreamingStorageKey) ? media.StreamingStorageKey : media.StorageKey;

        // If client requests redirect to CDN
        if (redirect == true && _cdnService != null)
        {
            var signedUrl = _cdnService.GetSignedUrl(keyToStream, TimeSpan.FromHours(1));
            return Redirect(signedUrl);
        }

        var stream = await _storageService.DownloadAsync(keyToStream, ct);

        if (stream == null)
            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = "Media file not found on storage." } });

        var contentType = media.ContentType;
        if (string.IsNullOrWhiteSpace(contentType))
        {
            contentType = media.MediaType switch
            {
                MediaType.Audio => "audio/mpeg",
                MediaType.Image => "image/jpeg",
                MediaType.Video => "video/mp4",
                _ => "application/octet-stream"
            };
        }

        // Return FileStreamResult with Range processing enabled (handles Range header, 206 Partial Content, Content-Range, Content-Length)
        return File(stream, contentType, enableRangeProcessing: true);
    }

    /// <summary>
    /// Generate a temporary secure download URL for media
    /// </summary>
    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> GetDownloadUrl(Guid id, [FromQuery] string? token, CancellationToken ct)
    {
        var isAdmin = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);
        var mediaResult = await _mediaService.GetMediaForStreamingAsync(id, _currentUser.UserId, isAdmin, token, ct);

        if (mediaResult.IsFailure)
        {
            if (mediaResult.Error.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, error = new { code = "FORBIDDEN", message = mediaResult.Error } });

            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = mediaResult.Error } });
        }

        var media = mediaResult.Value;
        var expiry = TimeSpan.FromHours(1);
        var downloadUrl = _cdnService != null
            ? _cdnService.GetSignedUrl(media.StorageKey, expiry)
            : _storageService.CreateSignedUrlAsync(media.StorageKey, expiry, HttpMethod.Get, ct).GetAwaiter().GetResult();

        return Ok(new
        {
            mediaId = media.Id,
            fileName = media.OriginalFileName,
            downloadUrl,
            expiresAtUtc = DateTime.UtcNow.Add(expiry)
        });
    }

    /// <summary>
    /// Replace media asset with a new version without downtime
    /// </summary>
    [Authorize]
    [HttpPut("{id:guid}/replace")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> ReplaceMedia(
        Guid id,
        [FromForm] IFormFile file,
        [FromForm] string? notes,
        CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized(new { success = false, error = new { code = "UNAUTHORIZED", message = "Authentication required." } });

        if (file == null || file.Length == 0)
            return BadRequest(new { success = false, error = new { code = "NO_FILE", message = "No replacement file provided." } });

        var isAdmin = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);

        using var stream = file.OpenReadStream();
        var result = await _mediaService.ReplaceMediaAsync(
            id,
            stream,
            file.FileName,
            file.ContentType,
            _currentUser.UserId.Value,
            isAdmin,
            notes,
            ct);

        if (result.IsFailure)
        {
            if (result.Error.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, error = new { code = "FORBIDDEN", message = result.Error } });

            if (result.Error.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = result.Error } });

            return BadRequest(new { success = false, error = new { code = "REPLACEMENT_FAILED", message = result.Error } });
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Delete media object and purge storage artifacts (Owner or Admin only)
    /// </summary>
    [Authorize]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteMedia(Guid id, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized(new { success = false, error = new { code = "UNAUTHORIZED", message = "User must be authenticated to delete media." } });

        var isAdmin = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);
        var result = await _mediaService.DeleteMediaAsync(id, _currentUser.UserId.Value, isAdmin, ct);

        if (result.IsFailure)
        {
            if (result.Error.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, error = new { code = "FORBIDDEN", message = result.Error } });

            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = result.Error } });
        }

        return NoContent();
    }

    /// <summary>
    /// Record lightweight media playback milestone event (Start, 25%, 50%, 75%, Completed)
    /// </summary>
    [HttpPost("{id:guid}/play")]
    public async Task<IActionResult> RecordPlay(Guid id, [FromBody] RecordPlayRequest request, CancellationToken ct)
    {
        var result = await _mediaService.RecordPlayEventAsync(id, _currentUser.UserId, request, ct);
        if (result.IsFailure)
            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = result.Error } });

        return Ok(new { success = true, message = "Playback event recorded." });
    }
}
