using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/saved")]
[Authorize]
[Produces("application/json")]
public class SavedController : ControllerBase
{
    private readonly SocialService _socialService;

    public SavedController(SocialService socialService)
    {
        _socialService = socialService;
    }

    /// <summary>
    /// Get saved items for authenticated user
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetSaved(
        [FromQuery] ContentType? type,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _socialService.GetSavedItemsAsync(type, page, pageSize, ct);
        return Ok(result);
    }

    /// <summary>
    /// Bookmark/save a content item
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> SaveItem([FromBody] CreateSavedItemRequest request, CancellationToken ct)
    {
        var result = await _socialService.SaveItemAsync(request.ContentType, request.ContentId, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Remove saved item by bookmark ID
    /// </summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> UnsaveItem(Guid id, CancellationToken ct)
    {
        var result = await _socialService.UnsaveItemAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return NoContent();
    }

    /// <summary>
    /// Remove saved item by content type and ID
    /// </summary>
    [HttpDelete]
    public async Task<IActionResult> UnsaveByContent(
        [FromQuery] ContentType type,
        [FromQuery] Guid contentId,
        CancellationToken ct)
    {
        var result = await _socialService.UnsaveByContentAsync(type, contentId, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return NoContent();
    }
}
