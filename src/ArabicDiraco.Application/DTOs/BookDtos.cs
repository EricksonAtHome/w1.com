using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

public record BookDto(
    Guid Id,
    string Title,
    string Slug,
    string Description,
    string AuthorNames,
    string? Publisher,
    string? CoverImageUrl,
    string? Language,
    DateTime? PublicationDate,
    string? Isbn,
    string? Genre,
    MediaType Format,
    string? FileUrl,
    int TotalChapters,
    int EstimatedReadingTimeMinutes,
    long ReadCount,
    long LikeCount,
    DateTime CreatedAtUtc,
    Guid? CoverMediaId = null,
    Guid? BookFileMediaId = null,
    Visibility Visibility = Visibility.Public,
    Guid? CreatorId = null
);

public record CreateBookRequest(
    string Title,
    string Description,
    string AuthorNames,
    string? Publisher = null,
    string? CoverImageUrl = null,
    string? Language = "en",
    DateTime? PublicationDate = null,
    string? Isbn = null,
    string? Genre = null,
    MediaType Format = MediaType.Epub,
    string? FileUrl = null,
    Guid? FileMediaId = null,
    Guid? CoverMediaId = null,
    Guid? BookFileMediaId = null,
    Visibility Visibility = Visibility.Public
);

public record UpdateBookRequest(
    string Title,
    string Description,
    string AuthorNames,
    string? Publisher = null,
    string? CoverImageUrl = null,
    string? Language = null,
    DateTime? PublicationDate = null,
    string? Isbn = null,
    string? Genre = null,
    Guid? CoverMediaId = null,
    Guid? BookFileMediaId = null,
    Visibility? Visibility = null
);

public record BookChapterDto(
    Guid Id,
    Guid BookId,
    int ChapterNumber,
    string Title,
    string Content,
    int WordCount,
    int EstimatedReadingTimeMinutes
);

public record CreateChapterRequest(
    int ChapterNumber,
    string Title,
    string Content
);

public record ReadingProgressDto(
    Guid Id,
    Guid UserId,
    Guid BookId,
    string BookTitle,
    Guid? ChapterId,
    string? ChapterTitle,
    string PositionLocator,
    decimal Percentage,
    DateTime LastReadAtUtc,
    DateTime? FinishedAtUtc
);

public record UpdateReadingProgressRequest(
    Guid? ChapterId,
    string PositionLocator,
    decimal Percentage,
    bool IsFinished = false
);

public record BookmarkDto(
    Guid Id,
    Guid UserId,
    Guid BookId,
    Guid? ChapterId,
    string PositionLocator,
    string? HighlightedText,
    string? Note,
    DateTime CreatedAtUtc
);

public record CreateBookmarkRequest(
    Guid? ChapterId,
    string PositionLocator,
    string? HighlightedText,
    string? Note
);
