using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1")]
[Produces("application/json")]
[Authorize]
public class MonetizationController : ControllerBase
{
    private readonly IMonetizationService _monetizationService;
    private readonly SocialService _socialService;
    private readonly ICurrentUserService _currentUser;

    public MonetizationController(
        IMonetizationService monetizationService,
        SocialService socialService,
        ICurrentUserService currentUser)
    {
        _monetizationService = monetizationService;
        _socialService = socialService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Subscribe to a creator
    /// </summary>
    [HttpPost("creators/{creatorId:guid}/subscribe")]
    public async Task<IActionResult> SubscribeToCreator(
        Guid creatorId,
        CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _monetizationService.SubscribeToCreatorAsync(_currentUser.UserId.Value, creatorId, ct);
        if (result.IsFailure) return BadRequest(new { error = result.Error });
        return Ok(result.Value);
    }

    /// <summary>
    /// Cancel active subscription to a creator
    /// </summary>
    [HttpDelete("creators/{creatorId:guid}/subscribe")]
    public async Task<IActionResult> CancelCreatorSubscription(Guid creatorId, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _monetizationService.CancelCreatorSubscriptionAsync(_currentUser.UserId.Value, creatorId, ct);
        if (result.IsFailure) return BadRequest(new { error = result.Error });
        return Ok(new { message = "Subscription successfully cancelled." });
    }

    /// <summary>
    /// Get current creator's monetization settings (pricing, payout status, features)
    /// </summary>
    [HttpGet("creators/me/monetization")]
    public async Task<IActionResult> GetCreatorMonetizationSettings(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var settings = await _monetizationService.GetCreatorMonetizationSettingsAsync(_currentUser.UserId.Value, ct);
        return Ok(settings);
    }

    /// <summary>
    /// Update current creator's monetization settings
    /// </summary>
    [HttpPut("creators/me/monetization")]
    public async Task<IActionResult> UpdateCreatorMonetizationSettings(
        [FromBody] UpdateCreatorMonetizationRequest request,
        CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _monetizationService.UpdateCreatorMonetizationSettingsAsync(_currentUser.UserId.Value, request, ct);
        if (result.IsFailure) return BadRequest(new { error = result.Error });
        return Ok(result.Value);
    }

    /// <summary>
    /// Subscribe to a podcast show
    /// </summary>
    [HttpPost("podcasts/{id:guid}/subscribe")]
    public async Task<IActionResult> SubscribeToPodcast(Guid id, CancellationToken ct)
    {
        var result = await _socialService.FollowPodcastAsync(id, ct);
        if (result.IsFailure) return BadRequest(new { error = result.Error });
        return Ok(new { message = "Subscribed to podcast." });
    }

    /// <summary>
    /// Unsubscribe from a podcast show
    /// </summary>
    [HttpDelete("podcasts/{id:guid}/subscribe")]
    public async Task<IActionResult> UnsubscribeFromPodcast(Guid id, CancellationToken ct)
    {
        var result = await _socialService.UnfollowPodcastAsync(id, ct);
        if (result.IsFailure) return BadRequest(new { error = result.Error });
        return Ok(new { message = "Unsubscribed from podcast." });
    }
}
