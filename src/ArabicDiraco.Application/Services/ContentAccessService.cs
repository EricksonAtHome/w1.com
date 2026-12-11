using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Services;

public class ContentAccessService : IContentAccessService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public ContentAccessService(IApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<ContentAccessCheckResultDto> CheckAccessAsync(Guid? userId, ContentType contentType, Guid contentId, CancellationToken ct = default)
    {
        // 1. Check Admin / SuperAdmin override
        if (userId.HasValue && (_currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin)))
        {
            return new ContentAccessCheckResultDto(true, "ADMIN", "Administrator access granted.");
        }

        ContentAccessTier tier = ContentAccessTier.Free;
        Guid? creatorUserId = null;

        switch (contentType)
        {
            case ContentType.Article or ContentType.NewsArticle or ContentType.UserArticle:
                var article = await _db.Articles.FindAsync([contentId], ct);
                if (article != null)
                {
                    tier = article.AccessTier;
                    creatorUserId = article.AuthorId;
                }
                break;

            case ContentType.PodcastEpisode:
                var episode = await _db.PodcastEpisodes.Include(e => e.Podcast).FirstOrDefaultAsync(e => e.Id == contentId, ct);
                if (episode != null)
                {
                    tier = episode.AccessTier;
                    creatorUserId = episode.Podcast?.CreatorId;
                }
                break;

            case ContentType.AudioTrack:
                var track = await _db.AudioTracks.FindAsync([contentId], ct);
                if (track != null)
                {
                    tier = track.AccessTier;
                    creatorUserId = track.CreatorId;
                }
                break;

            case ContentType.Book:
                var book = await _db.Books.FindAsync([contentId], ct);
                if (book != null)
                {
                    tier = book.AccessTier;
                    creatorUserId = book.CreatorId;
                }
                break;

            default:
                // Other content types default to Free
                tier = ContentAccessTier.Free;
                break;
        }

        // Free content is always accessible
        if (tier == ContentAccessTier.Free)
        {
            return new ContentAccessCheckResultDto(true, "FREE");
        }

        // If not logged in, protected content cannot be accessed
        if (!userId.HasValue)
        {
            return new ContentAccessCheckResultDto(false, "NOT_AUTHORIZED", "Authentication required to access protected content.");
        }

        // 2. Creator owns their own content
        if (creatorUserId.HasValue && creatorUserId.Value == userId.Value)
        {
            return new ContentAccessCheckResultDto(true, "OWNER", "Owner access granted.");
        }

        // 3. Check Active Platform Promotions (e.g. FreeWeekend)
        var now = DateTime.UtcNow;
        var activePromotion = await _db.Promotions
            .Where(p => p.IsActive && p.StartsAtUtc <= now && (p.ExpiresAtUtc == null || p.ExpiresAtUtc >= now))
            .AnyAsync(p => p.Type.ToLower() == "freeweekend" || p.Type.ToLower() == "free", ct);

        if (activePromotion)
        {
            return new ContentAccessCheckResultDto(true, "PROMOTION", "Unlocked by active platform promotion.");
        }

        // 4. Check explicit ContentEntitlement (Purchase, Promotion, Admin)
        var entitlement = await _db.ContentEntitlements
            .Where(e => e.UserId == userId.Value && e.ContentType == contentType && e.ContentId == contentId)
            .FirstOrDefaultAsync(ct);

        if (entitlement != null && entitlement.IsValid)
        {
            var reason = entitlement.Source switch
            {
                EntitlementSource.Purchase => "PURCHASE",
                EntitlementSource.Subscription => "SUBSCRIPTION",
                EntitlementSource.Promotion => "PROMOTION",
                EntitlementSource.Admin => "ADMIN",
                _ => "SUBSCRIPTION"
            };
            return new ContentAccessCheckResultDto(true, reason, "Direct entitlement active.");
        }

        // 5. If SubscriberOnly, check active CreatorSubscription
        if (tier == ContentAccessTier.SubscriberOnly && creatorUserId.HasValue)
        {
            var sub = await _db.CreatorSubscriptions
                .Where(s => s.UserId == userId.Value && s.CreatorId == creatorUserId.Value && s.ExpiresAtUtc >= now)
                .Where(s => s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trial)
                .FirstOrDefaultAsync(ct);

            if (sub != null)
            {
                return new ContentAccessCheckResultDto(true, "SUBSCRIPTION", "Creator subscription active.");
            }
        }

        return new ContentAccessCheckResultDto(
            false,
            "NOT_AUTHORIZED",
            tier == ContentAccessTier.SubscriberOnly ? "This content requires an active creator subscription." : "This premium content requires purchase."
        );
    }
}
