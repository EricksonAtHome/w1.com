using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("oauth")]
[Produces("application/json")]
public class OAuthController : ControllerBase
{
    private readonly IOAuthService _oauthService;
    private readonly ICurrentUserService _currentUser;

    public OAuthController(IOAuthService oauthService, ICurrentUserService currentUser)
    {
        _oauthService = oauthService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// OAuth 2.0 Authorization Endpoint (Inspects requested client and scopes).
    /// </summary>
    [HttpGet("authorize")]
    public IActionResult Authorize([FromQuery] OAuthAuthorizeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ClientId) || string.IsNullOrWhiteSpace(request.RedirectUri))
        {
            return BadRequest(new { error = "invalid_request", error_description = "client_id and redirect_uri are required." });
        }

        // Return prompt for consent screen
        return Ok(new
        {
            clientId = request.ClientId,
            redirectUri = request.RedirectUri,
            scope = request.Scope,
            state = request.State,
            codeChallenge = request.CodeChallenge,
            codeChallengeMethod = request.CodeChallengeMethod,
            message = "Please review and grant permissions to the requesting application."
        });
    }

    /// <summary>
    /// OAuth 2.0 User Consent Submission (Issues authorization code upon approval).
    /// </summary>
    [HttpPost("authorize")]
    [Authorize]
    public async Task<IActionResult> SubmitConsent([FromBody] OAuthConsentRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var response = await _oauthService.ProcessAuthorizationConsentAsync(_currentUser.UserId.Value, request, ct);

        if (!string.IsNullOrEmpty(response.Error))
        {
            return BadRequest(new { error = response.Error, error_description = response.ErrorDescription });
        }

        return Ok(response);
    }

    /// <summary>
    /// OAuth 2.0 Token Endpoint (Handles authorization_code, refresh_token, and client_credentials).
    /// </summary>
    [HttpPost("token")]
    public async Task<IActionResult> Token(CancellationToken ct)
    {
        OAuthTokenRequest? request = null;

        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync(ct);
            request = new OAuthTokenRequest(
                GrantType: form["grant_type"].ToString(),
                Code: form["code"].ToString(),
                RedirectUri: form["redirect_uri"].ToString(),
                ClientId: form["client_id"].ToString(),
                ClientSecret: form["client_secret"].ToString(),
                CodeVerifier: form["code_verifier"].ToString(),
                RefreshToken: form["refresh_token"].ToString(),
                Scope: form["scope"].ToString()
            );
        }
        else
        {
            request = await Request.ReadFromJsonAsync<OAuthTokenRequest>(cancellationToken: ct);
        }

        if (string.IsNullOrWhiteSpace(request?.GrantType))
        {
            return BadRequest(new { error = "invalid_request", error_description = "grant_type is required." });
        }

        var response = await _oauthService.ExchangeTokenAsync(request, ct);
        return Ok(response);
    }

    /// <summary>
    /// OAuth 2.0 Revocation Endpoint (RFC 7009).
    /// </summary>
    [HttpPost("revoke")]
    public async Task<IActionResult> Revoke(CancellationToken ct)
    {
        OAuthRevokeRequest? request = null;

        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync(ct);
            request = new OAuthRevokeRequest(
                Token: form["token"].ToString(),
                TokenTypeHint: form["token_type_hint"].ToString(),
                ClientId: form["client_id"].ToString(),
                ClientSecret: form["client_secret"].ToString()
            );
        }
        else
        {
            request = await Request.ReadFromJsonAsync<OAuthRevokeRequest>(cancellationToken: ct);
        }

        if (string.IsNullOrWhiteSpace(request?.Token))
        {
            return BadRequest(new { error = "invalid_request", error_description = "token is required." });
        }

        await _oauthService.RevokeTokenAsync(request, ct);
        return Ok(new { success = true });
    }
}
