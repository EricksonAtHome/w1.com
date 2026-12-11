using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;
using ArabicDiraco.Domain.Events;

namespace ArabicDiraco.Application.Services;

public class SocialService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly INotificationService _notificationService;
    private readonly ICommentModerationService _commentModerationService;
    private readonly IDomainEventDispatcher _domainEvents;

    public SocialService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        INotificationService notificationService,
        ICommentModerationService commentModerationService,
        IDomainEventDispatcher domainEvents)
    {
        _db = db;
        _currentUser = currentUser;
        _notificationService = notificationService;
        _commentModerationService = commentModerationService;
        _domainEvents = domainEvents;
    }

    #region Comments
    public async Task<List<CommentDto>> GetCommentsAsync(ContentType contentType, Guid contentId, CancellationToken ct = default)
    {
        var comments = await _db.Comments
            .Include(c => c.User)
            .Include(c => c.Replies).ThenInclude(r => r.User)
            .Where(c => c.ContentType == contentType && c.ContentId == contentId && c.ParentCommentId == null && !c.IsDeleted && c.ModerationStatus == ModerationStatus.Approved)
            .OrderByDescending(c => c.CreatedAtUtc)
            .AsNoTracking()
            .ToListAsync(ct);

        return comments.Select(c => MapCommentToDto(c)).ToList();
    }

    public async Task<Result<CommentDto>> CreateCommentAsync(CreateCommentRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<CommentDto>.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;

        // Content moderation validation
        var moderation = await _commentModerationService.ValidateCommentAsync(request.Content, userId, ct);
        if (!moderation.IsApproved)
        {
            return Result<CommentDto>.Failure(moderation.Reason ?? "Comment was rejected by content moderation.");
        }

        var comment = new Comment
        {
            UserId = userId,
            ContentType = request.ContentType,
            ContentId = request.ContentId,
            ParentCommentId = request.ParentCommentId,
            Content = request.Content.Trim(),
            Status = moderation.Status
        };

        _db.Comments.Add(comment);

        // Update comment count on entity if visible
        if (moderation.Status == CommentStatus.Visible)
        {
            if (request.ContentType == ContentType.NewsArticle)
            {
                var a = await _db.Articles.FindAsync([request.ContentId], ct);
                if (a != null) a.CommentCount++;
            }
            else if (request.ContentType == ContentType.PodcastEpisode)
            {
                var ep = await _db.PodcastEpisodes.FindAsync([request.ContentId], ct);
                if (ep != null) ep.CommentCount++;
            }
            else if (request.ContentType == ContentType.AudioTrack)
            {
                var t = await _db.AudioTracks.FindAsync([request.ContentId], ct);
                if (t != null) t.CommentCount++;
            }
        }

        await _db.SaveChangesAsync(ct);

        // Dispatch domain event
        await _domainEvents.DispatchAsync(new CommentCreatedEvent(comment.Id, userId, request.ContentType, request.ContentId, request.ParentCommentId), ct);

        var user = await _db.Users.FindAsync([userId], ct);
        return Result<CommentDto>.Success(new CommentDto(
            comment.Id,
            comment.UserId,
            user?.DisplayName ?? "User",
            user?.AvatarUrl,
            comment.ContentType,
            comment.ContentId,
            comment.ParentCommentId,
            comment.Content,
            comment.IsEdited,
            comment.LikeCount,
            new(),
            comment.CreatedAtUtc
        ));
    }

    public async Task<Result<CommentDto>> UpdateCommentAsync(Guid commentId, UpdateCommentRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<CommentDto>.Failure("User must be authenticated.");

        var comment = await _db.Comments
            .Include(c => c.User)
            .FirstOrDefaultAsync(c => c.Id == commentId && !c.IsDeleted, ct);

        if (comment == null)
            return Result<CommentDto>.Failure("Comment not found.");

        var userId = _currentUser.UserId.Value;
        bool isOwner = comment.UserId == userId;
        bool isStaff = _currentUser.IsInRole(UserRole.Moderator) || _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);

        if (!isOwner && !isStaff)
            return Result<CommentDto>.Failure("Unauthorized to edit this comment.");

        var moderation = await _commentModerationService.ValidateCommentAsync(request.Content, userId, ct);
        if (!moderation.IsApproved)
        {
            return Result<CommentDto>.Failure(moderation.Reason ?? "Comment edit rejected by content moderation.");
        }

        comment.Content = request.Content.Trim();
        comment.IsEdited = true;
        comment.Status = moderation.Status;
        comment.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        return Result<CommentDto>.Success(MapCommentToDto(comment));
    }

    public async Task<Result> DeleteCommentAsync(Guid commentId, CancellationToken ct = default)
    {
        var comment = await _db.Comments.FindAsync([commentId], ct);
        if (comment == null)
            return Result.Failure("Comment not found.");

        bool isOwner = _currentUser.UserId.HasValue && _currentUser.UserId.Value == comment.UserId;
        bool isStaff = _currentUser.IsInRole(UserRole.Moderator) || _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);

        if (!isOwner && !isStaff)
            return Result.Failure("Unauthorized to delete this comment.");

        comment.IsDeleted = true;
        comment.DeletedAtUtc = DateTime.UtcNow;

        // Decrement comment count if visible
        if (comment.ModerationStatus == ModerationStatus.Approved)
        {
            if (comment.ContentType == ContentType.NewsArticle)
            {
                var a = await _db.Articles.FindAsync([comment.ContentId], ct);
                if (a != null) a.CommentCount = Math.Max(0, a.CommentCount - 1);
            }
            else if (comment.ContentType == ContentType.PodcastEpisode)
            {
                var ep = await _db.PodcastEpisodes.FindAsync([comment.ContentId], ct);
                if (ep != null) ep.CommentCount = Math.Max(0, ep.CommentCount - 1);
            }
            else if (comment.ContentType == ContentType.AudioTrack)
            {
                var t = await _db.AudioTracks.FindAsync([comment.ContentId], ct);
                if (t != null) t.CommentCount = Math.Max(0, t.CommentCount - 1);
            }
        }

        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }
    #endregion

    #region Likes
    public async Task<Result<LikeToggleResponse>> ToggleLikeAsync(ContentType contentType, Guid contentId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<LikeToggleResponse>.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var existing = await _db.Likes
            .FirstOrDefaultAsync(l => l.UserId == userId && l.ContentType == contentType && l.ContentId == contentId, ct);

        bool isLiked;
        if (existing != null)
        {
            _db.Likes.Remove(existing);
            await AdjustContentLikeCountAsync(contentType, contentId, -1, ct);
            isLiked = false;
        }
        else
        {
            _db.Likes.Add(new Like
            {
                UserId = userId,
                ContentType = contentType,
                ContentId = contentId
            });
            await AdjustContentLikeCountAsync(contentType, contentId, 1, ct);
            isLiked = true;

            await _domainEvents.DispatchAsync(new ContentLikedEvent(userId, contentType, contentId), ct);
        }

        await _db.SaveChangesAsync(ct);
        var totalLikes = await _db.Likes.CountAsync(l => l.ContentType == contentType && l.ContentId == contentId, ct);
        return Result<LikeToggleResponse>.Success(new LikeToggleResponse(isLiked, totalLikes));
    }

    public async Task<Result<LikeToggleResponse>> AddLikeAsync(ContentType contentType, Guid contentId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<LikeToggleResponse>.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var existing = await _db.Likes
            .FirstOrDefaultAsync(l => l.UserId == userId && l.ContentType == contentType && l.ContentId == contentId, ct);

        if (existing == null)
        {
            _db.Likes.Add(new Like
            {
                UserId = userId,
                ContentType = contentType,
                ContentId = contentId
            });
            await AdjustContentLikeCountAsync(contentType, contentId, 1, ct);
            await _db.SaveChangesAsync(ct);

            await _domainEvents.DispatchAsync(new ContentLikedEvent(userId, contentType, contentId), ct);
        }

        var totalLikes = await _db.Likes.CountAsync(l => l.ContentType == contentType && l.ContentId == contentId, ct);
        return Result<LikeToggleResponse>.Success(new LikeToggleResponse(true, totalLikes));
    }

    public async Task<Result<LikeToggleResponse>> RemoveLikeAsync(ContentType contentType, Guid contentId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<LikeToggleResponse>.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var existing = await _db.Likes
            .FirstOrDefaultAsync(l => l.UserId == userId && l.ContentType == contentType && l.ContentId == contentId, ct);

        if (existing != null)
        {
            _db.Likes.Remove(existing);
            await AdjustContentLikeCountAsync(contentType, contentId, -1, ct);
            await _db.SaveChangesAsync(ct);
        }

        var totalLikes = await _db.Likes.CountAsync(l => l.ContentType == contentType && l.ContentId == contentId, ct);
        return Result<LikeToggleResponse>.Success(new LikeToggleResponse(false, totalLikes));
    }

    public async Task<bool> IsLikedAsync(ContentType contentType, Guid contentId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return false;

        return await _db.Likes.AnyAsync(l => l.UserId == _currentUser.UserId.Value && l.ContentType == contentType && l.ContentId == contentId, ct);
    }
    #endregion

    #region Follows & Subscriptions
    public async Task<Result<FollowStatsDto>> ToggleFollowCreatorAsync(Guid creatorUserId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<FollowStatsDto>.Failure("User must be authenticated.");

        var followerId = _currentUser.UserId.Value;
        if (followerId == creatorUserId)
            return Result<FollowStatsDto>.Failure("Cannot follow yourself.");

        var targetUser = await _db.Users.FindAsync([creatorUserId], ct);
        if (targetUser == null)
            return Result<FollowStatsDto>.Failure("Creator user not found.");

        var existing = await _db.Follows
            .FirstOrDefaultAsync(f => f.FollowerId == followerId && f.FolloweeId == creatorUserId, ct);

        bool isFollowing;
        if (existing != null)
        {
            _db.Follows.Remove(existing);
            isFollowing = false;
        }
        else
        {
            _db.Follows.Add(new Follow { FollowerId = followerId, FolloweeId = creatorUserId, TargetType = FollowTargetType.Creator });
            isFollowing = true;

            await _domainEvents.DispatchAsync(new UserFollowedCreatorEvent(followerId, creatorUserId), ct);
        }

        var creatorProfile = await _db.CreatorProfiles.FirstOrDefaultAsync(cp => cp.UserId == creatorUserId, ct);
        var totalFollowers = await _db.Follows.CountAsync(f => f.FolloweeId == creatorUserId, ct);
        if (creatorProfile != null)
        {
            creatorProfile.FollowerCount = totalFollowers;
        }

        await _db.SaveChangesAsync(ct);
        var totalFollowing = await _db.Follows.CountAsync(f => f.FollowerId == followerId, ct);

        return Result<FollowStatsDto>.Success(new FollowStatsDto(totalFollowers, totalFollowing, isFollowing));
    }

    public async Task<Result> FollowCreatorAsync(Guid creatorUserId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result.Failure("User must be authenticated.");

        var followerId = _currentUser.UserId.Value;
        if (followerId == creatorUserId)
            return Result.Failure("Cannot follow yourself.");

        var targetUser = await _db.Users.FindAsync([creatorUserId], ct);
        if (targetUser == null)
            return Result.Failure("Creator user not found.");

        var existing = await _db.Follows
            .FirstOrDefaultAsync(f => f.FollowerId == followerId && f.FolloweeId == creatorUserId, ct);

        if (existing == null)
        {
            _db.Follows.Add(new Follow { FollowerId = followerId, FolloweeId = creatorUserId, TargetType = FollowTargetType.Creator });

            var creatorProfile = await _db.CreatorProfiles.FirstOrDefaultAsync(cp => cp.UserId == creatorUserId, ct);
            var totalFollowers = await _db.Follows.CountAsync(f => f.FolloweeId == creatorUserId, ct) + 1;
            if (creatorProfile != null)
            {
                creatorProfile.FollowerCount = totalFollowers;
            }

            await _db.SaveChangesAsync(ct);
            await _domainEvents.DispatchAsync(new UserFollowedCreatorEvent(followerId, creatorUserId), ct);
        }

        return Result.Success();
    }

    public async Task<Result> UnfollowCreatorAsync(Guid creatorUserId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result.Failure("User must be authenticated.");

        var followerId = _currentUser.UserId.Value;
        var existing = await _db.Follows
            .FirstOrDefaultAsync(f => f.FollowerId == followerId && f.FolloweeId == creatorUserId, ct);

        if (existing != null)
        {
            _db.Follows.Remove(existing);
            var creatorProfile = await _db.CreatorProfiles.FirstOrDefaultAsync(cp => cp.UserId == creatorUserId, ct);
            var totalFollowers = Math.Max(0, await _db.Follows.CountAsync(f => f.FolloweeId == creatorUserId, ct) - 1);
            if (creatorProfile != null)
            {
                creatorProfile.FollowerCount = totalFollowers;
            }

            await _db.SaveChangesAsync(ct);
        }

        return Result.Success();
    }

    public async Task<PagedList<FollowDto>> GetCreatorFollowersAsync(Guid creatorUserId, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        var query = _db.Follows
            .Include(f => f.Follower)
            .Where(f => f.FolloweeId == creatorUserId)
            .OrderByDescending(f => f.CreatedAtUtc);

        var total = await query.CountAsync(ct);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(f => new FollowDto(
                f.FollowerId,
                f.Follower.DisplayName,
                f.FolloweeId,
                f.Followee.DisplayName,
                f.CreatedAtUtc
            ))
            .ToListAsync(ct);

        return new PagedList<FollowDto>(items, total, page, pageSize);
    }

    public async Task<Result> FollowPodcastAsync(Guid podcastId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var podcast = await _db.Podcasts.FindAsync([podcastId], ct);
        if (podcast == null)
            return Result.Failure("Podcast not found.");

        var existing = await _db.Subscriptions
            .FirstOrDefaultAsync(s => s.UserId == userId && s.TargetType == ContentType.Podcast && s.TargetId == podcastId, ct);

        if (existing == null)
        {
            _db.Subscriptions.Add(new Subscription
            {
                UserId = userId,
                TargetType = ContentType.Podcast,
                TargetId = podcastId
            });
            podcast.SubscriberCount++;
            await _db.SaveChangesAsync(ct);
        }

        return Result.Success();
    }

    public async Task<Result> UnfollowPodcastAsync(Guid podcastId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var existing = await _db.Subscriptions
            .FirstOrDefaultAsync(s => s.UserId == userId && s.TargetType == ContentType.Podcast && s.TargetId == podcastId, ct);

        if (existing != null)
        {
            _db.Subscriptions.Remove(existing);
            var podcast = await _db.Podcasts.FindAsync([podcastId], ct);
            if (podcast != null)
            {
                podcast.SubscriberCount = Math.Max(0, podcast.SubscriberCount - 1);
            }
            await _db.SaveChangesAsync(ct);
        }

        return Result.Success();
    }

    public async Task<Result> FollowRadioStationAsync(Guid radioStationId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var station = await _db.RadioStations.FindAsync([radioStationId], ct);
        if (station == null)
            return Result.Failure("Radio station not found.");

        var existing = await _db.Subscriptions
            .FirstOrDefaultAsync(s => s.UserId == userId && s.TargetType == ContentType.RadioStation && s.TargetId == radioStationId, ct);

        if (existing == null)
        {
            _db.Subscriptions.Add(new Subscription
            {
                UserId = userId,
                TargetType = ContentType.RadioStation,
                TargetId = radioStationId
            });
            await _db.SaveChangesAsync(ct);
        }

        return Result.Success();
    }

    public async Task<Result> UnfollowRadioStationAsync(Guid radioStationId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var existing = await _db.Subscriptions
            .FirstOrDefaultAsync(s => s.UserId == userId && s.TargetType == ContentType.RadioStation && s.TargetId == radioStationId, ct);

        if (existing != null)
        {
            _db.Subscriptions.Remove(existing);
            await _db.SaveChangesAsync(ct);
        }

        return Result.Success();
    }

    public async Task<FollowingListDto> GetFollowingAsync(CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return new FollowingListDto(new(), new(), new());

        var userId = _currentUser.UserId.Value;

        // Followed creators
        var creatorUserIds = await _db.Follows
            .Where(f => f.FollowerId == userId)
            .Select(f => f.FolloweeId)
            .ToListAsync(ct);

        var creators = await _db.CreatorProfiles
            .Include(cp => cp.User)
            .Where(cp => creatorUserIds.Contains(cp.UserId))
            .Select(cp => new CreatorProfileSummaryDto(
                cp.Id,
                cp.UserId,
                cp.Handle,
                cp.DisplayName,
                cp.Bio,
                cp.User.AvatarUrl,
                cp.IsVerified,
                cp.VerificationStatus,
                cp.FollowerCount
            ))
            .ToListAsync(ct);

        // Followed podcasts
        var podcastIds = await _db.Subscriptions
            .Where(s => s.UserId == userId && s.TargetType == ContentType.Podcast)
            .Select(s => s.TargetId)
            .ToListAsync(ct);

        var podcasts = await _db.Podcasts
            .Include(p => p.Creator)
            .Where(p => podcastIds.Contains(p.Id))
            .Select(p => PodcastService.MapToDto(p))
            .ToListAsync(ct);

        // Followed radio stations
        var radioIds = await _db.Subscriptions
            .Where(s => s.UserId == userId && s.TargetType == ContentType.RadioStation)
            .Select(s => s.TargetId)
            .ToListAsync(ct);

        var radioStations = await _db.RadioStations
            .Where(s => radioIds.Contains(s.Id))
            .Select(s => RadioService.MapToDto(s))
            .ToListAsync(ct);

        return new FollowingListDto(creators, podcasts, radioStations);
    }

    public async Task<Result> ToggleSubscriptionAsync(ContentType targetType, Guid targetId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var existing = await _db.Subscriptions
            .FirstOrDefaultAsync(s => s.UserId == userId && s.TargetType == targetType && s.TargetId == targetId, ct);

        if (existing != null)
        {
            _db.Subscriptions.Remove(existing);
            if (targetType == ContentType.Podcast)
            {
                var p = await _db.Podcasts.FindAsync([targetId], ct);
                if (p != null) p.SubscriberCount = Math.Max(0, p.SubscriberCount - 1);
            }
        }
        else
        {
            _db.Subscriptions.Add(new Subscription { UserId = userId, TargetType = targetType, TargetId = targetId });
            if (targetType == ContentType.Podcast)
            {
                var p = await _db.Podcasts.FindAsync([targetId], ct);
                if (p != null) p.SubscriberCount++;
            }
        }

        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }
    #endregion

    #region Saved Items / Bookmarks
    public async Task<Result<SavedItemDto>> SaveItemAsync(ContentType contentType, Guid contentId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result<SavedItemDto>.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var existing = await _db.SavedItems
            .FirstOrDefaultAsync(s => s.UserId == userId && s.ContentType == contentType && s.ContentId == contentId, ct);

        if (existing != null)
        {
            var existingDto = await MapSavedItemToDtoAsync(existing, ct);
            return Result<SavedItemDto>.Success(existingDto);
        }

        var saved = new SavedItem
        {
            UserId = userId,
            ContentType = contentType,
            ContentId = contentId
        };

        _db.SavedItems.Add(saved);
        await _db.SaveChangesAsync(ct);

        await _domainEvents.DispatchAsync(new ContentSavedEvent(userId, contentType, contentId), ct);

        var dto = await MapSavedItemToDtoAsync(saved, ct);
        return Result<SavedItemDto>.Success(dto);
    }

    public async Task<Result> UnsaveItemAsync(Guid savedItemId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var saved = await _db.SavedItems.FindAsync([savedItemId], ct);
        if (saved == null)
            return Result.Failure("Saved item not found.");

        if (saved.UserId != userId)
            return Result.Failure("Unauthorized to unsave this item.");

        _db.SavedItems.Remove(saved);
        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> UnsaveByContentAsync(ContentType contentType, Guid contentId, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var saved = await _db.SavedItems
            .FirstOrDefaultAsync(s => s.UserId == userId && s.ContentType == contentType && s.ContentId == contentId, ct);

        if (saved != null)
        {
            _db.SavedItems.Remove(saved);
            await _db.SaveChangesAsync(ct);
        }

        return Result.Success();
    }

    public async Task<PagedList<SavedItemDto>> GetSavedItemsAsync(ContentType? typeFilter = null, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return new PagedList<SavedItemDto>(new(), 0, page, pageSize);

        var userId = _currentUser.UserId.Value;
        var query = _db.SavedItems
            .Where(s => s.UserId == userId);

        if (typeFilter.HasValue)
        {
            query = query.Where(s => s.ContentType == typeFilter.Value);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(s => s.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var dtoList = new List<SavedItemDto>();
        foreach (var item in items)
        {
            dtoList.Add(await MapSavedItemToDtoAsync(item, ct));
        }

        return new PagedList<SavedItemDto>(dtoList, total, page, pageSize);
    }

    private async Task<SavedItemDto> MapSavedItemToDtoAsync(SavedItem s, CancellationToken ct)
    {
        string title = "Saved Item";
        string? description = null;
        string? imageUrl = null;

        if (s.ContentType == ContentType.NewsArticle)
        {
            var a = await _db.Articles.FindAsync([s.ContentId], ct);
            if (a != null) { title = a.Title; description = a.Summary; imageUrl = a.CoverImageUrl; }
        }
        else if (s.ContentType == ContentType.Podcast)
        {
            var p = await _db.Podcasts.FindAsync([s.ContentId], ct);
            if (p != null) { title = p.Title; description = p.Description; imageUrl = p.CoverImageUrl; }
        }
        else if (s.ContentType == ContentType.PodcastEpisode)
        {
            var ep = await _db.PodcastEpisodes.Include(e => e.Podcast).FirstOrDefaultAsync(e => e.Id == s.ContentId, ct);
            if (ep != null) { title = ep.Title; description = ep.Description; imageUrl = ep.Podcast?.CoverImageUrl; }
        }
        else if (s.ContentType == ContentType.AudioTrack)
        {
            var t = await _db.AudioTracks.FindAsync([s.ContentId], ct);
            if (t != null) { title = t.Title; description = t.Description; imageUrl = t.ArtworkUrl; }
        }
        else if (s.ContentType == ContentType.Book)
        {
            var b = await _db.Books.FindAsync([s.ContentId], ct);
            if (b != null) { title = b.Title; description = b.Description; imageUrl = b.CoverImageUrl; }
        }

        return new SavedItemDto(s.Id, s.UserId, s.ContentType, s.ContentId, title, description, imageUrl, s.CreatedAtUtc);
    }
    #endregion

    #region Listening History & Continue Listening
    public async Task<Result> RecordListeningProgressAsync(RecordListeningProgressRequest request, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var history = await _db.ListeningHistories
            .FirstOrDefaultAsync(h => h.UserId == userId && h.ContentType == request.ContentType && h.ContentId == request.ContentId, ct);

        if (history == null)
        {
            history = new ListeningHistory
            {
                UserId = userId,
                ContentType = request.ContentType,
                ContentId = request.ContentId,
                ProgressSeconds = request.ProgressSeconds,
                TotalDurationSeconds = request.TotalDurationSeconds,
                IsCompleted = request.IsCompleted,
                PlayedAtUtc = DateTime.UtcNow
            };
            _db.ListeningHistories.Add(history);
        }
        else
        {
            history.ProgressSeconds = request.ProgressSeconds;
            history.TotalDurationSeconds = request.TotalDurationSeconds;
            history.IsCompleted = request.IsCompleted;
            history.PlayedAtUtc = DateTime.UtcNow;
            history.UpdatedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<List<ListeningHistoryDto>> GetUserListeningHistoryAsync(CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return new();

        var userId = _currentUser.UserId.Value;
        var histories = await _db.ListeningHistories
            .Where(h => h.UserId == userId)
            .OrderByDescending(h => h.PlayedAtUtc)
            .Take(50)
            .ToListAsync(ct);

        var result = new List<ListeningHistoryDto>();
        foreach (var h in histories)
        {
            string title = "Audio";
            string? artwork = null;

            if (h.ContentType == ContentType.PodcastEpisode)
            {
                var ep = await _db.PodcastEpisodes.Include(e => e.Podcast).FirstOrDefaultAsync(e => e.Id == h.ContentId, ct);
                if (ep != null) { title = ep.Title; artwork = ep.Podcast?.CoverImageUrl; }
            }
            else if (h.ContentType == ContentType.AudioTrack)
            {
                var t = await _db.AudioTracks.FindAsync([h.ContentId], ct);
                if (t != null) { title = t.Title; artwork = t.ArtworkUrl; }
            }
            else if (h.ContentType == ContentType.RadioStation)
            {
                var s = await _db.RadioStations.FindAsync([h.ContentId], ct);
                if (s != null) { title = s.Name; artwork = s.ArtworkUrl; }
            }

            result.Add(new ListeningHistoryDto(h.Id, h.ContentType, h.ContentId, title, artwork, h.ProgressSeconds, h.TotalDurationSeconds, h.IsCompleted, h.PlayedAtUtc));
        }

        return result;
    }

    public async Task<List<ContinueListeningDto>> GetContinueListeningAsync(int limit = 10, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return new();

        var userId = _currentUser.UserId.Value;
        var histories = await _db.ListeningHistories
            .Where(h => h.UserId == userId && !h.IsCompleted && h.ProgressSeconds > 0)
            .OrderByDescending(h => h.PlayedAtUtc)
            .Take(limit)
            .ToListAsync(ct);

        var result = new List<ContinueListeningDto>();
        foreach (var h in histories)
        {
            string title = "Audio";
            string? artwork = null;
            string? creatorName = null;

            if (h.ContentType == ContentType.PodcastEpisode)
            {
                var ep = await _db.PodcastEpisodes.Include(e => e.Podcast).ThenInclude(p => p.Creator).FirstOrDefaultAsync(e => e.Id == h.ContentId, ct);
                if (ep != null)
                {
                    title = ep.Title;
                    artwork = ep.Podcast?.CoverImageUrl;
                    creatorName = ep.Podcast?.Creator?.DisplayName ?? ep.Podcast?.AuthorName;
                }
            }
            else if (h.ContentType == ContentType.AudioTrack)
            {
                var t = await _db.AudioTracks.Include(tr => tr.Creator).FirstOrDefaultAsync(tr => tr.Id == h.ContentId, ct);
                if (t != null)
                {
                    title = t.Title;
                    artwork = t.ArtworkUrl;
                    creatorName = t.Creator?.DisplayName ?? "Creator";
                }
            }

            result.Add(new ContinueListeningDto(
                h.Id,
                h.MediaId,
                h.ContentType,
                h.ContentId,
                title,
                artwork,
                creatorName,
                h.ProgressSeconds,
                h.TotalDurationSeconds,
                h.IsCompleted,
                h.PlayedAtUtc
            ));
        }

        return result;
    }
    #endregion

    #region Reading History & Continue Reading
    public async Task<Result> RecordReadingProgressAsync(Guid bookId, Guid? chapterId, int position, decimal percentage, bool isCompleted, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Result.Failure("User must be authenticated.");

        var userId = _currentUser.UserId.Value;
        var history = await _db.ReadingHistories
            .FirstOrDefaultAsync(h => h.UserId == userId && h.BookId == bookId, ct);

        if (history == null)
        {
            history = new ReadingHistory
            {
                UserId = userId,
                BookId = bookId,
                ChapterId = chapterId,
                Position = position,
                Completed = isCompleted,
                LastReadAtUtc = DateTime.UtcNow
            };
            _db.ReadingHistories.Add(history);
        }
        else
        {
            history.ChapterId = chapterId;
            history.Position = position;
            history.Completed = isCompleted;
            history.LastReadAtUtc = DateTime.UtcNow;
            history.UpdatedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<List<ContinueReadingDto>> GetContinueReadingAsync(int limit = 10, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return new();

        var userId = _currentUser.UserId.Value;
        var histories = await _db.ReadingHistories
            .Include(h => h.Book)
            .Include(h => h.Chapter)
            .Where(h => h.UserId == userId && !h.Completed)
            .OrderByDescending(h => h.LastReadAtUtc)
            .Take(limit)
            .ToListAsync(ct);

        return histories.Select(h => new ContinueReadingDto(
            h.Id,
            h.BookId,
            h.Book.Title,
            h.Book.CoverImageUrl,
            h.Book.AuthorNames,
            h.ChapterId,
            h.Chapter?.Title,
            h.Position,
            0m,
            h.LastReadAtUtc,
            h.Completed
        )).ToList();
    }

    public async Task<List<ReadingHistoryItemDto>> GetReadingHistoryAsync(int limit = 20, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return new();

        var userId = _currentUser.UserId.Value;
        var histories = await _db.ReadingHistories
            .Include(h => h.Book)
            .Include(h => h.Chapter)
            .Where(h => h.UserId == userId)
            .OrderByDescending(h => h.LastReadAtUtc)
            .Take(limit)
            .ToListAsync(ct);

        return histories.Select(h => new ReadingHistoryItemDto(
            h.Id,
            h.BookId,
            h.Book.Title,
            h.Book.CoverImageUrl,
            h.Book.AuthorNames,
            h.ChapterId,
            h.Chapter?.Title,
            h.Position,
            h.LastReadAtUtc,
            h.Completed
        )).ToList();
    }
    #endregion

    private async Task AdjustContentLikeCountAsync(ContentType type, Guid contentId, int delta, CancellationToken ct)
    {
        if (type == ContentType.NewsArticle)
        {
            var a = await _db.Articles.FindAsync([contentId], ct);
            if (a != null) a.LikeCount = Math.Max(0, a.LikeCount + delta);
        }
        else if (type == ContentType.PodcastEpisode)
        {
            var ep = await _db.PodcastEpisodes.FindAsync([contentId], ct);
            if (ep != null) ep.LikeCount = Math.Max(0, ep.LikeCount + delta);
        }
        else if (type == ContentType.AudioTrack)
        {
            var t = await _db.AudioTracks.FindAsync([contentId], ct);
            if (t != null) t.LikeCount = Math.Max(0, t.LikeCount + delta);
        }
        else if (type == ContentType.Book)
        {
            var b = await _db.Books.FindAsync([contentId], ct);
            if (b != null) b.LikeCount = Math.Max(0, b.LikeCount + delta);
        }
        else if (type == ContentType.Comment)
        {
            var c = await _db.Comments.FindAsync([contentId], ct);
            if (c != null) c.LikeCount = Math.Max(0, c.LikeCount + delta);
        }
    }

    private static CommentDto MapCommentToDto(Comment c) => new(
        c.Id,
        c.UserId,
        c.User?.DisplayName ?? "User",
        c.User?.AvatarUrl,
        c.ContentType,
        c.ContentId,
        c.ParentCommentId,
        c.Content,
        c.IsEdited,
        c.LikeCount,
        c.Replies.Where(r => !r.IsDeleted && r.ModerationStatus == ModerationStatus.Approved).Select(r => MapCommentToDto(r)).ToList(),
        c.CreatedAtUtc
    );
}
