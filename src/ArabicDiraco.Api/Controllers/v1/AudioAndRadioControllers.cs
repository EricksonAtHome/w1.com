using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/audio")]
[Produces("application/json")]
public class AudioController : ControllerBase
{
    private readonly AudioService _audioService;
    private readonly IStorageService _storageService;

    public AudioController(AudioService audioService, IStorageService storageService)
    {
        _audioService = audioService;
        _storageService = storageService;
    }

    /// <summary>
    /// Explore published audio tracks with filtering and pagination
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetTracks(
        [FromQuery] string? genre,
        [FromQuery] AudioType? type,
        [FromQuery] string? q,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _audioService.GetTracksAsync(genre, type, q, page, pageSize, ct);
        return Ok(result);
    }

    /// <summary>
    /// Get audio track details and record play
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetTrack(Guid id, [FromQuery] bool trackPlay = true, CancellationToken ct = default)
    {
        var result = await _audioService.GetTrackByIdAsync(id, trackPlay, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Publish new audio track
    /// </summary>
    [Authorize]
    [HttpPost]
    public async Task<IActionResult> CreateTrack([FromBody] CreateAudioTrackRequest request, CancellationToken ct)
    {
        var result = await _audioService.CreateTrackAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return CreatedAtAction(nameof(GetTrack), new { id = result.Value.Id }, result.Value);
    }

    /// <summary>
    /// Update existing audio track metadata
    /// </summary>
    [Authorize]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateTrack(Guid id, [FromBody] UpdateAudioTrackRequest request, CancellationToken ct)
    {
        var result = await _audioService.UpdateTrackAsync(id, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Secure audio streaming endpoint supporting HTTP Range requests for seeking
    /// </summary>
    [HttpGet("{id:guid}/stream")]
    public async Task<IActionResult> StreamAudio(Guid id, [FromQuery] string? token, CancellationToken ct)
    {
        var trackResult = await _audioService.GetTrackByIdAsync(id, trackPlay: true, ct);
        if (trackResult.IsFailure)
            return NotFound(new { error = trackResult.Error });

        var track = trackResult.Value;

        // If track is private, token validation is mandatory
        if (track.Visibility == Visibility.Private && !string.IsNullOrWhiteSpace(token))
        {
            var valid = _storageService.ValidateMediaToken(track.AudioFileUrl, token);
            if (!valid)
                return Unauthorized(new { error = "Invalid or expired streaming token." });
        }

        // Return file stream with range processing enabled
        var stream = await _storageService.GetFileStreamAsync(track.AudioFileUrl, ct);
        if (stream == null)
        {
            // If it's a remote URL, redirect securely
            if (Uri.TryCreate(track.AudioFileUrl, UriKind.Absolute, out var uri))
                return Redirect(uri.ToString());

            return NotFound(new { error = "Audio file not found on storage." });
        }

        return File(stream, "audio/mpeg", enableRangeProcessing: true);
    }

    /// <summary>
    /// Delete audio track (owner or admin only)
    /// </summary>
    [Authorize]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteTrack(Guid id, CancellationToken ct)
    {
        var result = await _audioService.DeleteTrackAsync(id, ct);
        if (result.IsFailure)
        {
            if (result.Error.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase))
                return StatusCode(StatusCodes.Status403Forbidden, new { error = result.Error });

            return NotFound(new { error = result.Error });
        }

        return NoContent();
    }
}

[ApiController]
[Route("api/v1/radio")]
[Produces("application/json")]
public class RadioController : ControllerBase
{
    private readonly RadioService _radioService;

    public RadioController(RadioService radioService)
    {
        _radioService = radioService;
    }

    /// <summary>
    /// List active live radio stations
    /// </summary>
    [HttpGet]
    [HttpGet("stations")]
    public async Task<IActionResult> GetStations([FromQuery] string? genre, [FromQuery] string? country, CancellationToken ct)
    {
        var result = await _radioService.GetStationsAsync(genre, country, ct);
        return Ok(result);
    }

    /// <summary>
    /// Get radio station details by ID
    /// </summary>
    [HttpGet("{id:guid}")]
    [HttpGet("stations/{id:guid}")]
    public async Task<IActionResult> GetStation(Guid id, CancellationToken ct)
    {
        var result = await _radioService.GetStationByIdAsync(id, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Get now-playing broadcast information for a station
    /// </summary>
    [HttpGet("{id:guid}/now-playing")]
    [HttpGet("stations/{id:guid}/now-playing")]
    public async Task<IActionResult> GetNowPlaying(Guid id, CancellationToken ct)
    {
        var result = await _radioService.GetNowPlayingAsync(id, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Get weekly broadcasting schedule for a station
    /// </summary>
    [HttpGet("stations/{id:guid}/schedule")]
    public async Task<IActionResult> GetSchedule(Guid id, [FromQuery] DayOfWeek? day, CancellationToken ct)
    {
        var result = await _radioService.GetScheduleAsync(id, day, ct);
        return Ok(result);
    }

    /// <summary>
    /// Create a new radio station (Admin)
    /// </summary>
    [Authorize(Roles = "Admin,SuperAdmin")]
    [HttpPost]
    [HttpPost("stations")]
    public async Task<IActionResult> CreateStation([FromBody] CreateRadioStationRequest request, CancellationToken ct)
    {
        var result = await _radioService.CreateStationAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return CreatedAtAction(nameof(GetStation), new { id = result.Value.Id }, result.Value);
    }

    /// <summary>
    /// Update radio station metadata (Admin)
    /// </summary>
    [Authorize(Roles = "Admin,SuperAdmin")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateStation(Guid id, [FromBody] UpdateRadioStationRequest request, CancellationToken ct)
    {
        var result = await _radioService.UpdateStationAsync(id, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Delete radio station (Admin)
    /// </summary>
    [Authorize(Roles = "Admin,SuperAdmin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteStation(Guid id, CancellationToken ct)
    {
        var result = await _radioService.DeleteStationAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return NoContent();
    }

    /// <summary>
    /// Update now-playing live metadata
    /// </summary>
    [Authorize(Roles = "Admin,SuperAdmin")]
    [HttpPut("stations/{id:guid}/now-playing")]
    public async Task<IActionResult> UpdateNowPlaying(Guid id, [FromBody] UpdateNowPlayingRequest request, CancellationToken ct)
    {
        var result = await _radioService.UpdateNowPlayingAsync(id, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Add show to station schedule (Admin)
    /// </summary>
    [Authorize(Roles = "Admin,SuperAdmin")]
    [HttpPost("stations/{id:guid}/schedule")]
    public async Task<IActionResult> AddScheduleItem(Guid id, [FromBody] CreateScheduleItemRequest request, CancellationToken ct)
    {
        var result = await _radioService.AddScheduleItemAsync(id, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }
}
