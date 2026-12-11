using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/podcasts")]
[Produces("application/json")]
public class PodcastsController : ControllerBase
{
    private readonly PodcastService _podcastService;
    private readonly IRssFeedService _rssFeedService;

    public PodcastsController(PodcastService podcastService, IRssFeedService rssFeedService)
    {
        _podcastService = podcastService;
        _rssFeedService = rssFeedService;
    }

    /// <summary>
    /// List podcasts with optional category filtering and search
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetPodcasts([FromQuery] string? q, [FromQuery] string? category, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var result = await _podcastService.GetPodcastsAsync(q, category, page, pageSize, ct);
        return Ok(result);
    }

    /// <summary>
    /// Get podcast details by slug or ID
    /// </summary>
    [HttpGet("{identifier}")]
    public async Task<IActionResult> GetPodcast(string identifier, CancellationToken ct)
    {
        var result = await _podcastService.GetPodcastBySlugOrIdAsync(identifier, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Get one episode of a podcast. Both the podcast and the episode may be given by slug or ID.
    /// Does not count a play.
    /// </summary>
    [HttpGet("{identifier}/episodes/{episode}")]
    public async Task<IActionResult> GetPodcastEpisode(string identifier, string episode, CancellationToken ct)
    {
        var result = await _podcastService.GetEpisodeInPodcastAsync(identifier, episode, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Create new podcast channel
    /// </summary>
    [Authorize]
    [HttpPost]
    public async Task<IActionResult> CreatePodcast([FromBody] CreatePodcastRequest request, CancellationToken ct)
    {
        var result = await _podcastService.CreatePodcastAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return CreatedAtAction(nameof(GetPodcast), new { identifier = result.Value.Slug }, result.Value);
    }

    /// <summary>
    /// Update existing podcast channel
    /// </summary>
    [Authorize]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdatePodcast(Guid id, [FromBody] UpdatePodcastRequest request, CancellationToken ct)
    {
        var result = await _podcastService.UpdatePodcastAsync(id, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Generate valid RSS 2.0 feed with iTunes podcast tags
    /// </summary>
    [HttpGet("{id:guid}/rss")]
    [Produces("application/rss+xml", "application/xml")]
    public async Task<IActionResult> GetPodcastRss(Guid id, CancellationToken ct)
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        try
        {
            var xml = await _rssFeedService.GeneratePodcastRssAsync(id, baseUrl, ct);
            return Content(xml, "application/rss+xml; charset=utf-8");
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { error = "Podcast not found." });
        }
    }

    /// <summary>
    /// List episodes for a podcast
    /// </summary>
    [HttpGet("{podcastId:guid}/episodes")]
    public async Task<IActionResult> GetEpisodes(Guid podcastId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var result = await _podcastService.GetEpisodesAsync(podcastId, page, pageSize, ct);
        return Ok(result);
    }

    /// <summary>
    /// Add episode to a podcast
    /// </summary>
    [Authorize]
    [HttpPost("{podcastId:guid}/episodes")]
    public async Task<IActionResult> CreateEpisode(Guid podcastId, [FromBody] CreateEpisodeRequest request, CancellationToken ct)
    {
        var result = await _podcastService.CreateEpisodeAsync(podcastId, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }
}

[ApiController]
[Route("api/v1/episodes")]
[Produces("application/json")]
public class PodcastEpisodesController : ControllerBase
{
    private readonly PodcastService _podcastService;
    private readonly MediaService _mediaService;
    private readonly IStorageService _storageService;
    private readonly ICurrentUserService _currentUser;

    public PodcastEpisodesController(
        PodcastService podcastService,
        MediaService mediaService,
        IStorageService storageService,
        ICurrentUserService currentUser)
    {
        _podcastService = podcastService;
        _mediaService = mediaService;
        _storageService = storageService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Get episode details by ID and record play event
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetEpisode(Guid id, [FromQuery] bool trackPlay = true, CancellationToken ct = default)
    {
        var result = await _podcastService.GetEpisodeByIdAsync(id, trackPlay, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Stream or download playable audio for podcast episode with HTTP Range support
    /// </summary>
    [HttpGet("{id:guid}/audio")]
    public async Task<IActionResult> GetEpisodeAudio(Guid id, CancellationToken ct)
    {
        var episode = await _podcastService.GetEpisodeEntityByIdAsync(id, ct);
        if (episode == null)
            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = "Episode not found." } });

        var isAdmin = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);

        // Check podcast visibility or draft status
        if (episode.Status != ContentPublishStatus.Published && !isAdmin)
        {
            var isOwner = _currentUser.UserId.HasValue && episode.Podcast?.CreatorId == _currentUser.UserId.Value;
            if (!isOwner)
                return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = "Episode is not published." } });
        }

        if (episode.AudioMediaId.HasValue)
        {
            var mediaResult = await _mediaService.GetMediaForStreamingAsync(episode.AudioMediaId.Value, _currentUser.UserId, isAdmin, ct);
            if (mediaResult.IsFailure)
            {
                if (mediaResult.Error.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase))
                    return Unauthorized(new { success = false, error = new { code = "UNAUTHORIZED", message = mediaResult.Error } });

                return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = mediaResult.Error } });
            }

            var media = mediaResult.Value;
            var keyToStream = !string.IsNullOrWhiteSpace(media.StreamingStorageKey) ? media.StreamingStorageKey : media.StorageKey;
            var stream = await _storageService.DownloadAsync(keyToStream, ct);
            if (stream == null)
                return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = "Episode audio file not found on storage." } });

            var contentType = media.ContentType;
            if (string.IsNullOrWhiteSpace(contentType))
                contentType = "audio/mpeg";

            return File(stream, contentType, enableRangeProcessing: true);
        }

        if (!string.IsNullOrWhiteSpace(episode.AudioFileUrl))
        {
            var stream = await _storageService.DownloadAsync(episode.AudioFileUrl, ct);
            if (stream != null)
                return File(stream, "audio/mpeg", enableRangeProcessing: true);
        }

        return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = "Audio file not found for this episode." } });
    }
}
