using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ArabicDiraco.Application.Navigation;

namespace ArabicDiraco.Api.Controllers.v1;

/// <summary>The menu bar and footer shared by all DIRACO websites. Checked on <c>site.navigation</c>.</summary>
[ApiController]
[Route("api/v1/navigation")]
[Authorize]
[EnableRateLimiting("cms")]
[TypeFilter(typeof(CmsExceptionFilter))]
[Produces("application/json")]
public sealed class NavigationController : ControllerBase
{
    private readonly NavigationService _navigation;

    public NavigationController(NavigationService navigation) => _navigation = navigation;

    [HttpGet]
    public async Task<ActionResult<NavigationAdminDto>> Get(CancellationToken ct) => await _navigation.GetAdminAsync(ct);

    /// <summary>Replaces the whole document. <c>revision</c> must be the one that was read; otherwise 409.</summary>
    [HttpPut]
    public async Task<ActionResult<NavigationAdminDto>> Update([FromBody] NavigationUpdateInput input, CancellationToken ct) =>
        await _navigation.UpdateAsync(input, ct);
}

/// <summary>What one website shows in its menu bar and footer. Called by the websites' servers, which cache answers.</summary>
[ApiController]
[Route("api/v1/navigation/public")]
[AllowAnonymous]
[EnableRateLimiting("resolve")]
[TypeFilter(typeof(CmsExceptionFilter))]
[Produces("application/json")]
public sealed class PublicNavigationController : ControllerBase
{
    private readonly NavigationService _navigation;

    public PublicNavigationController(NavigationService navigation) => _navigation = navigation;

    /// <param name="site"><c>main</c> for the main website, or a product key.</param>
    /// <param name="lang">Two-letter language of the labels; English when missing or not translated.</param>
    [HttpGet]
    public async Task<ActionResult<PublicNavigationDto>> Get([FromQuery] string? site, [FromQuery] string? lang, CancellationToken ct)
    {
        Response.Headers.CacheControl = "public, max-age=30";
        return await _navigation.GetPublicAsync(site, lang, ct);
    }
}
