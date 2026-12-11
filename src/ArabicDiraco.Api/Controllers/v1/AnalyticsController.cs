using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1")]
[Produces("application/json")]
public class AnalyticsController : ControllerBase
{
    private readonly IAnalyticsPipelineService _analyticsPipelineService;
    private readonly ICurrentUserService _currentUser;

    public AnalyticsController(
        IAnalyticsPipelineService analyticsPipelineService,
        ICurrentUserService currentUser)
    {
        _analyticsPipelineService = analyticsPipelineService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Ingest content consumption and interaction events asynchronously
    /// </summary>
    [HttpPost("analytics/events")]
    public async Task<IActionResult> IngestEvent([FromBody] IngestAnalyticsEventRequest request, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var ua = Request.Headers["User-Agent"].ToString();

        await _analyticsPipelineService.IngestEventAsync(_currentUser.UserId, request, ip, ua, ct);
        return Accepted(new { status = "accepted" });
    }

    /// <summary>
    /// Get detailed performance analytics for a specific content item with creator isolation
    /// </summary>
    [Authorize]
    [HttpGet("creators/me/content/{id:guid}/analytics")]
    public async Task<IActionResult> GetContentAnalytics(
        Guid id,
        [FromQuery] ContentType type = ContentType.NewsArticle,
        CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var result = await _analyticsPipelineService.GetContentAnalyticsAsync(_currentUser.UserId.Value, type, id, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Get detailed performance analytics for a specific typed content item with creator isolation
    /// </summary>
    [Authorize]
    [HttpGet("creators/me/content/{type}/{id:guid}/analytics")]
    public async Task<IActionResult> GetTypedContentAnalytics(
        ContentType type,
        Guid id,
        CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var result = await _analyticsPipelineService.GetContentAnalyticsAsync(_currentUser.UserId.Value, type, id, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Get platform-wide retention, active user (DAU/WAU/MAU), and engagement metrics
    /// </summary>
    [Authorize(Policy = "AdminOnly")]
    [HttpGet("admin/analytics")]
    public async Task<IActionResult> GetAdminPlatformAnalytics(CancellationToken ct)
    {
        var report = await _analyticsPipelineService.GetPlatformAnalyticsAsync(ct);
        return Ok(report);
    }
}
