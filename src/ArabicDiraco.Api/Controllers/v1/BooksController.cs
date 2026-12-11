using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/books")]
[Produces("application/json")]
public class BooksController : ControllerBase
{
    private readonly BookService _bookService;
    private readonly MediaService _mediaService;
    private readonly IStorageService _storageService;
    private readonly ICurrentUserService _currentUser;

    public BooksController(
        BookService bookService,
        MediaService mediaService,
        IStorageService storageService,
        ICurrentUserService currentUser)
    {
        _bookService = bookService;
        _mediaService = mediaService;
        _storageService = storageService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// List digital books with filtering and pagination
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetBooks(
        [FromQuery] string? genre,
        [FromQuery] string? q,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _bookService.GetBooksAsync(genre, q, page, pageSize, ct);
        return Ok(result);
    }

    /// <summary>
    /// Get book details by slug or ID
    /// </summary>
    [HttpGet("{identifier}")]
    public async Task<IActionResult> GetBook(string identifier, [FromQuery] bool trackRead = true, CancellationToken ct = default)
    {
        var result = await _bookService.GetBookBySlugOrIdAsync(identifier, trackRead, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Publish new digital book (Editor, Admin, Creator)
    /// </summary>
    [Authorize(Roles = "Editor,Admin,SuperAdmin,Creator")]
    [HttpPost]
    public async Task<IActionResult> CreateBook([FromBody] CreateBookRequest request, CancellationToken ct)
    {
        var result = await _bookService.CreateBookAsync(request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return CreatedAtAction(nameof(GetBook), new { identifier = result.Value.Slug }, result.Value);
    }

    /// <summary>
    /// List all chapters for a book
    /// </summary>
    [HttpGet("{bookId:guid}/chapters")]
    public async Task<IActionResult> GetChapters(Guid bookId, CancellationToken ct)
    {
        var chapters = await _bookService.GetChaptersAsync(bookId, ct);
        return Ok(chapters);
    }

    /// <summary>
    /// Get specific chapter by chapter ID
    /// </summary>
    [HttpGet("{bookId:guid}/chapters/{chapterId:guid}")]
    public async Task<IActionResult> GetChapterById(Guid bookId, Guid chapterId, CancellationToken ct)
    {
        var result = await _bookService.GetChapterByIdAsync(bookId, chapterId, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Add chapter to a book (Editor, Admin, Creator)
    /// </summary>
    [Authorize(Roles = "Editor,Admin,SuperAdmin,Creator")]
    [HttpPost("{bookId:guid}/chapters")]
    public async Task<IActionResult> AddChapter(Guid bookId, [FromBody] CreateChapterRequest request, CancellationToken ct)
    {
        var result = await _bookService.AddChapterAsync(bookId, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Record reading progress (chapter, CFI/page locator, percentage)
    /// </summary>
    [Authorize]
    [HttpPost("{bookId:guid}/progress")]
    public async Task<IActionResult> UpdateProgress(Guid bookId, [FromBody] UpdateReadingProgressRequest request, CancellationToken ct)
    {
        var result = await _bookService.UpdateReadingProgressAsync(bookId, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Get current reading progress for a book
    /// </summary>
    [Authorize]
    [HttpGet("{bookId:guid}/progress")]
    public async Task<IActionResult> GetProgress(Guid bookId, CancellationToken ct)
    {
        var result = await _bookService.GetReadingProgressAsync(bookId, ct);
        if (result.IsFailure)
            return NotFound(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Add bookmark or highlight note
    /// </summary>
    [Authorize]
    [HttpPost("{bookId:guid}/bookmarks")]
    public async Task<IActionResult> AddBookmark(Guid bookId, [FromBody] CreateBookmarkRequest request, CancellationToken ct)
    {
        var result = await _bookService.AddBookmarkAsync(bookId, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// List user's bookmarks for a book
    /// </summary>
    [Authorize]
    [HttpGet("{bookId:guid}/bookmarks")]
    public async Task<IActionResult> GetBookmarks(Guid bookId, CancellationToken ct)
    {
        var bookmarks = await _bookService.GetBookmarksAsync(bookId, ct);
        return Ok(bookmarks);
    }

    /// <summary>
    /// Download book PDF or EPUB file with secure access control and HTTP range support
    /// </summary>
    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> DownloadBook(Guid id, CancellationToken ct)
    {
        var book = await _bookService.GetBookEntityByIdAsync(id, ct);
        if (book == null)
            return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = "Book not found." } });

        var isAdmin = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);
        if (book.Visibility == Visibility.Private)
        {
            if (!_currentUser.UserId.HasValue)
                return Unauthorized(new { success = false, error = new { code = "UNAUTHORIZED", message = "Authentication required to download private book." } });

            if (book.CreatorId != _currentUser.UserId.Value && !isAdmin)
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, error = new { code = "FORBIDDEN", message = "You do not have access to this private book." } });
        }

        var mediaId = book.BookFileMediaId ?? book.FileMediaId;
        if (mediaId.HasValue)
        {
            var mediaResult = await _mediaService.GetMediaForStreamingAsync(mediaId.Value, _currentUser.UserId, isAdmin, ct);
            if (mediaResult.IsFailure)
                return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = mediaResult.Error } });

            var media = mediaResult.Value;
            var stream = await _storageService.DownloadAsync(media.StorageKey, ct);
            if (stream == null)
                return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = "Book file not found on storage." } });

            var contentType = media.ContentType;
            if (string.IsNullOrWhiteSpace(contentType))
            {
                contentType = book.Format switch
                {
                    MediaType.Epub => "application/epub+zip",
                    MediaType.Pdf => "application/pdf",
                    _ => "application/octet-stream"
                };
            }

            var ext = book.Format == MediaType.Epub ? ".epub" : ".pdf";
            return File(stream, contentType, fileDownloadName: $"{book.Slug}{ext}", enableRangeProcessing: true);
        }

        return NotFound(new { success = false, error = new { code = "RESOURCE_NOT_FOUND", message = "No downloadable file associated with this book." } });
    }
}
