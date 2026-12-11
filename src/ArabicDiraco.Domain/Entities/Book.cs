using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class Book : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string AuthorNames { get; set; } = string.Empty;
    public string? Publisher { get; set; }
    public string? CoverImageUrl { get; set; }
    public Guid? CoverMediaId { get; set; }
    public Media? CoverMedia { get; set; }
    public string? Language { get; set; } = "en";
    public DateTime? PublicationDate { get; set; }
    public string? Isbn { get; set; }

    public string? Genre { get; set; }
    public MediaType Format { get; set; } = MediaType.Epub; // Epub, Pdf, Document
    public Visibility Visibility { get; set; } = Visibility.Public;
    public ContentAccessTier AccessTier { get; set; } = ContentAccessTier.Free;
    public Guid? CreatorId { get; set; }

    public string? FileUrl { get; set; }
    public Guid? BookFileMediaId { get; set; }
    public Media? BookFileMedia { get; set; }

    // Backward compatibility with Step 2
    public Guid? FileMediaId
    {
        get => BookFileMediaId;
        set => BookFileMediaId = value;
    }

    public int TotalChapters { get; set; }
    public int EstimatedReadingTimeMinutes { get; set; }
    public long ReadCount { get; set; }
    public long LikeCount { get; set; }

    public ICollection<BookChapter> Chapters { get; set; } = new List<BookChapter>();
    public ICollection<ReadingProgress> ReadingProgresses { get; set; } = new List<ReadingProgress>();
}

public class BookChapter : BaseEntity
{
    public Guid BookId { get; set; }
    public Book Book { get; set; } = null!;

    public int ChapterNumber { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty; // text or markdown/HTML content for online reading
    public int WordCount { get; set; }
    public int EstimatedReadingTimeMinutes { get; set; }
}

public class ReadingProgress : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid BookId { get; set; }
    public Book Book { get; set; } = null!;

    public Guid? ChapterId { get; set; }
    public BookChapter? Chapter { get; set; }

    public string PositionLocator { get; set; } = string.Empty; // CFI for EPUB, page for PDF, or scroll offset
    public decimal Percentage { get; set; } // 0.0 to 100.0
    public DateTime LastReadAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? FinishedAtUtc { get; set; }
}

public class BookBookmark : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid BookId { get; set; }
    public Book Book { get; set; } = null!;

    public Guid? ChapterId { get; set; }
    public BookChapter? Chapter { get; set; }

    public string PositionLocator { get; set; } = string.Empty;
    public string? HighlightedText { get; set; }
    public string? Note { get; set; }
}
