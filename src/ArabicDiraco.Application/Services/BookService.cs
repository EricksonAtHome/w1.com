using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Services;

public class BookService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;
    private readonly IStorageService _storageService;

    public BookService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IAuditService auditService)
        : this(db, currentUser, auditService, null!)
    {
    }

    public BookService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IAuditService auditService,
        IStorageService storageService)
    {
        _db = db;
        _currentUser = currentUser;
        _auditService = auditService;
        _storageService = storageService;
    }

    public async Task<PagedList<BookDto>> GetBooksAsync(string? genre, string? searchQuery, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        var query = _db.Books.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(genre))
            query = query.Where(b => b.Genre == genre);

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            var s = searchQuery.Trim().ToLowerInvariant();
            query = query.Where(b => b.Title.ToLower().Contains(s) || b.AuthorNames.ToLower().Contains(s) || b.Description.ToLower().Contains(s));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(b => b.ReadCount)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(b => MapToDto(b))
            .ToListAsync(ct);

        return new PagedList<BookDto>(items, total, page, pageSize);
    }

    public async Task<Result<BookDto>> GetBookBySlugOrIdAsync(string identifier, bool trackRead = false, CancellationToken ct = default)
    {
        Book? book;
        if (Guid.TryParse(identifier, out var id))
            book = await _db.Books.FirstOrDefaultAsync(b => b.Id == id, ct);
        else
            book = await _db.Books.FirstOrDefaultAsync(b => b.Slug == identifier.ToLowerInvariant(), ct);

        if (book == null)
            return Result<BookDto>.Failure("Book not found.");

        if (trackRead)
        {
            book.ReadCount++;
            await _db.SaveChangesAsync(ct);
        }

        return Result<BookDto>.Success(MapToDto(book));
    }

    public async Task<Result<BookDto>> CreateBookAsync(CreateBookRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(UserRole.Admin) && !_currentUser.IsInRole(UserRole.Editor) && !_currentUser.IsInRole(UserRole.Creator) && !_currentUser.IsInRole(UserRole.SuperAdmin))
            return Result<BookDto>.Failure("Unauthorized to publish books.");

        var slug = GenerateSlug(request.Title);
        if (await _db.Books.AnyAsync(b => b.Slug == slug, ct))
            slug += $"-{Guid.NewGuid().ToString("N")[..6]}";

        var bookFileMediaId = request.BookFileMediaId ?? request.FileMediaId;
        if (bookFileMediaId.HasValue)
        {
            var media = await _db.Media.FirstOrDefaultAsync(m => m.Id == bookFileMediaId.Value, ct);
            if (media == null)
                return Result<BookDto>.Failure("Referenced book file media not found.");

            if (media.Status != MediaStatus.Ready)
                return Result<BookDto>.Failure("Cannot publish book because book file media processing is not ready.");
        }

        var coverMediaId = request.CoverMediaId;
        string? coverUrl = request.CoverImageUrl;
        if (coverMediaId.HasValue && string.IsNullOrWhiteSpace(coverUrl))
        {
            var coverMedia = await _db.Media.FirstOrDefaultAsync(m => m.Id == coverMediaId.Value, ct);
            if (coverMedia != null)
            {
                coverUrl = coverMedia.ThumbnailStorageKey != null 
                    ? _storageService.GetPublicUrl(coverMedia.ThumbnailStorageKey) 
                    : _storageService.GetPublicUrl(coverMedia.StorageKey);
            }
        }

        var book = new Book
        {
            Title = request.Title.Trim(),
            Slug = slug,
            Description = request.Description.Trim(),
            AuthorNames = request.AuthorNames.Trim(),
            Publisher = request.Publisher?.Trim(),
            CoverImageUrl = coverUrl,
            CoverMediaId = coverMediaId,
            Language = request.Language ?? "en",
            PublicationDate = request.PublicationDate,
            Isbn = request.Isbn?.Trim(),
            Genre = request.Genre,
            Format = request.Format,
            Visibility = request.Visibility,
            CreatorId = _currentUser.UserId,
            FileUrl = !string.IsNullOrWhiteSpace(request.FileUrl) ? request.FileUrl : (bookFileMediaId.HasValue ? $"/api/v1/books/{slug}/download" : null),
            BookFileMediaId = bookFileMediaId
        };

        _db.Books.Add(book);
        await _db.SaveChangesAsync(ct);

        await _auditService.LogAsync("BookCreated", nameof(Book), book.Id.ToString(), new { book.Title }, ct);
        return Result<BookDto>.Success(MapToDto(book));
    }

    public async Task<List<BookChapterDto>> GetChaptersAsync(Guid bookId, CancellationToken ct = default)
    {
        return await _db.BookChapters
            .Where(c => c.BookId == bookId)
            .OrderBy(c => c.ChapterNumber)
            .Select(c => new BookChapterDto(
                c.Id,
                c.BookId,
                c.ChapterNumber,
                c.Title,
                c.Content,
                c.WordCount,
                c.EstimatedReadingTimeMinutes
            ))
            .ToListAsync(ct);
    }

    public async Task<Result<BookChapterDto>> GetChapterByIdAsync(Guid bookId, Guid chapterId, CancellationToken ct = default)
    {
        var chapter = await _db.BookChapters
            .FirstOrDefaultAsync(c => c.BookId == bookId && c.Id == chapterId, ct);

        if (chapter == null)
            return Result<BookChapterDto>.Failure("Chapter not found.");

        return Result<BookChapterDto>.Success(new BookChapterDto(
            chapter.Id,
            chapter.BookId,
            chapter.ChapterNumber,
            chapter.Title,
            chapter.Content,
            chapter.WordCount,
            chapter.EstimatedReadingTimeMinutes
        ));
    }

    public async Task<Result<BookChapterDto>> AddChapterAsync(Guid bookId, CreateChapterRequest request, CancellationToken ct = default)
    {
        var book = await _db.Books.FindAsync([bookId], ct);
        if (book == null)
            return Result<BookChapterDto>.Failure("Book not found.");

        if (!_currentUser.IsInRole(UserRole.Admin) && !_currentUser.IsInRole(UserRole.Editor) && !_currentUser.IsInRole(UserRole.Creator) && !_currentUser.IsInRole(UserRole.SuperAdmin))
            return Result<BookChapterDto>.Failure("Unauthorized to manage book chapters.");

        var words = request.Content.Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).Length;
        var estMinutes = Math.Max(1, words / 200);

        var chapter = new BookChapter
        {
            BookId = bookId,
            ChapterNumber = request.ChapterNumber,
            Title = request.Title.Trim(),
            Content = request.Content,
            WordCount = words,
            EstimatedReadingTimeMinutes = estMinutes
        };

        _db.BookChapters.Add(chapter);
        book.TotalChapters++;
        book.EstimatedReadingTimeMinutes += estMinutes;

        await _db.SaveChangesAsync(ct);

        return Result<BookChapterDto>.Success(new BookChapterDto(
            chapter.Id, chapter.BookId, chapter.ChapterNumber, chapter.Title, chapter.Content, chapter.WordCount, chapter.EstimatedReadingTimeMinutes
        ));
    }

    public async Task<Result<ReadingProgressDto>> UpdateReadingProgressAsync(Guid bookId, UpdateReadingProgressRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<ReadingProgressDto>.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var book = await _db.Books.FindAsync([bookId], ct);
        if (book == null)
            return Result<ReadingProgressDto>.Failure("Book not found.");

        var progress = await _db.ReadingProgresses
            .Include(p => p.Chapter)
            .Include(p => p.Book)
            .FirstOrDefaultAsync(p => p.UserId == userId && p.BookId == bookId, ct);

        if (progress == null)
        {
            progress = new ReadingProgress
            {
                UserId = userId,
                BookId = bookId,
                ChapterId = request.ChapterId,
                PositionLocator = request.PositionLocator,
                Percentage = Math.Clamp(request.Percentage, 0m, 100m),
                LastReadAtUtc = DateTime.UtcNow,
                FinishedAtUtc = request.IsFinished || request.Percentage >= 100m ? DateTime.UtcNow : null
            };
            _db.ReadingProgresses.Add(progress);
        }
        else
        {
            progress.ChapterId = request.ChapterId;
            progress.PositionLocator = request.PositionLocator;
            progress.Percentage = Math.Clamp(request.Percentage, 0m, 100m);
            progress.LastReadAtUtc = DateTime.UtcNow;
            if (request.IsFinished || request.Percentage >= 100m)
                progress.FinishedAtUtc ??= DateTime.UtcNow;
            progress.UpdatedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);

        return Result<ReadingProgressDto>.Success(new ReadingProgressDto(
            progress.Id,
            progress.UserId,
            progress.BookId,
            book.Title,
            progress.ChapterId,
            progress.Chapter?.Title,
            progress.PositionLocator,
            progress.Percentage,
            progress.LastReadAtUtc,
            progress.FinishedAtUtc
        ));
    }

    public async Task<Result<ReadingProgressDto>> GetReadingProgressAsync(Guid bookId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<ReadingProgressDto>.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var progress = await _db.ReadingProgresses
            .Include(p => p.Chapter)
            .Include(p => p.Book)
            .FirstOrDefaultAsync(p => p.UserId == userId && p.BookId == bookId, ct);

        if (progress == null)
            return Result<ReadingProgressDto>.Failure("No reading progress recorded for this book.");

        return Result<ReadingProgressDto>.Success(new ReadingProgressDto(
            progress.Id,
            progress.UserId,
            progress.BookId,
            progress.Book.Title,
            progress.ChapterId,
            progress.Chapter?.Title,
            progress.PositionLocator,
            progress.Percentage,
            progress.LastReadAtUtc,
            progress.FinishedAtUtc
        ));
    }

    public async Task<List<ReadingProgressDto>> GetUserReadingHistoryAsync(CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return new();

        var userId = _currentUser.UserId.Value;
        return await _db.ReadingProgresses
            .Include(p => p.Book)
            .Include(p => p.Chapter)
            .Where(p => p.UserId == userId)
            .OrderByDescending(p => p.LastReadAtUtc)
            .Select(p => new ReadingProgressDto(
                p.Id,
                p.UserId,
                p.BookId,
                p.Book.Title,
                p.ChapterId,
                p.Chapter != null ? p.Chapter.Title : null,
                p.PositionLocator,
                p.Percentage,
                p.LastReadAtUtc,
                p.FinishedAtUtc
            ))
            .ToListAsync(ct);
    }

    public async Task<Result<BookmarkDto>> AddBookmarkAsync(Guid bookId, CreateBookmarkRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<BookmarkDto>.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var bookmark = new BookBookmark
        {
            UserId = userId,
            BookId = bookId,
            ChapterId = request.ChapterId,
            PositionLocator = request.PositionLocator,
            HighlightedText = request.HighlightedText,
            Note = request.Note
        };

        _db.BookBookmarks.Add(bookmark);
        await _db.SaveChangesAsync(ct);

        return Result<BookmarkDto>.Success(new BookmarkDto(
            bookmark.Id,
            bookmark.UserId,
            bookmark.BookId,
            bookmark.ChapterId,
            bookmark.PositionLocator,
            bookmark.HighlightedText,
            bookmark.Note,
            bookmark.CreatedAtUtc
        ));
    }

    public async Task<List<BookmarkDto>> GetBookmarksAsync(Guid bookId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return new();

        var userId = _currentUser.UserId.Value;
        return await _db.BookBookmarks
            .Where(b => b.UserId == userId && b.BookId == bookId)
            .OrderByDescending(b => b.CreatedAtUtc)
            .Select(b => new BookmarkDto(
                b.Id,
                b.UserId,
                b.BookId,
                b.ChapterId,
                b.PositionLocator,
                b.HighlightedText,
                b.Note,
                b.CreatedAtUtc
            ))
            .ToListAsync(ct);
    }

    private static string GenerateSlug(string text)
    {
        var clean = text.ToLowerInvariant().Trim();
        var chars = clean.Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-').ToArray();
        var str = new string(chars).Replace(' ', '-');
        return string.IsNullOrWhiteSpace(str) ? Guid.NewGuid().ToString("N")[..8] : str;
    }

    public async Task<Book?> GetBookEntityByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _db.Books
            .Include(b => b.BookFileMedia)
            .Include(b => b.CoverMedia)
            .FirstOrDefaultAsync(b => b.Id == id, ct);
    }

    public static BookDto MapToDto(Book b) => new(
        b.Id,
        b.Title,
        b.Slug,
        b.Description,
        b.AuthorNames,
        b.Publisher,
        b.CoverImageUrl,
        b.Language,
        b.PublicationDate,
        b.Isbn,
        b.Genre,
        b.Format,
        b.FileUrl,
        b.TotalChapters,
        b.EstimatedReadingTimeMinutes,
        b.ReadCount,
        b.LikeCount,
        b.CreatedAtUtc,
        b.CoverMediaId,
        b.BookFileMediaId,
        b.Visibility,
        b.CreatorId
    );
}
