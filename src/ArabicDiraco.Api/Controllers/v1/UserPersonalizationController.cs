using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/users/me")]
[Produces("application/json")]
[Authorize]
public class UserPersonalizationController : ControllerBase
{
    private readonly IUserPersonalizationService _personalizationService;
    private readonly IRecommendationService _recommendationService;
    private readonly IPlaybackSessionService _playbackSessionService;
    private readonly IDeviceAndSessionService _deviceSessionService;
    private readonly IMonetizationService _monetizationService;
    private readonly SocialService _socialService;
    private readonly ICurrentUserService _currentUser;

    public UserPersonalizationController(
        IUserPersonalizationService personalizationService,
        IRecommendationService recommendationService,
        IPlaybackSessionService playbackSessionService,
        IDeviceAndSessionService deviceSessionService,
        IMonetizationService monetizationService,
        SocialService socialService,
        ICurrentUserService currentUser)
    {
        _personalizationService = personalizationService;
        _recommendationService = recommendationService;
        _playbackSessionService = playbackSessionService;
        _deviceSessionService = deviceSessionService;
        _monetizationService = monetizationService;
        _socialService = socialService;
        _currentUser = currentUser;
    }

    [HttpGet("preferences")]
    public async Task<IActionResult> GetPreferences(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var prefs = await _personalizationService.GetPreferencesAsync(_currentUser.UserId.Value, ct);
        return Ok(prefs);
    }

    [HttpPut("preferences")]
    public async Task<IActionResult> UpdatePreferences([FromBody] UpdateUserPreferenceRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var prefs = await _personalizationService.UpdatePreferencesAsync(_currentUser.UserId.Value, request, ct);
        return Ok(prefs);
    }

    [HttpGet("interests")]
    public async Task<IActionResult> GetInterests(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var interests = await _personalizationService.GetInterestsAsync(_currentUser.UserId.Value, ct);
        return Ok(interests);
    }

    [HttpPut("interests")]
    public async Task<IActionResult> UpdateInterests([FromBody] UpdateUserInterestsRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var interests = await _personalizationService.UpdateInterestsAsync(_currentUser.UserId.Value, request, ct);
        return Ok(interests);
    }

    [HttpPost("onboarding/complete")]
    public async Task<IActionResult> CompleteOnboarding([FromBody] CompleteOnboardingRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _personalizationService.CompleteOnboardingAsync(_currentUser.UserId.Value, request, ct);
        if (result.IsFailure) return BadRequest(new { error = result.Error });
        return Ok(new { message = "Onboarding completed successfully." });
    }

    [HttpGet("notification-preferences")]
    public async Task<IActionResult> GetNotificationPreferences(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var prefs = await _personalizationService.GetNotificationPreferencesAsync(_currentUser.UserId.Value, ct);
        return Ok(prefs);
    }

    [HttpPut("notification-preferences")]
    public async Task<IActionResult> UpdateNotificationPreferences([FromBody] UpdateNotificationPreferenceRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var prefs = await _personalizationService.UpdateNotificationPreferencesAsync(_currentUser.UserId.Value, request, ct);
        return Ok(prefs);
    }

    [HttpDelete]
    public async Task<IActionResult> DeleteAccount(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _personalizationService.AnonymizeAndScheduleDeletionAsync(_currentUser.UserId.Value, ct);
        if (result.IsFailure) return BadRequest(new { error = result.Error });
        return Ok(new { message = "Account successfully scheduled for deletion and anonymized." });
    }

    [HttpPost("export")]
    public async Task<IActionResult> ExportPersonalData(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var export = await _personalizationService.ExportUserDataAsync(_currentUser.UserId.Value, ct);
        return Ok(export);
    }

    [HttpGet("following/feed")]
    public async Task<IActionResult> GetFollowingFeed([FromQuery] int limit = 20, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var feed = await _recommendationService.GetFollowingFeedAsync(_currentUser.UserId.Value, limit, ct);
        return Ok(feed);
    }

    [HttpPut("playback/{mediaId:guid}")]
    [HttpPost("playback/{mediaId:guid}")]
    public async Task<IActionResult> UpdatePlaybackPosition(Guid mediaId, [FromBody] PlaybackProgressUpdateRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var adjusted = request with { MediaId = mediaId };
        var result = await _playbackSessionService.UpdatePlaybackProgressAsync(_currentUser.UserId.Value, adjusted, ct);
        if (result.IsFailure) return BadRequest(new { error = result.Error });
        return Ok(new { message = "Playback progress recorded." });
    }

    [HttpGet("sessions")]
    public async Task<IActionResult> GetSessions(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var sessions = await _deviceSessionService.GetUserSessionsAsync(_currentUser.UserId.Value, null, ct);
        return Ok(sessions);
    }

    [HttpDelete("sessions/{id:guid}")]
    public async Task<IActionResult> RevokeSession(Guid id, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _deviceSessionService.RevokeSessionAsync(_currentUser.UserId.Value, id, ct);
        if (result.IsFailure) return BadRequest(new { error = result.Error });
        return NoContent();
    }

    [HttpPost("sessions/revoke-all")]
    public async Task<IActionResult> RevokeAllOtherSessions([FromBody] RevokeAllSessionsRequest? request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _deviceSessionService.RevokeAllSessionsExceptCurrentAsync(_currentUser.UserId.Value, request?.CurrentRefreshToken, ct);
        if (result.IsFailure) return BadRequest(new { error = result.Error });
        return Ok(new { message = "All other sessions have been revoked." });
    }

    [HttpGet("subscriptions")]
    public async Task<IActionResult> GetSubscriptions(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var subs = await _monetizationService.GetUserSubscriptionsAsync(_currentUser.UserId.Value, ct);
        return Ok(subs);
    }

    [HttpGet("podcast-subscriptions")]
    public async Task<IActionResult> GetPodcastSubscriptions(CancellationToken ct)
    {
        var following = await _socialService.GetFollowingAsync(ct);
        return Ok(following.Podcasts);
    }
}
