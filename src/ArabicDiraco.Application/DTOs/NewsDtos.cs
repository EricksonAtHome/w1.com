using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

public record CategoryDto(
    Guid Id,
    string Name,
    string Slug,
    string? Description,
    string? Icon,
    Guid? ParentCategoryId,
    int SortOrder
);

public record CreateCategoryRequest(
    string Name,
    string Slug,
    string? Description,
    string? Icon,
    Guid? ParentCategoryId,
    int SortOrder
);

public record TagDto(
    Guid Id,
    string Name,
    string Slug,
    int UsageCount
);

public record ArticleDto(
    Guid Id,
    string Title,
    string Slug,
    string Summary,
    string Content,
    string? CoverImageUrl,
    string? AudioVersionUrl,
    string Publisher,
    Guid AuthorId,
    string AuthorName,
    ContentPublishStatus Status,
    bool IsBreakingNews,
    bool IsFeatured,
    bool IsProfessionalNews,
    DateTime? PublishedAtUtc,
    DateTime? ScheduledPublishAtUtc,
    long ViewCount,
    long LikeCount,
    long CommentCount,
    List<CategoryDto> Categories,
    List<string> Tags,
    DateTime CreatedAtUtc
);

public record CreateArticleRequest(
    string Title,
    string Summary,
    string Content,
    string? CoverImageUrl,
    string? AudioVersionUrl,
    string? Publisher,
    bool IsBreakingNews,
    bool IsFeatured,
    bool IsProfessionalNews,
    DateTime? ScheduledPublishAtUtc,
    List<Guid>? CategoryIds,
    List<string>? Tags
);

public record UpdateArticleRequest(
    string Title,
    string Summary,
    string Content,
    string? CoverImageUrl,
    string? AudioVersionUrl,
    string? Publisher,
    bool IsBreakingNews,
    bool IsFeatured,
    DateTime? ScheduledPublishAtUtc,
    List<Guid>? CategoryIds,
    List<string>? Tags
);

public record ReviewArticleRequest(
    ContentPublishStatus NewStatus,
    string? EditorialNotes
);

public record ArticleFilterRequest(
    string? SearchQuery,
    Guid? CategoryId,
    string? Tag,
    bool? BreakingOnly,
    bool? FeaturedOnly,
    bool? ProfessionalOnly,
    ContentPublishStatus? Status,
    int Page = 1,
    int PageSize = 20
);
