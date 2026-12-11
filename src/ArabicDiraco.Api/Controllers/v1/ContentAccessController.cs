using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/content")]
[Produces("application/json")]
public class ContentAccessController : ControllerBase
{
    private readonly IContentAccessService _contentAccessService;
    private readonly IAnalyticsPipelineService _analyticsPipelineService;
    private readonly ICurrentUserService _currentUser;

    public ContentAccessController(
        IContentAccessService contentAccessService,
        IAnalyticsPipelineService analyticsPipelineService,
        ICurrentUserService currentUser)
    {
        _contentAccessService = contentAccessService;
        _analyticsPipelineService = analyticsPipelineService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Check content access rights and entitlement evaluation for current user or guest
    /// </summary>
    [HttpGet("{type}/{id:guid}/access")]
    public async Task<IActionResult> CheckAccess(ContentType type, Guid id, CancellationToken ct)
    {
        var result = await _contentAccessService.CheckAccessAsync(_currentUser.UserId, type, id, ct);
        return Ok(result);
    }

    /// <summary>
    /// Track a content share event and get updated share count
    /// </summary>
    [HttpPost("{type}/{id:guid}/share")]
    public async Task<IActionResult> ShareContent(
        ContentType type,
        Guid id,
        [FromBody] ShareContentRequest? request,
        CancellationToken ct)
    {
        var totalShares = await _analyticsPipelineService.RecordShareAsync(type, id, request?.TargetPlatform, ct);
        return Ok(new ShareContentResultDto(id, type, totalShares));
    }
}
