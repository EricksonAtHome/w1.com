using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/developers")]
[Produces("application/json")]
[Authorize]
public class DevelopersController : ControllerBase
{
    private readonly IDeveloperAccountService _accountService;
    private readonly IDeveloperApplicationService _appService;
    private readonly IApiKeyService _apiKeyService;
    private readonly IApiUsageService _usageService;
    private readonly IPartnerService _partnerService;
    private readonly ICurrentUserService _currentUser;

    public DevelopersController(
        IDeveloperAccountService accountService,
        IDeveloperApplicationService appService,
        IApiKeyService apiKeyService,
        IApiUsageService usageService,
        IPartnerService partnerService,
        ICurrentUserService currentUser)
    {
        _accountService = accountService;
        _appService = appService;
        _apiKeyService = apiKeyService;
        _usageService = usageService;
        _partnerService = partnerService;
        _currentUser = currentUser;
    }

    [HttpGet("me")]
    public async Task<IActionResult> GetMyAccount(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var account = await _accountService.GetMyAccountAsync(_currentUser.UserId.Value, ct);
        if (account == null)
        {
            return NotFound(new { success = false, error = new { code = "DEVELOPER_ACCOUNT_NOT_FOUND", message = "No developer account found for this user." } });
        }
        return Ok(account);
    }

    [HttpPost]
    public async Task<IActionResult> CreateAccount([FromBody] CreateDeveloperAccountRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var account = await _accountService.CreateAccountAsync(_currentUser.UserId.Value, request, ct);
        await _usageService.LogAuditAsync(account.Id, null, "DEVELOPER_ACCOUNT_CREATED", $"Registered developer profile: {account.DisplayName}", HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return CreatedAtAction(nameof(GetMyAccount), account);
    }

    [HttpPut("me")]
    public async Task<IActionResult> UpdateAccount([FromBody] UpdateDeveloperAccountRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var account = await _accountService.UpdateAccountAsync(_currentUser.UserId.Value, request, ct);
        await _usageService.LogAuditAsync(account.Id, null, "DEVELOPER_ACCOUNT_UPDATED", "Updated developer profile information", HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(account);
    }

    [HttpGet("me/apps")]
    public async Task<IActionResult> GetMyApplications(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var apps = await _appService.GetMyApplicationsAsync(_currentUser.UserId.Value, ct);
        return Ok(apps);
    }

    [HttpPost("me/apps")]
    public async Task<IActionResult> CreateApplication([FromBody] CreateDeveloperApplicationRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var response = await _appService.CreateApplicationAsync(_currentUser.UserId.Value, request, ct);
        await _usageService.LogAuditAsync(response.Application.DeveloperAccountId, response.Application.Id, "APPLICATION_CREATED", $"Created application: {response.Application.Name}", HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return CreatedAtAction(nameof(GetApplicationById), new { id = response.Application.Id }, response);
    }

    [HttpGet("me/apps/{id}")]
    public async Task<IActionResult> GetApplicationById(Guid id, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var app = await _appService.GetApplicationByIdAsync(_currentUser.UserId.Value, id, ct);
        return Ok(app);
    }

    [HttpPut("me/apps/{id}")]
    public async Task<IActionResult> UpdateApplication(Guid id, [FromBody] UpdateDeveloperApplicationRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var app = await _appService.UpdateApplicationAsync(_currentUser.UserId.Value, id, request, ct);
        await _usageService.LogAuditAsync(app.DeveloperAccountId, app.Id, "APPLICATION_UPDATED", $"Updated application: {app.Name}", HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(app);
    }

    [HttpDelete("me/apps/{id}")]
    public async Task<IActionResult> DeleteApplication(Guid id, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var success = await _appService.DeleteApplicationAsync(_currentUser.UserId.Value, id, ct);
        if (!success) return NotFound();

        return Ok(new { success = true, message = "Application suspended and marked as deleted." });
    }

    [HttpPost("me/apps/{id}/rotate-secret")]
    public async Task<IActionResult> RotateClientSecret(Guid id, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var response = await _appService.RotateClientSecretAsync(_currentUser.UserId.Value, id, ct);
        return Ok(response);
    }

    [HttpPost("me/apps/{id}/keys")]
    public async Task<IActionResult> CreateApiKey(Guid id, [FromBody] CreateApiKeyRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var response = await _apiKeyService.CreateApiKeyAsync(_currentUser.UserId.Value, id, request, ct);
        return Ok(response);
    }

    [HttpDelete("me/apps/{id}/keys/{keyId}")]
    public async Task<IActionResult> RevokeApiKey(Guid id, Guid keyId, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var success = await _apiKeyService.RevokeApiKeyAsync(_currentUser.UserId.Value, id, keyId, ct);
        if (!success) return NotFound();

        return Ok(new { success = true, message = "API key revoked." });
    }

    [HttpGet("me/analytics")]
    public async Task<IActionResult> GetAnalytics([FromQuery] string? period, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var analytics = await _usageService.GetAnalyticsAsync(_currentUser.UserId.Value, period ?? "7d", ct);
        return Ok(analytics);
    }

    [HttpGet("me/usage")]
    public async Task<IActionResult> GetUsage(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var usage = await _usageService.GetUsageSummaryAsync(_currentUser.UserId.Value, ct);
        return Ok(usage);
    }

    [HttpGet("me/audit-logs")]
    public async Task<IActionResult> GetAuditLogs(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var logs = await _usageService.GetAuditLogsAsync(_currentUser.UserId.Value, ct);
        return Ok(logs);
    }

    [HttpPost("me/partner-access")]
    public async Task<IActionResult> RequestPartnerAccess([FromBody] CreatePartnerApplicationRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var partnerApp = await _partnerService.RequestPartnerAccessAsync(_currentUser.UserId.Value, request, ct);
        return Ok(partnerApp);
    }
}
