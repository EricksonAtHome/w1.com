using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/home")]
[EnableRateLimiting("public")]
[Produces("application/json")]
public class HomeController : ControllerBase
{
    private readonly IRecommendationService _recommendationService;
    private readonly ICurrentUserService _currentUser;

    public HomeController(
        IRecommendationService recommendationService,
        ICurrentUserService currentUser)
    {
        _recommendationService = recommendationService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Get unified home feed with 11 rich sections (Hero, Breaking, Continue, For You, Trending, Popular Podcasts, New Audio, Editor Picks, Audiobooks, Featured Creators, Daily Briefing)
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<HomeFeedDto>> GetHomeFeed(CancellationToken ct = default)
    {
        var feed = await _recommendationService.GetHomeFeedAsync(_currentUser.UserId, ct);
        return Ok(feed);
    }
}
