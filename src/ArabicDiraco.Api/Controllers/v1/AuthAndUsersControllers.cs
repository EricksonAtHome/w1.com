using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/auth")]
[EnableRateLimiting("auth")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;

    public AuthController(AuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// Register a new user account
    /// </summary>
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var ua = Request.Headers["User-Agent"].ToString();

        var result = await _authService.RegisterAsync(request, ip, ua, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Authenticate user and receive access and refresh tokens
    /// </summary>
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var ua = Request.Headers["User-Agent"].ToString();

        var result = await _authService.LoginAsync(request, ip, ua, ct);
        if (result.IsFailure)
            return Unauthorized(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Rotate and receive a new access token using a valid refresh token
    /// </summary>
    [HttpPost("refresh-token")]
    [HttpPost("refresh")]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest request, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var ua = Request.Headers["User-Agent"].ToString();

        var result = await _authService.RefreshTokenAsync(request.RefreshToken, ip, ua, ct);
        if (result.IsFailure)
            return Unauthorized(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Revoke a refresh token (logout)
    /// </summary>
    [Authorize]
    [HttpPost("revoke-token")]
    [HttpPost("logout")]
    public async Task<IActionResult> RevokeToken([FromBody] RefreshTokenRequest request, CancellationToken ct)
    {
        var result = await _authService.RevokeTokenAsync(request.RefreshToken, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return NoContent();
    }

    /// <summary>
    /// Change password for authenticated user
    /// </summary>
    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, [FromServices] ICurrentUserService currentUserService, CancellationToken ct)
    {
        if (!currentUserService.UserId.HasValue)
            return Unauthorized();

        var result = await _authService.ChangePasswordAsync(currentUserService.UserId.Value, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return NoContent();
    }

    /// <summary>
    /// Request password reset token via email
    /// </summary>
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken ct)
    {
        await _authService.ForgotPasswordAsync(request.Email, ct);
        return Ok(new { message = "If the email is registered, a password reset link has been dispatched." });
    }

    /// <summary>
    /// Reset password using verification token
    /// </summary>
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken ct)
    {
        var result = await _authService.ResetPasswordAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = "Password successfully reset. You may now log in." });
    }

    /// <summary>
    /// Verify email address using confirmation token
    /// </summary>
    [HttpGet("verify-email")]
    public async Task<IActionResult> VerifyEmail([FromQuery] string token, CancellationToken ct)
    {
        var result = await _authService.VerifyEmailAsync(token, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = "Email confirmed successfully." });
    }

    /// <summary>
    /// Get current authenticated user details
    /// </summary>
    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> GetMe([FromServices] ICurrentUserService currentUserService, CancellationToken ct)
    {
        if (!currentUserService.UserId.HasValue)
            return Unauthorized();

        var result = await _authService.GetMeAsync(currentUserService.UserId.Value, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }
}

[ApiController]
[Route("api/v1/users")]
[Produces("application/json")]
public class UsersController : ControllerBase
{
    private readonly AuthService _authService;
    private readonly BookService _bookService;
    private readonly SocialService _socialService;
    private readonly ICurrentUserService _currentUser;

    public UsersController(
        AuthService authService,
        BookService bookService,
        SocialService socialService,
        ICurrentUserService currentUser)
    {
        _authService = authService;
        _bookService = bookService;
        _socialService = socialService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Get current user profile, content, and playlists
    /// </summary>
    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> GetMe(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized();

        var result = await _authService.GetUserProfileDetailAsync(_currentUser.UserId.Value, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Update current user profile
    /// </summary>
    [Authorize]
    [HttpPut("profile")]
    [HttpPut("me")]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized();

        var result = await _authService.UpdateProfileAsync(_currentUser.UserId.Value, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Revoke all active security sessions, refresh tokens, and devices for the authenticated user
    /// </summary>
    [Authorize]
    [HttpPost("me/security/revoke-all")]
    public async Task<IActionResult> RevokeAllSecuritySessions(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized();

        var result = await _authService.RevokeAllSecuritySessionsAsync(_currentUser.UserId.Value, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = "All active security sessions and tokens have been revoked." });
    }

    /// <summary>
    /// Get public user profile by ID with their content and public playlists
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetUserById(Guid id, CancellationToken ct)
    {
        var result = await _authService.GetUserProfileDetailAsync(id, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// View current user's reading history
    /// </summary>
    [Authorize]
    [HttpGet("reading-history")]
    public async Task<IActionResult> GetReadingHistory(CancellationToken ct)
    {
        var history = await _bookService.GetUserReadingHistoryAsync(ct);
        return Ok(history);
    }

    /// <summary>
    /// View current user's audio listening history
    /// </summary>
    [Authorize]
    [HttpGet("listening-history")]
    public async Task<IActionResult> GetListeningHistory(CancellationToken ct)
    {
        var history = await _socialService.GetUserListeningHistoryAsync(ct);
        return Ok(history);
    }

    /// <summary>
    /// Get list of creators, podcasts, and radio stations followed by current user
    /// </summary>
    [Authorize]
    [HttpGet("me/following")]
    public async Task<IActionResult> GetMyFollowing(CancellationToken ct)
    {
        var result = await _socialService.GetFollowingAsync(ct);
        return Ok(result);
    }

    /// <summary>
    /// Get saved items for current user
    /// </summary>
    [Authorize]
    [HttpGet("me/saved")]
    public async Task<IActionResult> GetMySaved(
        [FromQuery] ContentType? type,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _socialService.GetSavedItemsAsync(type, page, pageSize, ct);
        return Ok(result);
    }

    /// <summary>
    /// Get continue listening list
    /// </summary>
    [Authorize]
    [HttpGet("me/continue-listening")]
    public async Task<IActionResult> GetContinueListening([FromQuery] int limit = 10, CancellationToken ct = default)
    {
        var result = await _socialService.GetContinueListeningAsync(limit, ct);
        return Ok(result);
    }

    /// <summary>
    /// Get continue reading list
    /// </summary>
    [Authorize]
    [HttpGet("me/continue-reading")]
    public async Task<IActionResult> GetContinueReading([FromQuery] int limit = 10, CancellationToken ct = default)
    {
        var result = await _socialService.GetContinueReadingAsync(limit, ct);
        return Ok(result);
    }

    /// <summary>
    /// Get reading history list
    /// </summary>
    [Authorize]
    [HttpGet("me/reading-history")]
    public async Task<IActionResult> GetMyReadingHistory([FromQuery] int limit = 20, CancellationToken ct = default)
    {
        var result = await _socialService.GetReadingHistoryAsync(limit, ct);
        return Ok(result);
    }
}
