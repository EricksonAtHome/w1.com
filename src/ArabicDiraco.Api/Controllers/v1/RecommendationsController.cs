using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/recommendations")]
[Produces("application/json")]
public class RecommendationsController : ControllerBase
{
    private readonly IRecommendationService _recommendationService;
    private readonly ICurrentUserService _currentUser;

    public RecommendationsController(
        IRecommendationService recommendationService,
        ICurrentUserService currentUser)
    {
        _recommendationService = recommendationService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Get personalized recommendations with explainability reasons
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetRecommendations([FromQuery] int limit = 20, CancellationToken ct = default)
    {
        var recommendations = await _recommendationService.GetRecommendationsAsync(_currentUser.UserId, limit, ct);
        return Ok(recommendations);
    }

    /// <summary>
    /// Dismiss a recommended content item (never recommend it to the user again)
    /// </summary>
    [Authorize]
    [HttpPost("{id:guid}/dismiss")]
    public async Task<IActionResult> DismissRecommendation(
        Guid id,
        [FromQuery] ContentType type = ContentType.NewsArticle,
        [FromQuery] string? reason = null,
        CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _recommendationService.DismissRecommendationAsync(_currentUser.UserId.Value, type, id, reason, ct);
        if (result.IsFailure) return BadRequest(new { error = result.Error });
        return Ok(new { message = "Content item dismissed from future recommendations." });
    }
}
