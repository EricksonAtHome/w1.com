using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/creators")]
[Produces("application/json")]
public class CreatorsController : ControllerBase
{
    private readonly CreatorService _creatorService;
    private readonly AnalyticsService _analyticsService;
    private readonly MediaService _mediaService;
    private readonly SocialService _socialService;
    private readonly ICurrentUserService _currentUser;

    public CreatorsController(
        CreatorService creatorService,
        AnalyticsService analyticsService,
        MediaService mediaService,
        SocialService socialService,
        ICurrentUserService currentUser)
    {
        _creatorService = creatorService;
        _analyticsService = analyticsService;
        _mediaService = mediaService;
        _socialService = socialService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// List creators with search, verification filter, and pagination
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetCreators(
        [FromQuery] string? query,
        [FromQuery] bool? isVerifiedOnly,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _creatorService.GetCreatorsAsync(query, isVerifiedOnly, page, pageSize, ct);
        return Ok(result);
    }

    /// <summary>
    /// Get current creator profile
    /// </summary>
    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> GetMe(CancellationToken ct)
    {
        var result = await _creatorService.GetMeAsync(ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Get current creator storage quota and usage
    /// </summary>
    [Authorize]
    [HttpGet("me/storage")]
    public async Task<IActionResult> GetMyStorage(
        [FromServices] IStorageQuotaService storageQuotaService,
        CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized(new { error = "User not authenticated." });

        var usage = await storageQuotaService.GetCreatorStorageUsageAsync(_currentUser.UserId.Value, ct);
        return Ok(new CreatorStorageDto(usage.UsedBytes, usage.LimitBytes, usage.RemainingBytes));
    }

    /// <summary>
    /// Export creator metadata and content portfolio
    /// </summary>
    [Authorize]
    [HttpGet("me/export")]
    public async Task<IActionResult> ExportMyData(
        [FromServices] ICreatorExportService exportService,
        CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized(new { error = "User not authenticated." });

        var export = await exportService.ExportCreatorDataAsync(_currentUser.UserId.Value, ct);
        return Ok(export);
    }

    /// <summary>
    /// Update current creator profile
    /// </summary>
    [Authorize]
    [HttpPut("me")]
    public async Task<IActionResult> UpdateMe([FromBody] UpdateCreatorProfileRequest request, CancellationToken ct)
    {
        var result = await _creatorService.UpdateMyProfileAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Request creator verification
    /// </summary>
    [Authorize]
    [HttpPost("me/verification")]
    public async Task<IActionResult> RequestVerification([FromBody] RequestVerificationRequest? request, CancellationToken ct)
    {
        var result = await _creatorService.RequestVerificationAsync(request?.Notes, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { success = true, message = "Verification requested successfully." });
    }

    /// <summary>
    /// Creator dashboard metrics and stats
    /// </summary>
    [Authorize]
    [HttpGet("me/dashboard")]
    public async Task<IActionResult> GetMyDashboard(CancellationToken ct)
    {
        var result = await _creatorService.GetCreatorDashboardAsync(ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Creator content list across all media types
    /// </summary>
    [Authorize]
    [HttpGet("me/content")]
    public async Task<IActionResult> GetMyContent(
        [FromQuery] string? type,
        [FromQuery] string? status,
        [FromQuery] DateTime? date,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _creatorService.GetCreatorContentAsync(type, status, date, search, page, pageSize, ct);
        return Ok(result);
    }

    /// <summary>
    /// Follow a creator
    /// </summary>
    [Authorize]
    [HttpPost("{id:guid}/follow")]
    public async Task<IActionResult> FollowCreator(Guid id, CancellationToken ct)
    {
        var result = await _socialService.FollowCreatorAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { success = true, message = "Creator followed successfully." });
    }

    /// <summary>
    /// Unfollow a creator
    /// </summary>
    [Authorize]
    [HttpDelete("{id:guid}/follow")]
    public async Task<IActionResult> UnfollowCreator(Guid id, CancellationToken ct)
    {
        var result = await _socialService.UnfollowCreatorAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return NoContent();
    }

    /// <summary>
    /// Get creator followers
    /// </summary>
    [HttpGet("{id:guid}/followers")]
    public async Task<IActionResult> GetCreatorFollowers(Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var result = await _socialService.GetCreatorFollowersAsync(id, page, pageSize, ct);
        return Ok(result);
    }

    /// <summary>
    /// Creator media library (uploaded files, processing status, audio, images, published, failed)
    /// </summary>
    [Authorize]
    [HttpGet("me/media")]
    public async Task<IActionResult> GetMyMedia(
        [FromQuery] MediaType? mediaType,
        [FromQuery] MediaStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized(new { success = false, error = new { code = "UNAUTHORIZED", message = "User must be authenticated." } });

        var result = await _mediaService.GetCreatorMediaLibraryAsync(_currentUser.UserId.Value, mediaType, status, page, pageSize, ct);
        return Ok(result);
    }

    /// <summary>
    /// Podcast, audio listener, and comprehensive platform analytics for current creator with time window
    /// </summary>
    [Authorize]
    [HttpGet("me/analytics")]
    public async Task<IActionResult> GetMyAnalytics(
        [FromServices] IAnalyticsPipelineService analyticsPipelineService,
        [FromQuery] string period = "30d",
        CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized(new { success = false, error = new { code = "UNAUTHORIZED", message = "User must be authenticated." } });

        var pipeline = await analyticsPipelineService.GetCreatorAnalyticsAsync(_currentUser.UserId.Value, period, ct);
        var stats = await _mediaService.GetCreatorAnalyticsAsync(_currentUser.UserId.Value, ct);

        return Ok(new
        {
            creatorId = pipeline.CreatorId,
            period = pipeline.Period,
            totalPlays = Math.Max(pipeline.Plays, stats.TotalPlays),
            uniqueListeners = Math.Max(pipeline.Listeners, stats.UniqueListeners),
            completionRate = pipeline.CompletionRate > 0 ? pipeline.CompletionRate : stats.CompletionRate,
            totalListeningHours = stats.TotalListeningHours,
            views = pipeline.Views,
            listeners = pipeline.Listeners,
            plays = pipeline.Plays,
            followers = pipeline.Followers,
            saves = pipeline.Saves,
            likes = pipeline.Likes,
            comments = pipeline.Comments,
            subscriberCount = pipeline.SubscriberCount,
            revenue = pipeline.Revenue,
            topContent = pipeline.TopContent
        });
    }

    /// <summary>
    /// Retrieve creator profile by username, handle, or user ID
    /// </summary>
    [HttpGet("{identifier}")]
    public async Task<IActionResult> GetProfile(string identifier, CancellationToken ct)
    {
        var result = await _creatorService.GetCreatorProfileByUsernameAsync(identifier, ct);
        if (result.IsSuccess)
            return Ok(result.Value);

        var fallback = await _creatorService.GetProfileByHandleOrUserIdAsync(identifier, ct);
        if (fallback.IsFailure)
            return NotFound(new { error = fallback.Error });

        return Ok(fallback.Value);
    }

    /// <summary>
    /// Create or update authenticated user's creator profile
    /// </summary>
    [Authorize]
    [HttpPost("profile")]
    public async Task<IActionResult> UpsertProfile([FromBody] UpsertCreatorProfileRequest request, CancellationToken ct)
    {
        var result = await _creatorService.UpsertCreatorProfileAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Get creator performance analytics by user ID
    /// </summary>
    [Authorize]
    [HttpGet("{creatorUserId:guid}/analytics")]
    public async Task<IActionResult> GetCreatorAnalytics(Guid creatorUserId, CancellationToken ct)
    {
        var result = await _analyticsService.GetCreatorAnalyticsAsync(creatorUserId, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }
}

[ApiController]
[Route("api/v1/news")]
[Produces("application/json")]
public class NewsController : ControllerBase
{
    private readonly NewsService _newsService;

    public NewsController(NewsService newsService)
    {
        _newsService = newsService;
    }

    /// <summary>
    /// Get published news articles with filtering, sorting, and pagination
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetNews([FromQuery] ArticleFilterRequest filter, CancellationToken ct)
    {
        var result = await _newsService.GetArticlesAsync(filter, ct);
        return Ok(result);
    }

    /// <summary>
    /// Get breaking news headlines
    /// </summary>
    [HttpGet("breaking")]
    public async Task<IActionResult> GetBreakingNews([FromQuery] int limit = 10, CancellationToken ct = default)
    {
        var result = await _newsService.GetBreakingNewsAsync(limit, ct);
        return Ok(result);
    }

    /// <summary>
    /// Get featured top editorial stories
    /// </summary>
    [HttpGet("featured")]
    public async Task<IActionResult> GetFeaturedNews(CancellationToken ct)
    {
        var filter = new ArticleFilterRequest(null, null, null, BreakingOnly: null, FeaturedOnly: true, ProfessionalOnly: true, Status: null, Page: 1, PageSize: 10);
        var result = await _newsService.GetArticlesAsync(filter, ct);
        return Ok(result.Items);
    }

    /// <summary>
    /// Get article details by slug or ID
    /// </summary>
    [HttpGet("{identifier}")]
    public async Task<IActionResult> GetArticle(string identifier, CancellationToken ct)
    {
        var result = await _newsService.GetBySlugOrIdAsync(identifier, trackView: true, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Create professional news article (Editor, Admin) or submit article for moderation (User, Creator)
    /// </summary>
    [Authorize]
    [HttpPost]
    public async Task<IActionResult> CreateArticle([FromBody] CreateArticleRequest request, CancellationToken ct)
    {
        var result = await _newsService.CreateArticleAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return CreatedAtAction(nameof(GetArticle), new { identifier = result.Value.Slug }, result.Value);
    }

    /// <summary>
    /// Update existing article
    /// </summary>
    [Authorize]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateArticle(Guid id, [FromBody] UpdateArticleRequest request, CancellationToken ct)
    {
        var result = await _newsService.UpdateArticleAsync(id, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Editorial workflow transition (Submit -> Review -> Approve -> Publish -> Archive)
    /// </summary>
    [Authorize(Roles = "Editor,Admin,SuperAdmin")]
    [HttpPost("{id:guid}/review")]
    public async Task<IActionResult> ReviewArticle(Guid id, [FromBody] ReviewArticleRequest request, CancellationToken ct)
    {
        var result = await _newsService.ReviewArticleAsync(id, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Delete article
    /// </summary>
    [Authorize]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteArticle(Guid id, CancellationToken ct)
    {
        var result = await _newsService.DeleteArticleAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return NoContent();
    }
}

[ApiController]
[Route("api/v1/articles")]
[Produces("application/json")]
public class ArticlesController : ControllerBase
{
    private readonly NewsService _newsService;

    public ArticlesController(NewsService newsService)
    {
        _newsService = newsService;
    }

    /// <summary>
    /// Submit user/creator article for editorial review
    /// </summary>
    [Authorize]
    [HttpPost]
    public async Task<IActionResult> SubmitArticle([FromBody] CreateArticleRequest request, CancellationToken ct)
    {
        // Force user-submitted article flag
        var userArticleRequest = request with { IsProfessionalNews = false, IsBreakingNews = false, IsFeatured = false };
        var result = await _newsService.CreateArticleAsync(userArticleRequest, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = "Article submitted for editorial review.", article = result.Value });
    }
}
