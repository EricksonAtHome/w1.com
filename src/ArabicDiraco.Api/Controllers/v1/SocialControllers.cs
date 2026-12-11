using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/comments")]
[EnableRateLimiting("comments")]
[Produces("application/json")]
public class CommentsController : ControllerBase
{
    private readonly SocialService _socialService;

    public CommentsController(SocialService socialService)
    {
        _socialService = socialService;
    }

    /// <summary>
    /// Get comments and nested replies for content
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetComments([FromQuery] ContentType type, [FromQuery] Guid contentId, CancellationToken ct)
    {
        var comments = await _socialService.GetCommentsAsync(type, contentId, ct);
        return Ok(comments);
    }

    /// <summary>
    /// Post a comment or reply
    /// </summary>
    [Authorize]
    [HttpPost]
    public async Task<IActionResult> CreateComment([FromBody] CreateCommentRequest request, CancellationToken ct)
    {
        var result = await _socialService.CreateCommentAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Edit an existing comment
    /// </summary>
    [Authorize]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateComment(Guid id, [FromBody] UpdateCommentRequest request, CancellationToken ct)
    {
        var result = await _socialService.UpdateCommentAsync(id, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Delete comment
    /// </summary>
    [Authorize]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteComment(Guid id, CancellationToken ct)
    {
        var result = await _socialService.DeleteCommentAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return NoContent();
    }
}

[ApiController]
[Route("api/v1/likes")]
[Produces("application/json")]
public class LikesController : ControllerBase
{
    private readonly SocialService _socialService;

    public LikesController(SocialService socialService)
    {
        _socialService = socialService;
    }

    /// <summary>
    /// Toggle like on any content item (Article, Episode, Track, Book, Comment)
    /// </summary>
    [Authorize]
    [HttpPost("toggle")]
    public async Task<IActionResult> ToggleLike([FromQuery] ContentType type, [FromQuery] Guid contentId, CancellationToken ct)
    {
        var result = await _socialService.ToggleLikeAsync(type, contentId, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Like a content item (Article, Podcast, Episode, Audio, Book)
    /// </summary>
    [Authorize]
    [HttpPost("/api/v1/content/{type}/{id:guid}/like")]
    [HttpPost("/api/v1/{type}/{id:guid}/like")]
    public async Task<IActionResult> AddContentLike(string type, Guid id, CancellationToken ct)
    {
        var contentType = ParseContentType(type);
        var result = await _socialService.AddLikeAsync(contentType, id, ct);
        if (result.IsFailure)
            return BadRequest(new { success = false, error = new { code = "BAD_REQUEST", message = result.Error } });

        return Ok(new { success = true, isLiked = true, totalLikes = result.Value.TotalLikes });
    }

    /// <summary>
    /// Unlike a content item
    /// </summary>
    [Authorize]
    [HttpDelete("/api/v1/content/{type}/{id:guid}/like")]
    [HttpDelete("/api/v1/{type}/{id:guid}/like")]
    public async Task<IActionResult> RemoveContentLike(string type, Guid id, CancellationToken ct)
    {
        var contentType = ParseContentType(type);
        var result = await _socialService.RemoveLikeAsync(contentType, id, ct);
        if (result.IsFailure)
            return BadRequest(new { success = false, error = new { code = "BAD_REQUEST", message = result.Error } });

        return Ok(new { success = true, isLiked = false, totalLikes = result.Value.TotalLikes });
    }

    private static ContentType ParseContentType(string type) => type.ToLowerInvariant() switch
    {
        "article" or "articles" or "news" => ContentType.NewsArticle,
        "podcast" or "podcasts" => ContentType.Podcast,
        "episode" or "episodes" => ContentType.PodcastEpisode,
        "audio" or "tracks" or "track" => ContentType.AudioTrack,
        "book" or "books" => ContentType.Book,
        "playlist" or "playlists" => ContentType.Playlist,
        "comment" or "comments" => ContentType.Comment,
        _ => Enum.TryParse<ContentType>(type, true, out var parsed) ? parsed : ContentType.NewsArticle
    };
}

[ApiController]
[Route("api/v1/follows")]
[Produces("application/json")]
public class FollowsController : ControllerBase
{
    private readonly SocialService _socialService;

    public FollowsController(SocialService socialService)
    {
        _socialService = socialService;
    }

    /// <summary>
    /// Follow or unfollow a creator profile
    /// </summary>
    [Authorize]
    [HttpPost("toggle/{creatorUserId:guid}")]
    public async Task<IActionResult> ToggleFollow(Guid creatorUserId, CancellationToken ct)
    {
        var result = await _socialService.ToggleFollowCreatorAsync(creatorUserId, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Follow a podcast
    /// </summary>
    [Authorize]
    [HttpPost("/api/v1/podcasts/{id:guid}/follow")]
    public async Task<IActionResult> FollowPodcast(Guid id, CancellationToken ct)
    {
        var result = await _socialService.FollowPodcastAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { success = true, message = "Podcast followed successfully." });
    }

    /// <summary>
    /// Unfollow a podcast
    /// </summary>
    [Authorize]
    [HttpDelete("/api/v1/podcasts/{id:guid}/follow")]
    public async Task<IActionResult> UnfollowPodcast(Guid id, CancellationToken ct)
    {
        var result = await _socialService.UnfollowPodcastAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return NoContent();
    }

    /// <summary>
    /// Follow a radio station
    /// </summary>
    [Authorize]
    [HttpPost("/api/v1/radio/{id:guid}/follow")]
    public async Task<IActionResult> FollowRadio(Guid id, CancellationToken ct)
    {
        var result = await _socialService.FollowRadioStationAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { success = true, message = "Radio station followed successfully." });
    }

    /// <summary>
    /// Unfollow a radio station
    /// </summary>
    [Authorize]
    [HttpDelete("/api/v1/radio/{id:guid}/follow")]
    public async Task<IActionResult> UnfollowRadio(Guid id, CancellationToken ct)
    {
        var result = await _socialService.UnfollowRadioStationAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return NoContent();
    }
}

[ApiController]
[Route("api/v1/subscriptions")]
[Produces("application/json")]
public class SubscriptionsController : ControllerBase
{
    private readonly SocialService _socialService;

    public SubscriptionsController(SocialService socialService)
    {
        _socialService = socialService;
    }

    /// <summary>
    /// Subscribe or unsubscribe from a podcast or creator
    /// </summary>
    [Authorize]
    [HttpPost("toggle")]
    public async Task<IActionResult> ToggleSubscription([FromQuery] ContentType type, [FromQuery] Guid targetId, CancellationToken ct)
    {
        var result = await _socialService.ToggleSubscriptionAsync(type, targetId, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = "Subscription toggled successfully." });
    }
}

[ApiController]
[Route("api/v1/notifications")]
[Produces("application/json")]
public class NotificationsController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public NotificationsController(IApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Get in-app notifications for authenticated user
    /// </summary>
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> GetNotifications([FromQuery] bool? unreadOnly, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized();

        var query = _db.Notifications.Where(n => n.UserId == _currentUser.UserId.Value).AsNoTracking();

        if (unreadOnly == true)
            query = query.Where(n => !n.IsRead);

        var items = await query
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(50)
            .Select(n => new NotificationDto(n.Id, n.Title, n.Message, n.Type, n.TargetContentType, n.TargetContentId, n.IsRead, n.CreatedAtUtc))
            .ToListAsync(ct);

        return Ok(items);
    }

    /// <summary>
    /// Mark notification as read
    /// </summary>
    [Authorize]
    [HttpPut("{id:guid}/read")]
    public async Task<IActionResult> MarkAsRead(Guid id, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized();

        var n = await _db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == _currentUser.UserId.Value, ct);
        if (n != null)
        {
            n.IsRead = true;
            n.ReadAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        return NoContent();
    }
}
