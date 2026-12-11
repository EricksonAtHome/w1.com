using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class Article : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string? CoverImageUrl { get; set; }
    public string? HeroImageUrl
    {
        get => CoverImageUrl;
        set => CoverImageUrl = value;
    }
    public string? AudioVersionUrl { get; set; }
    public string Publisher { get; set; } = "Arabic Diraco Editorial";
    public string? Source { get; set; }

    public Guid AuthorId { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public Guid? AuthorUserId => AuthorId;
    public User Author { get; set; } = null!;

    public ContentPublishStatus Status { get; set; } = ContentPublishStatus.Draft;
    public bool IsBreakingNews { get; set; }
    public DateTime? BreakingNewsStartedAtUtc { get; set; }
    public DateTime? BreakingNewsEndedAtUtc { get; set; }
    public bool IsFeatured { get; set; }
    public bool IsProfessionalNews { get; set; } // true for editorial Arabic Diraco news, false for user articles

    public DateTime? PublishedAtUtc { get; set; }
    public DateTime? ScheduledPublishAtUtc { get; set; }
    public string? Language { get; set; } = "en";
    public ContentAccessTier AccessTier { get; set; } = ContentAccessTier.Free;


    // Editorial review fields
    public Guid? ReviewerId { get; set; }
    public User? Reviewer { get; set; }
    public string? EditorialNotes { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }

    // Metrics
    public long ViewCount { get; set; }
    public long LikeCount { get; set; }
    public long CommentCount { get; set; }

    // Navigation
    public ICollection<ArticleCategory> ArticleCategories { get; set; } = new List<ArticleCategory>();
    public ICollection<ArticleTag> ArticleTags { get; set; } = new List<ArticleTag>();
}

public class ArticleCategory
{
    public Guid ArticleId { get; set; }
    public Article Article { get; set; } = null!;
    public Guid CategoryId { get; set; }
    public Category Category { get; set; } = null!;
}

public class ArticleTag
{
    public Guid ArticleId { get; set; }
    public Article Article { get; set; } = null!;
    public Guid TagId { get; set; }
    public Tag Tag { get; set; } = null!;
}
