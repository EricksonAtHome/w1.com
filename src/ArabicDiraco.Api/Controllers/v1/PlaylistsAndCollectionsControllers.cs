using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Services;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/playlists")]
[Produces("application/json")]
public class PlaylistsController : ControllerBase
{
    private readonly PlaylistAndCollectionService _service;

    public PlaylistsController(PlaylistAndCollectionService service)
    {
        _service = service;
    }

    /// <summary>
    /// List playlists for user or public
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetPlaylists([FromQuery] Guid? userId, CancellationToken ct)
    {
        var playlists = await _service.GetUserPlaylistsAsync(userId, ct);
        return Ok(playlists);
    }

    /// <summary>
    /// Get playlist by ID with all tracks
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetPlaylist(Guid id, CancellationToken ct)
    {
        var result = await _service.GetPlaylistByIdAsync(id, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Create new playlist
    /// </summary>
    [Authorize]
    [HttpPost]
    public async Task<IActionResult> CreatePlaylist([FromBody] CreatePlaylistRequest request, CancellationToken ct)
    {
        var result = await _service.CreatePlaylistAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return CreatedAtAction(nameof(GetPlaylist), new { id = result.Value.Id }, result.Value);
    }

    /// <summary>
    /// Update/rename playlist
    /// </summary>
    [Authorize]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdatePlaylist(Guid id, [FromBody] UpdatePlaylistRequest request, CancellationToken ct)
    {
        var result = await _service.UpdatePlaylistAsync(id, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Delete playlist
    /// </summary>
    [Authorize]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeletePlaylist(Guid id, CancellationToken ct)
    {
        var result = await _service.DeletePlaylistAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return NoContent();
    }

    /// <summary>
    /// Add track/episode to playlist
    /// </summary>
    [Authorize]
    [HttpPost("{id:guid}/items")]
    [HttpPost("{id:guid}/audio")]
    public async Task<IActionResult> AddItem(Guid id, [FromBody] AddPlaylistItemRequest request, CancellationToken ct)
    {
        var result = await _service.AddPlaylistItemAsync(id, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = "Item added to playlist." });
    }

    /// <summary>
    /// Remove item from playlist
    /// </summary>
    [Authorize]
    [HttpDelete("{id:guid}/items/{itemId:guid}")]
    public async Task<IActionResult> RemoveItem(Guid id, Guid itemId, CancellationToken ct)
    {
        var result = await _service.RemovePlaylistItemAsync(id, itemId, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return NoContent();
    }

    /// <summary>
    /// Reorder items in playlist
    /// </summary>
    [Authorize]
    [HttpPut("{id:guid}/reorder")]
    public async Task<IActionResult> ReorderItems(Guid id, [FromBody] ReorderItemsRequest request, CancellationToken ct)
    {
        var result = await _service.ReorderPlaylistItemsAsync(id, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = "Playlist reordered successfully." });
    }
}

[ApiController]
[Route("api/v1/collections")]
[Produces("application/json")]
public class CollectionsController : ControllerBase
{
    private readonly PlaylistAndCollectionService _service;

    public CollectionsController(PlaylistAndCollectionService service)
    {
        _service = service;
    }

    /// <summary>
    /// List collections for user or public
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetCollections([FromQuery] Guid? userId, CancellationToken ct)
    {
        var collections = await _service.GetUserCollectionsAsync(userId, ct);
        return Ok(collections);
    }

    /// <summary>
    /// Get collection by ID with all media items
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetCollection(Guid id, CancellationToken ct)
    {
        var result = await _service.GetCollectionByIdAsync(id, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Create new multi-media collection
    /// </summary>
    [Authorize]
    [HttpPost]
    public async Task<IActionResult> CreateCollection([FromBody] CreateCollectionRequest request, CancellationToken ct)
    {
        var result = await _service.CreateCollectionAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return CreatedAtAction(nameof(GetCollection), new { id = result.Value.Id }, result.Value);
    }

    /// <summary>
    /// Update/edit collection
    /// </summary>
    [Authorize]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateCollection(Guid id, [FromBody] UpdateCollectionRequest request, CancellationToken ct)
    {
        var result = await _service.UpdateCollectionAsync(id, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Delete collection
    /// </summary>
    [Authorize]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteCollection(Guid id, CancellationToken ct)
    {
        var result = await _service.DeleteCollectionAsync(id, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return NoContent();
    }

    /// <summary>
    /// Add media item (article, book, podcast, audio) to collection
    /// </summary>
    [Authorize]
    [HttpPost("{id:guid}/items")]
    public async Task<IActionResult> AddItem(Guid id, [FromBody] AddCollectionItemRequest request, CancellationToken ct)
    {
        var result = await _service.AddCollectionItemAsync(id, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { message = "Item added to collection." });
    }

    /// <summary>
    /// Remove item from collection
    /// </summary>
    [Authorize]
    [HttpDelete("{id:guid}/items/{itemId:guid}")]
    public async Task<IActionResult> RemoveItem(Guid id, Guid itemId, CancellationToken ct)
    {
        var result = await _service.RemoveCollectionItemAsync(id, itemId, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return NoContent();
    }
}
