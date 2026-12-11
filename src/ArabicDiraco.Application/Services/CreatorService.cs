using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Services;

public class CreatorService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;
    private readonly INotificationService? _notificationService;

    public CreatorService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IAuditService auditService) : this(db, currentUser, auditService, null)
    {
    }

    public CreatorService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IAuditService auditService,
        INotificationService? notificationService)
    {
        _db = db;
        _currentUser = currentUser;
        _auditService = auditService;
        _notificationService = notificationService;
    }

    public async Task<PagedList<CreatorProfileSummaryDto>> GetCreatorsAsync(
        string? query = null,
        bool? isVerifiedOnly = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.CreatorProfiles
            .Include(cp => cp.User)
            .Include(cp => cp.AvatarMedia)
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var search = query.Trim().ToLower();
            q = q.Where(cp => cp.Handle.ToLower().Contains(search) ||
                              cp.DisplayName.ToLower().Contains(search) ||
                              cp.Bio.ToLower().Contains(search));
        }

        if (isVerifiedOnly == true)
        {
            q = q.Where(cp => cp.IsVerified || cp.VerificationStatus == VerificationStatus.Verified);
        }

        var total = await q.CountAsync(ct);
        var items = await q
            .OrderByDescending(cp => cp.FollowerCount)
            .ThenByDescending(cp => cp.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(cp => MapToSummaryDto(cp))
            .ToListAsync(ct);

        return new PagedList<CreatorProfileSummaryDto>(items, total, page, pageSize);
    }

    public async Task<Result<CreatorDetailDto>> GetCreatorProfileByUsernameAsync(string username, CancellationToken ct = default)
    {
        var clean = username.Trim().ToLowerInvariant();

        var profile = await _db.CreatorProfiles
            .Include(cp => cp.User)
            .Include(cp => cp.AvatarMedia)
            .Include(cp => cp.BannerMedia)
            .FirstOrDefaultAsync(cp => cp.Handle.ToLower() == clean || cp.User.Username.ToLower() == clean, ct);

        if (profile == null)
            return Result<CreatorDetailDto>.Failure("Creator profile not found.");

        var userId = profile.UserId;

        // Follow counts
        var followerCount = await _db.Follows.CountAsync(f => f.FolloweeId == userId, ct);
        var followingCount = await _db.Follows.CountAsync(f => f.FollowerId == userId, ct);

        // Content queries (only public & published content)
        var podcasts = await _db.Podcasts
            .Include(p => p.Creator)
            .Where(p => p.CreatorId == userId)
            .OrderByDescending(p => p.CreatedAtUtc)
            .Take(20)
            .Select(p => PodcastService.MapToDto(p))
            .ToListAsync(ct);

        var audioTracks = await _db.AudioTracks
            .Include(a => a.Creator)
            .Where(a => a.CreatorId == userId && a.Visibility == Visibility.Public && a.Status == ContentPublishStatus.Published)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(20)
            .Select(a => AudioService.MapToDto(a))
            .ToListAsync(ct);

        var articles = await _db.Articles
            .Include(a => a.Author)
            .Include(a => a.ArticleCategories).ThenInclude(ac => ac.Category)
            .Include(a => a.ArticleTags).ThenInclude(at => at.Tag)
            .Where(a => a.AuthorId == userId && a.Status == ContentPublishStatus.Published)
            .OrderByDescending(a => a.PublishedAtUtc ?? a.CreatedAtUtc)
            .Take(20)
            .Select(a => NewsService.MapToDto(a))
            .ToListAsync(ct);

        var books = await _db.Books
            .Where(b => b.CreatorId == userId && b.Visibility == Visibility.Public)
            .OrderByDescending(b => b.CreatedAtUtc)
            .Take(20)
            .Select(b => BookService.MapToDto(b))
            .ToListAsync(ct);

        var playlists = await _db.Playlists
            .Include(p => p.User)
            .Include(p => p.Items)
            .Where(p => p.UserId == userId && p.IsPublic)
            .OrderByDescending(p => p.CreatedAtUtc)
            .Take(20)
            .Select(p => new PlaylistDto(
                p.Id, p.UserId, p.User != null ? p.User.DisplayName : "Creator", p.Title, p.Description, p.CoverImageUrl, p.IsPublic, p.IsCollaborative, p.Items.Count, new(), p.CreatedAtUtc
            ))
            .ToListAsync(ct);

        var avatarUrl = profile.AvatarMedia != null ? profile.AvatarMedia.StorageKey : profile.User?.AvatarUrl;
        var bannerUrl = profile.BannerMedia != null ? profile.BannerMedia.StorageKey : profile.BannerImageUrl;

        var detail = new CreatorDetailDto(
            profile.Id,
            profile.UserId,
            profile.Username,
            !string.IsNullOrWhiteSpace(profile.DisplayName) ? profile.DisplayName : (profile.User?.DisplayName ?? profile.Username),
            profile.Bio,
            avatarUrl,
            bannerUrl,
            profile.Website,
            profile.Location,
            profile.IsVerified,
            profile.VerificationStatus,
            followerCount,
            followingCount,
            profile.CreatedAtUtc,
            podcasts,
            audioTracks,
            articles,
            books,
            playlists
        );

        return Result<CreatorDetailDto>.Success(detail);
    }

    public async Task<Result<CreatorProfileSummaryDto>> GetMeAsync(CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<CreatorProfileSummaryDto>.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var profile = await _db.CreatorProfiles
            .Include(cp => cp.User)
            .Include(cp => cp.AvatarMedia)
            .FirstOrDefaultAsync(cp => cp.UserId == userId, ct);

        if (profile == null)
            return Result<CreatorProfileSummaryDto>.Failure("Creator profile not found. Please create one.");

        return Result<CreatorProfileSummaryDto>.Success(MapToSummaryDto(profile));
    }

    public async Task<Result<CreatorProfileDto>> GetProfileByHandleOrUserIdAsync(string identifier, CancellationToken ct = default)
    {
        CreatorProfile? profile;
        if (Guid.TryParse(identifier, out var userId))
            profile = await _db.CreatorProfiles.Include(cp => cp.User).FirstOrDefaultAsync(cp => cp.UserId == userId || cp.Id == userId, ct);
        else
            profile = await _db.CreatorProfiles.Include(cp => cp.User).FirstOrDefaultAsync(cp => cp.Handle == identifier.ToLowerInvariant() || (cp.User != null && cp.User.Username.ToLower() == identifier.ToLowerInvariant()), ct);

        if (profile == null)
            return Result<CreatorProfileDto>.Failure("Creator profile not found.");

        return Result<CreatorProfileDto>.Success(MapToDto(profile));
    }

    public async Task<Result<CreatorProfileSummaryDto>> UpdateMyProfileAsync(UpdateCreatorProfileRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<CreatorProfileSummaryDto>.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;

        if (!string.IsNullOrWhiteSpace(request.Username))
        {
            var usernameClean = request.Username.Trim().ToLowerInvariant();
            var conflictingHandle = await _db.CreatorProfiles.FirstOrDefaultAsync(cp => cp.Handle == usernameClean && cp.UserId != userId, ct);
            var conflictingUser = await _db.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == usernameClean && u.Id != userId, ct);
            if (conflictingHandle != null || conflictingUser != null)
                return Result<CreatorProfileSummaryDto>.Failure("Username is already taken.");
        }

        var profile = await _db.CreatorProfiles.FirstOrDefaultAsync(cp => cp.UserId == userId, ct);
        var user = await _db.Users.FindAsync([userId], ct);

        if (profile == null)
        {
            var handle = !string.IsNullOrWhiteSpace(request.Username) ? request.Username.Trim().ToLowerInvariant() : (user?.Username ?? "creator");
            profile = new CreatorProfile
            {
                UserId = userId,
                Handle = handle,
                DisplayName = request.DisplayName?.Trim() ?? user?.DisplayName ?? handle,
                Bio = request.Bio?.Trim() ?? string.Empty,
                Website = request.Website?.Trim(),
                Location = request.Location?.Trim(),
                AvatarMediaId = request.AvatarMediaId,
                BannerMediaId = request.BannerMediaId
            };
            _db.CreatorProfiles.Add(profile);

            if (user != null && user.Role == UserRole.User)
            {
                user.Role = UserRole.Creator;
            }
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(request.Username))
            {
                profile.Handle = request.Username.Trim().ToLowerInvariant();
            }

            if (!string.IsNullOrWhiteSpace(request.DisplayName))
            {
                profile.DisplayName = request.DisplayName.Trim();
                if (user != null) user.DisplayName = request.DisplayName.Trim();
            }

            if (request.Bio != null)
                profile.Bio = request.Bio.Trim();

            if (request.Website != null)
                profile.Website = request.Website.Trim();

            if (request.Location != null)
                profile.Location = request.Location.Trim();

            if (request.AvatarMediaId.HasValue)
                profile.AvatarMediaId = request.AvatarMediaId.Value;

            if (request.BannerMediaId.HasValue)
                profile.BannerMediaId = request.BannerMediaId.Value;

            profile.UpdatedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("CreatorProfileUpdated", nameof(CreatorProfile), profile.Id.ToString(), new { profile.Handle }, ct);

        return Result<CreatorProfileSummaryDto>.Success(MapToSummaryDto(profile));
    }

    public async Task<Result<CreatorProfileDto>> UpsertCreatorProfileAsync(UpsertCreatorProfileRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<CreatorProfileDto>.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var handle = request.Handle.Trim().ToLowerInvariant();

        var existingHandle = await _db.CreatorProfiles.FirstOrDefaultAsync(cp => cp.Handle == handle && cp.UserId != userId, ct);
        if (existingHandle != null)
            return Result<CreatorProfileDto>.Failure("This creator handle is already in use.");

        var profile = await _db.CreatorProfiles.FirstOrDefaultAsync(cp => cp.UserId == userId, ct);
        if (profile == null)
        {
            profile = new CreatorProfile
            {
                UserId = userId,
                Handle = handle,
                DisplayName = handle,
                Bio = request.Bio.Trim(),
                Website = request.Website,
                BannerImageUrl = request.BannerImageUrl,
                SocialLinksJson = request.SocialLinksJson
            };
            _db.CreatorProfiles.Add(profile);

            var user = await _db.Users.FindAsync([userId], ct);
            if (user != null && user.Role == UserRole.User)
            {
                user.Role = UserRole.Creator;
            }
        }
        else
        {
            profile.Handle = handle;
            profile.Bio = request.Bio.Trim();
            profile.Website = request.Website;
            profile.BannerImageUrl = request.BannerImageUrl;
            profile.SocialLinksJson = request.SocialLinksJson;
            profile.UpdatedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("CreatorProfileUpserted", nameof(CreatorProfile), profile.Id.ToString(), new { profile.Handle }, ct);

        return Result<CreatorProfileDto>.Success(MapToDto(profile));
    }

    #region Verification Workflow
    public async Task<Result> RequestVerificationAsync(string? notes, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result.Failure("User must be authenticated.");

        var profile = await _db.CreatorProfiles.FirstOrDefaultAsync(cp => cp.UserId == _currentUser.UserId.Value, ct);
        if (profile == null)
            return Result.Failure("Creator profile not found. Please create a profile first.");

        if (profile.VerificationStatus == VerificationStatus.Verified)
            return Result.Failure("Creator profile is already verified.");

        profile.VerificationStatus = VerificationStatus.Pending;
        profile.VerificationRequestedAtUtc = DateTime.UtcNow;
        profile.VerificationNotes = notes;
        profile.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("VerificationRequested", nameof(CreatorProfile), profile.Id.ToString(), new { Notes = notes }, ct);

        return Result.Success();
    }

    public async Task<PagedList<CreatorVerificationRequestDto>> GetPendingVerificationsAsync(int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        var query = _db.CreatorProfiles
            .Include(cp => cp.User)
            .Where(cp => cp.VerificationStatus == VerificationStatus.Pending)
            .AsNoTracking();

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(cp => cp.VerificationRequestedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(cp => new CreatorVerificationRequestDto(
                cp.Id,
                cp.Id,
                cp.UserId,
                cp.Handle,
                !string.IsNullOrWhiteSpace(cp.DisplayName) ? cp.DisplayName : (cp.User != null ? cp.User.DisplayName : cp.Handle),
                cp.VerificationStatus,
                cp.VerificationRequestedAtUtc,
                cp.VerificationNotes
            ))
            .ToListAsync(ct);

        return new PagedList<CreatorVerificationRequestDto>(items, total, page, pageSize);
    }

    public async Task<Result> VerifyCreatorAsync(Guid creatorProfileId, string? notes = null, CancellationToken ct = default)
    {
        var profile = await _db.CreatorProfiles.Include(cp => cp.User).FirstOrDefaultAsync(cp => cp.Id == creatorProfileId, ct);
        if (profile == null)
            return Result.Failure("Creator profile not found.");

        profile.VerificationStatus = VerificationStatus.Verified;
        profile.IsVerified = true;
        profile.VerificationReviewedAtUtc = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(notes)) profile.VerificationNotes = notes;
        profile.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        if (_notificationService != null)
        {
            await _notificationService.SendNotificationAsync(
                profile.UserId,
                "Creator Verified",
                "Congratulations! Your creator profile has been verified by the Arabic Diraco editorial team.",
                NotificationType.VerificationResult,
                ContentType.User,
                profile.UserId,
                ct);
        }

        await _auditService.LogAsync("CreatorVerified", nameof(CreatorProfile), profile.Id.ToString(), new { profile.Handle }, ct);
        return Result.Success();
    }

    public async Task<Result> RejectCreatorAsync(Guid creatorProfileId, string? notes, CancellationToken ct = default)
    {
        var profile = await _db.CreatorProfiles.Include(cp => cp.User).FirstOrDefaultAsync(cp => cp.Id == creatorProfileId, ct);
        if (profile == null)
            return Result.Failure("Creator profile not found.");

        profile.VerificationStatus = VerificationStatus.Rejected;
        profile.IsVerified = false;
        profile.VerificationReviewedAtUtc = DateTime.UtcNow;
        profile.VerificationNotes = notes;
        profile.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        if (_notificationService != null)
        {
            await _notificationService.SendNotificationAsync(
                profile.UserId,
                "Verification Decision",
                $"Your verification request was not approved at this time. Notes: {notes ?? "No notes provided."}",
                NotificationType.VerificationResult,
                ContentType.User,
                profile.UserId,
                ct);
        }

        await _auditService.LogAsync("CreatorRejected", nameof(CreatorProfile), profile.Id.ToString(), new { profile.Handle, Notes = notes }, ct);
        return Result.Success();
    }
    #endregion

    #region Creator Dashboard & Content Management
    public async Task<Result<CreatorDashboardDto>> GetCreatorDashboardAsync(CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<CreatorDashboardDto>.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;

        var followers = await _db.Follows.CountAsync(f => f.FolloweeId == userId, ct);
        var podcastCount = await _db.Podcasts.CountAsync(p => p.CreatorId == userId, ct);
        var audioCount = await _db.AudioTracks.CountAsync(a => a.CreatorId == userId, ct);
        var articleCount = await _db.Articles.CountAsync(a => a.AuthorId == userId, ct);
        var bookCount = await _db.Books.CountAsync(b => b.CreatorId == userId, ct);
        var totalContent = podcastCount + audioCount + articleCount + bookCount;

        var audioPlays = await _db.AudioTracks.Where(a => a.CreatorId == userId).SumAsync(a => a.PlayCount, ct);
        var totalPlays = audioPlays;

        var audioLikes = await _db.AudioTracks.Where(a => a.CreatorId == userId).SumAsync(a => a.LikeCount, ct);
        var articleLikes = await _db.Articles.Where(a => a.AuthorId == userId).SumAsync(a => a.LikeCount, ct);
        var totalLikes = audioLikes + articleLikes;

        var recentActivities = new List<CreatorRecentActivityDto>();

        var recentAudio = await _db.AudioTracks
            .Where(a => a.CreatorId == userId)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(5)
            .Select(a => new CreatorRecentActivityDto("AudioTrack", a.Title, a.CreatedAtUtc, $"Plays: {a.PlayCount}"))
            .ToListAsync(ct);
        recentActivities.AddRange(recentAudio);

        var recentArticles = await _db.Articles
            .Where(a => a.AuthorId == userId)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(5)
            .Select(a => new CreatorRecentActivityDto("Article", a.Title, a.CreatedAtUtc, $"Views: {a.ViewCount}"))
            .ToListAsync(ct);
        recentActivities.AddRange(recentArticles);

        var sortedActivities = recentActivities.OrderByDescending(a => a.TimestampUtc).Take(10).ToList();

        var dashboard = new CreatorDashboardDto(
            followers,
            totalPlays,
            totalLikes,
            totalContent,
            podcastCount,
            audioCount,
            articleCount,
            bookCount,
            sortedActivities
        );

        return Result<CreatorDashboardDto>.Success(dashboard);
    }

    public async Task<PagedList<CreatorContentItemDto>> GetCreatorContentAsync(
        string? type,
        string? status,
        DateTime? date,
        string? search,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return new PagedList<CreatorContentItemDto>(new(), 0, page, pageSize);

        var userId = _currentUser.UserId.Value;
        var results = new List<CreatorContentItemDto>();

        bool matchAll = string.IsNullOrWhiteSpace(type) || type.Equals("all", StringComparison.OrdinalIgnoreCase);

        // 1. Podcasts
        if (matchAll || type.Equals("podcast", StringComparison.OrdinalIgnoreCase))
        {
            var q = _db.Podcasts.Where(p => p.CreatorId == userId);
            if (!string.IsNullOrWhiteSpace(search))
                q = q.Where(p => p.Title.ToLower().Contains(search.ToLower()));
            var items = await q.Select(p => new CreatorContentItemDto(
                "Podcast", p.Id, p.Title, "Published", p.CreatedAtUtc, p.CreatedAtUtc, p.SubscriberCount, 0
            )).ToListAsync(ct);
            results.AddRange(items);
        }

        // 2. Audio Tracks
        if (matchAll || type.Equals("audio", StringComparison.OrdinalIgnoreCase))
        {
            var q = _db.AudioTracks.Where(a => a.CreatorId == userId);
            if (!string.IsNullOrWhiteSpace(search))
                q = q.Where(a => a.Title.ToLower().Contains(search.ToLower()));
            var items = await q.Select(a => new CreatorContentItemDto(
                "AudioTrack", a.Id, a.Title, a.Status.ToString(), a.CreatedAtUtc, a.CreatedAtUtc, a.PlayCount, a.LikeCount
            )).ToListAsync(ct);
            results.AddRange(items);
        }

        // 3. Articles
        if (matchAll || type.Equals("article", StringComparison.OrdinalIgnoreCase))
        {
            var q = _db.Articles.Where(a => a.AuthorId == userId);
            if (!string.IsNullOrWhiteSpace(search))
                q = q.Where(a => a.Title.ToLower().Contains(search.ToLower()));
            var items = await q.Select(a => new CreatorContentItemDto(
                "Article", a.Id, a.Title, a.Status.ToString(), a.CreatedAtUtc, a.PublishedAtUtc, a.ViewCount, a.LikeCount
            )).ToListAsync(ct);
            results.AddRange(items);
        }

        // 4. Books
        if (matchAll || type.Equals("book", StringComparison.OrdinalIgnoreCase))
        {
            var q = _db.Books.Where(b => b.CreatorId == userId);
            if (!string.IsNullOrWhiteSpace(search))
                q = q.Where(b => b.Title.ToLower().Contains(search.ToLower()));
            var items = await q.Select(b => new CreatorContentItemDto(
                "Book", b.Id, b.Title, b.Visibility.ToString(), b.CreatedAtUtc, b.CreatedAtUtc, b.ReadCount, b.LikeCount
            )).ToListAsync(ct);
            results.AddRange(items);
        }

        // Apply date filter if provided
        if (date.HasValue)
        {
            results = results.Where(r => r.CreatedAtUtc.Date >= date.Value.Date).ToList();
        }

        var total = results.Count;
        var paged = results
            .OrderByDescending(r => r.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new PagedList<CreatorContentItemDto>(paged, total, page, pageSize);
    }
    #endregion

    private static CreatorProfileSummaryDto MapToSummaryDto(CreatorProfile cp) => new(
        cp.Id,
        cp.UserId,
        cp.Username,
        !string.IsNullOrWhiteSpace(cp.DisplayName) ? cp.DisplayName : (cp.User?.DisplayName ?? cp.Username),
        cp.Bio,
        cp.AvatarMedia != null ? cp.AvatarMedia.StorageKey : cp.User?.AvatarUrl,
        cp.IsVerified,
        cp.VerificationStatus,
        cp.FollowerCount
    );

    private static CreatorProfileDto MapToDto(CreatorProfile cp) => new(
        cp.Id,
        cp.UserId,
        cp.Handle,
        cp.Bio,
        cp.Website,
        cp.BannerImageUrl,
        cp.SocialLinksJson,
        cp.IsVerified,
        cp.FollowerCount,
        cp.TotalPlays,
        cp.TotalViews,
        cp.CreatedAtUtc
    );
}
