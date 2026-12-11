using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Services;

public class NewsService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;
    private readonly INotificationService _notificationService;

    public NewsService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IAuditService auditService,
        INotificationService notificationService)
    {
        _db = db;
        _currentUser = currentUser;
        _auditService = auditService;
        _notificationService = notificationService;
    }

    public async Task<PagedList<ArticleDto>> GetArticlesAsync(ArticleFilterRequest filter, CancellationToken ct = default)
    {
        var query = _db.Articles
            .Include(a => a.Author)
            .Include(a => a.ArticleCategories).ThenInclude(ac => ac.Category)
            .Include(a => a.ArticleTags).ThenInclude(at => at.Tag)
            .AsNoTracking();

        // Unless requesting as editor/admin, show only Published articles
        bool isEditorOrAdmin = _currentUser.IsInRole(UserRole.Editor) ||
                               _currentUser.IsInRole(UserRole.Admin) ||
                               _currentUser.IsInRole(UserRole.SuperAdmin);

        if (!isEditorOrAdmin)
        {
            query = query.Where(a => a.Status == ContentPublishStatus.Published &&
                                     (a.PublishedAtUtc == null || a.PublishedAtUtc <= DateTime.UtcNow));
        }
        else if (filter.Status.HasValue)
        {
            query = query.Where(a => a.Status == filter.Status.Value);
        }

        if (filter.BreakingOnly == true)
            query = query.Where(a => a.IsBreakingNews);

        if (filter.FeaturedOnly == true)
            query = query.Where(a => a.IsFeatured);

        if (filter.ProfessionalOnly == true)
            query = query.Where(a => a.IsProfessionalNews);

        if (filter.CategoryId.HasValue)
            query = query.Where(a => a.ArticleCategories.Any(ac => ac.CategoryId == filter.CategoryId.Value));

        if (!string.IsNullOrWhiteSpace(filter.Tag))
        {
            var tagLower = filter.Tag.Trim().ToLowerInvariant();
            query = query.Where(a => a.ArticleTags.Any(at => at.Tag.Slug == tagLower || at.Tag.Name == tagLower));
        }

        if (!string.IsNullOrWhiteSpace(filter.SearchQuery))
        {
            var search = filter.SearchQuery.Trim().ToLowerInvariant();
            query = query.Where(a => a.Title.ToLower().Contains(search) || a.Summary.ToLower().Contains(search));
        }

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.PublishedAtUtc ?? a.CreatedAtUtc)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(a => MapToDto(a))
            .ToListAsync(ct);

        return new PagedList<ArticleDto>(items, totalCount, filter.Page, filter.PageSize);
    }

    public async Task<List<ArticleDto>> GetBreakingNewsAsync(int limit = 10, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var articles = await _db.Articles
            .Include(a => a.Author)
            .Include(a => a.ArticleCategories).ThenInclude(ac => ac.Category)
            .Include(a => a.ArticleTags).ThenInclude(at => at.Tag)
            .Where(a => a.Status == ContentPublishStatus.Published &&
                        a.IsBreakingNews &&
                        (a.BreakingNewsStartedAtUtc == null || a.BreakingNewsStartedAtUtc <= now) &&
                        (a.BreakingNewsEndedAtUtc == null || a.BreakingNewsEndedAtUtc >= now))
            .OrderByDescending(a => a.BreakingNewsStartedAtUtc ?? a.PublishedAtUtc)
            .Take(limit)
            .AsNoTracking()
            .ToListAsync(ct);

        return articles.Select(a => MapToDto(a)).ToList();
    }

    public async Task<Result<ArticleDto>> GetBySlugOrIdAsync(string identifier, bool trackView = true, CancellationToken ct = default)
    {
        var query = _db.Articles
            .Include(a => a.Author)
            .Include(a => a.ArticleCategories).ThenInclude(ac => ac.Category)
            .Include(a => a.ArticleTags).ThenInclude(at => at.Tag);

        Article? article;
        if (Guid.TryParse(identifier, out var id))
            article = await query.FirstOrDefaultAsync(a => a.Id == id, ct);
        else
            article = await query.FirstOrDefaultAsync(a => a.Slug == identifier.ToLowerInvariant(), ct);

        if (article == null)
            return Result<ArticleDto>.Failure("Article not found.");

        bool isEditorOrAdmin = _currentUser.IsInRole(UserRole.Editor) ||
                               _currentUser.IsInRole(UserRole.Admin) ||
                               _currentUser.IsInRole(UserRole.SuperAdmin);

        bool isAuthor = _currentUser.UserId.HasValue && _currentUser.UserId.Value == article.AuthorId;

        if (article.Status != ContentPublishStatus.Published && !isEditorOrAdmin && !isAuthor)
            return Result<ArticleDto>.Failure("Article is not published.");

        if (trackView && article.Status == ContentPublishStatus.Published)
        {
            article.ViewCount++;
            await _db.SaveChangesAsync(ct);
        }

        return Result<ArticleDto>.Success(MapToDto(article));
    }

    public async Task<Result<ArticleDto>> CreateArticleAsync(CreateArticleRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<ArticleDto>.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var userRole = _currentUser.Role ?? UserRole.User;

        bool isJournalistOrStaff = userRole is UserRole.Journalist or UserRole.Editor or UserRole.Admin or UserRole.SuperAdmin;

        // Professional news can only be created by Journalist/Editor/Admin
        bool isProfessional = request.IsProfessionalNews && isJournalistOrStaff;

        var slug = GenerateSlug(request.Title);
        if (await _db.Articles.AnyAsync(a => a.Slug == slug, ct))
            slug += $"-{Guid.NewGuid().ToString("N")[..6]}";

        var article = new Article
        {
            Title = request.Title.Trim(),
            Slug = slug,
            Summary = request.Summary.Trim(),
            Content = request.Content,
            CoverImageUrl = request.CoverImageUrl,
            AudioVersionUrl = request.AudioVersionUrl,
            Publisher = !string.IsNullOrWhiteSpace(request.Publisher) ? request.Publisher.Trim() : (isProfessional ? "Arabic Diraco News" : "Community Submission"),
            AuthorId = userId,
            IsProfessionalNews = isProfessional,
            IsBreakingNews = isProfessional && request.IsBreakingNews,
            IsFeatured = isProfessional && request.IsFeatured,
            ScheduledPublishAtUtc = request.ScheduledPublishAtUtc
        };

        // Workflow state determination
        if (isProfessional)
        {
            if (request.ScheduledPublishAtUtc.HasValue && request.ScheduledPublishAtUtc.Value > DateTime.UtcNow)
            {
                article.Status = ContentPublishStatus.Approved;
            }
            else if (userRole is UserRole.Editor or UserRole.Admin or UserRole.SuperAdmin)
            {
                article.Status = ContentPublishStatus.Published;
                article.PublishedAtUtc = DateTime.UtcNow;
            }
            else
            {
                article.Status = ContentPublishStatus.Approved;
                article.PublishedAtUtc = DateTime.UtcNow;
            }
        }
        else
        {
            // User submitted article -> submitted for editorial review
            article.Status = ContentPublishStatus.Submitted;
        }

        _db.Articles.Add(article);
        await _db.SaveChangesAsync(ct);

        // Attach categories and tags
        if (request.CategoryIds != null && request.CategoryIds.Any())
        {
            foreach (var catId in request.CategoryIds)
            {
                _db.ArticleCategories.Add(new ArticleCategory { ArticleId = article.Id, CategoryId = catId });
            }
        }

        if (request.Tags != null && request.Tags.Any())
        {
            await AttachTagsAsync(article.Id, request.Tags, ct);
        }

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("ArticleCreated", nameof(Article), article.Id.ToString(), new { article.Title, article.Status }, ct);

        return await GetBySlugOrIdAsync(article.Id.ToString(), trackView: false, ct);
    }

    public async Task<Result<ArticleDto>> UpdateArticleAsync(Guid articleId, UpdateArticleRequest request, CancellationToken ct = default)
    {
        var article = await _db.Articles
            .Include(a => a.ArticleCategories)
            .Include(a => a.ArticleTags)
            .FirstOrDefaultAsync(a => a.Id == articleId, ct);

        if (article == null)
            return Result<ArticleDto>.Failure("Article not found.");

        bool isEditorOrAdmin = _currentUser.IsInRole(UserRole.Editor) ||
                               _currentUser.IsInRole(UserRole.Admin) ||
                               _currentUser.IsInRole(UserRole.SuperAdmin);

        bool isAuthor = _currentUser.UserId.HasValue && _currentUser.UserId.Value == article.AuthorId;

        if (!isAuthor && !isEditorOrAdmin)
            return Result<ArticleDto>.Failure("Unauthorized to edit this article.");

        article.Title = request.Title.Trim();
        article.Summary = request.Summary.Trim();
        article.Content = request.Content;
        article.CoverImageUrl = request.CoverImageUrl;
        article.AudioVersionUrl = request.AudioVersionUrl;
        if (isEditorOrAdmin && !string.IsNullOrWhiteSpace(request.Publisher))
            article.Publisher = request.Publisher.Trim();

        if (isEditorOrAdmin)
        {
            article.IsBreakingNews = request.IsBreakingNews;
            article.IsFeatured = request.IsFeatured;
            article.ScheduledPublishAtUtc = request.ScheduledPublishAtUtc;
        }

        article.UpdatedAtUtc = DateTime.UtcNow;

        // Update categories
        if (request.CategoryIds != null)
        {
            _db.ArticleCategories.RemoveRange(article.ArticleCategories);
            foreach (var catId in request.CategoryIds)
            {
                _db.ArticleCategories.Add(new ArticleCategory { ArticleId = article.Id, CategoryId = catId });
            }
        }

        // Update tags
        if (request.Tags != null)
        {
            _db.ArticleTags.RemoveRange(article.ArticleTags);
            await AttachTagsAsync(article.Id, request.Tags, ct);
        }

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("ArticleUpdated", nameof(Article), article.Id.ToString(), null, ct);

        return await GetBySlugOrIdAsync(article.Id.ToString(), trackView: false, ct);
    }

    public async Task<Result<ArticleDto>> ReviewArticleAsync(Guid articleId, ReviewArticleRequest request, CancellationToken ct = default)
    {
        bool isEditorOrAdmin = _currentUser.IsInRole(UserRole.Editor) ||
                               _currentUser.IsInRole(UserRole.Admin) ||
                               _currentUser.IsInRole(UserRole.SuperAdmin);

        if (!isEditorOrAdmin)
            return Result<ArticleDto>.Failure("Only editors or admins can review articles.");

        var article = await _db.Articles.FindAsync([articleId], ct);
        if (article == null)
            return Result<ArticleDto>.Failure("Article not found.");

        article.Status = request.NewStatus;
        article.EditorialNotes = request.EditorialNotes;
        article.ReviewerId = _currentUser.UserId;
        article.ReviewedAtUtc = DateTime.UtcNow;
        article.UpdatedAtUtc = DateTime.UtcNow;

        if (request.NewStatus == ContentPublishStatus.Published && !article.PublishedAtUtc.HasValue)
        {
            article.PublishedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);

        // Notify author
        await _notificationService.SendNotificationAsync(
            article.AuthorId,
            "Article Review Update",
            $"Your article '{article.Title}' status changed to {request.NewStatus}.",
            NotificationType.ModerationUpdate,
            ContentType.NewsArticle,
            article.Id,
            ct);

        await _auditService.LogAsync("ArticleReviewed", nameof(Article), article.Id.ToString(), new { request.NewStatus, Notes = request.EditorialNotes }, ct);

        return await GetBySlugOrIdAsync(article.Id.ToString(), trackView: false, ct);
    }

    public async Task<Result> DeleteArticleAsync(Guid articleId, CancellationToken ct = default)
    {
        var article = await _db.Articles.FindAsync([articleId], ct);
        if (article == null)
            return Result.Failure("Article not found.");

        bool isEditorOrAdmin = _currentUser.IsInRole(UserRole.Editor) ||
                               _currentUser.IsInRole(UserRole.Admin) ||
                               _currentUser.IsInRole(UserRole.SuperAdmin);

        bool isAuthor = _currentUser.UserId.HasValue && _currentUser.UserId.Value == article.AuthorId;

        if (!isAuthor && !isEditorOrAdmin)
            return Result.Failure("Unauthorized to delete this article.");

        article.IsDeleted = true;
        article.DeletedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        await _auditService.LogAsync("ArticleDeleted", nameof(Article), article.Id.ToString(), null, ct);
        return Result.Success();
    }

    private async Task AttachTagsAsync(Guid articleId, List<string> tagNames, CancellationToken ct)
    {
        foreach (var rawTag in tagNames.Where(t => !string.IsNullOrWhiteSpace(t)))
        {
            var cleanName = rawTag.Trim();
            var slug = GenerateSlug(cleanName);

            var tag = await _db.Tags.FirstOrDefaultAsync(t => t.Slug == slug, ct);
            if (tag == null)
            {
                tag = new Tag { Name = cleanName, Slug = slug, UsageCount = 1 };
                _db.Tags.Add(tag);
                await _db.SaveChangesAsync(ct);
            }
            else
            {
                tag.UsageCount++;
            }

            _db.ArticleTags.Add(new ArticleTag { ArticleId = articleId, TagId = tag.Id });
        }
    }

    private static string GenerateSlug(string text)
    {
        var clean = text.ToLowerInvariant().Trim();
        var chars = clean.Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-').ToArray();
        var str = new string(chars).Replace(' ', '-');
        while (str.Contains("--"))
            str = str.Replace("--", "-");
        return string.IsNullOrWhiteSpace(str) ? Guid.NewGuid().ToString("N")[..8] : str;
    }

    public static ArticleDto MapToDto(Article a) => new(
        a.Id,
        a.Title,
        a.Slug,
        a.Summary,
        a.Content,
        a.CoverImageUrl,
        a.AudioVersionUrl,
        a.Publisher,
        a.AuthorId,
        a.Author?.DisplayName ?? "Staff",
        a.Status,
        a.IsBreakingNews,
        a.IsFeatured,
        a.IsProfessionalNews,
        a.PublishedAtUtc,
        a.ScheduledPublishAtUtc,
        a.ViewCount,
        a.LikeCount,
        a.CommentCount,
        a.ArticleCategories.Select(ac => new CategoryDto(
            ac.Category.Id, ac.Category.Name, ac.Category.Slug, ac.Category.Description, ac.Category.Icon, ac.Category.ParentCategoryId, ac.Category.SortOrder
        )).ToList(),
        a.ArticleTags.Select(at => at.Tag.Name).ToList(),
        a.CreatedAtUtc
    );
}
