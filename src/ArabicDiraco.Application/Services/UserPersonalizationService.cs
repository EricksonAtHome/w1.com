using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Services;

public class UserPersonalizationService : IUserPersonalizationService
{
    private readonly IApplicationDbContext _db;
    private readonly IAuditService _auditService;

    public UserPersonalizationService(IApplicationDbContext db, IAuditService auditService)
    {
        _db = db;
        _auditService = auditService;
    }

    public async Task<UserPreferenceDto> GetPreferencesAsync(Guid userId, CancellationToken ct = default)
    {
        var pref = await _db.UserPreferences.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (pref == null)
        {
            pref = new UserPreference
            {
                UserId = userId,
                Language = "en",
                Country = "US",
                ThemePreference = "system",
                ExplicitContentAllowed = false,
                AutoplayEnabled = true,
                EmailNotificationsEnabled = true,
                PushNotificationsEnabled = true,
                PersonalizedRecommendationsEnabled = true
            };
            _db.UserPreferences.Add(pref);
            await _db.SaveChangesAsync(ct);
        }

        return new UserPreferenceDto(
            pref.UserId,
            pref.Language,
            pref.Country,
            pref.ThemePreference,
            pref.ExplicitContentAllowed,
            pref.AutoplayEnabled,
            pref.EmailNotificationsEnabled,
            pref.PushNotificationsEnabled,
            pref.PersonalizedRecommendationsEnabled,
            pref.CreatedAtUtc,
            pref.UpdatedAtUtc
        );
    }

    public async Task<UserPreferenceDto> UpdatePreferencesAsync(Guid userId, UpdateUserPreferenceRequest request, CancellationToken ct = default)
    {
        var pref = await _db.UserPreferences.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (pref == null)
        {
            pref = new UserPreference { UserId = userId };
            _db.UserPreferences.Add(pref);
        }

        if (request.Language != null) pref.Language = request.Language;
        if (request.Country != null) pref.Country = request.Country;
        if (request.ThemePreference != null) pref.ThemePreference = request.ThemePreference;
        if (request.ExplicitContentAllowed.HasValue) pref.ExplicitContentAllowed = request.ExplicitContentAllowed.Value;
        if (request.AutoplayEnabled.HasValue) pref.AutoplayEnabled = request.AutoplayEnabled.Value;
        if (request.EmailNotificationsEnabled.HasValue) pref.EmailNotificationsEnabled = request.EmailNotificationsEnabled.Value;
        if (request.PushNotificationsEnabled.HasValue) pref.PushNotificationsEnabled = request.PushNotificationsEnabled.Value;
        if (request.PersonalizedRecommendationsEnabled.HasValue) pref.PersonalizedRecommendationsEnabled = request.PersonalizedRecommendationsEnabled.Value;

        pref.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return new UserPreferenceDto(
            pref.UserId,
            pref.Language,
            pref.Country,
            pref.ThemePreference,
            pref.ExplicitContentAllowed,
            pref.AutoplayEnabled,
            pref.EmailNotificationsEnabled,
            pref.PushNotificationsEnabled,
            pref.PersonalizedRecommendationsEnabled,
            pref.CreatedAtUtc,
            pref.UpdatedAtUtc
        );
    }

    public async Task<List<UserInterestDto>> GetInterestsAsync(Guid userId, CancellationToken ct = default)
    {
        return await _db.UserInterests
            .Where(ui => ui.UserId == userId)
            .Include(ui => ui.Category)
            .OrderByDescending(ui => ui.Weight)
            .Select(ui => new UserInterestDto(
                ui.CategoryId,
                ui.Category != null ? ui.Category.Name : "Category",
                ui.Category != null ? ui.Category.Slug : "category",
                ui.Weight,
                ui.CreatedAtUtc
            ))
            .ToListAsync(ct);
    }

    public async Task<List<UserInterestDto>> UpdateInterestsAsync(Guid userId, UpdateUserInterestsRequest request, CancellationToken ct = default)
    {
        var existing = await _db.UserInterests.Where(ui => ui.UserId == userId).ToListAsync(ct);
        _db.UserInterests.RemoveRange(existing);

        if (request.Interests != null && request.Interests.Count > 0)
        {
            foreach (var item in request.Interests)
            {
                var catExists = await _db.Categories.AnyAsync(c => c.Id == item.CategoryId, ct);
                if (catExists)
                {
                    _db.UserInterests.Add(new UserInterest
                    {
                        UserId = userId,
                        CategoryId = item.CategoryId,
                        Weight = Math.Clamp(item.Weight, 0.1, 5.0)
                    });
                }
            }
        }

        await _db.SaveChangesAsync(ct);
        return await GetInterestsAsync(userId, ct);
    }

    public async Task<Result> CompleteOnboardingAsync(Guid userId, CompleteOnboardingRequest request, CancellationToken ct = default)
    {
        var user = await _db.Users.FindAsync([userId], ct);
        if (user == null)
            return Result.Failure("User not found.");

        user.OnboardingCompletedAtUtc = DateTime.UtcNow;
        user.UpdatedAtUtc = DateTime.UtcNow;

        if (request.CategoryIds != null && request.CategoryIds.Count > 0)
        {
            foreach (var catId in request.CategoryIds.Distinct())
            {
                var exists = await _db.UserInterests.AnyAsync(ui => ui.UserId == userId && ui.CategoryId == catId, ct);
                if (!exists && await _db.Categories.AnyAsync(c => c.Id == catId, ct))
                {
                    _db.UserInterests.Add(new UserInterest
                    {
                        UserId = userId,
                        CategoryId = catId,
                        Weight = 1.0
                    });
                }
            }
        }

        if (request.CreatorIds != null && request.CreatorIds.Count > 0)
        {
            foreach (var creatorId in request.CreatorIds.Distinct())
            {
                var alreadyFollowing = await _db.Follows.AnyAsync(f => f.FollowerId == userId && f.FolloweeId == creatorId && f.TargetType == FollowTargetType.Creator, ct);
                if (!alreadyFollowing && await _db.Users.AnyAsync(u => u.Id == creatorId, ct))
                {
                    _db.Follows.Add(new Follow
                    {
                        FollowerId = userId,
                        FolloweeId = creatorId,
                        TargetType = FollowTargetType.Creator
                    });
                }
            }
        }

        if (request.PodcastIds != null && request.PodcastIds.Count > 0)
        {
            foreach (var podId in request.PodcastIds.Distinct())
            {
                var alreadySubscribed = await _db.Subscriptions.AnyAsync(s => s.UserId == userId && s.TargetId == podId && s.TargetType == ContentType.Podcast, ct);
                if (!alreadySubscribed && await _db.Podcasts.AnyAsync(p => p.Id == podId, ct))
                {
                    _db.Subscriptions.Add(new Subscription
                    {
                        UserId = userId,
                        TargetType = ContentType.Podcast,
                        TargetId = podId
                    });
                }
            }
        }

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("OnboardingCompleted", nameof(User), userId.ToString(), null, ct);
        return Result.Success();
    }

    public async Task<UserNotificationPreferenceDto> GetNotificationPreferencesAsync(Guid userId, CancellationToken ct = default)
    {
        var pref = await _db.UserNotificationPreferences.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (pref == null)
        {
            pref = new UserNotificationPreference
            {
                UserId = userId,
                PushEnabled = true,
                EmailEnabled = true,
                CreatorUpdates = true,
                PodcastUpdates = true,
                BreakingNews = true,
                Recommendations = true
            };
            _db.UserNotificationPreferences.Add(pref);
            await _db.SaveChangesAsync(ct);
        }

        return new UserNotificationPreferenceDto(
            pref.UserId,
            pref.PushEnabled,
            pref.EmailEnabled,
            pref.CreatorUpdates,
            pref.PodcastUpdates,
            pref.BreakingNews,
            pref.Recommendations
        );
    }

    public async Task<UserNotificationPreferenceDto> UpdateNotificationPreferencesAsync(Guid userId, UpdateNotificationPreferenceRequest request, CancellationToken ct = default)
    {
        var pref = await _db.UserNotificationPreferences.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (pref == null)
        {
            pref = new UserNotificationPreference { UserId = userId };
            _db.UserNotificationPreferences.Add(pref);
        }

        if (request.PushEnabled.HasValue) pref.PushEnabled = request.PushEnabled.Value;
        if (request.EmailEnabled.HasValue) pref.EmailEnabled = request.EmailEnabled.Value;
        if (request.CreatorUpdates.HasValue) pref.CreatorUpdates = request.CreatorUpdates.Value;
        if (request.PodcastUpdates.HasValue) pref.PodcastUpdates = request.PodcastUpdates.Value;
        if (request.BreakingNews.HasValue) pref.BreakingNews = request.BreakingNews.Value;
        if (request.Recommendations.HasValue) pref.Recommendations = request.Recommendations.Value;

        pref.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return new UserNotificationPreferenceDto(
            pref.UserId,
            pref.PushEnabled,
            pref.EmailEnabled,
            pref.CreatorUpdates,
            pref.PodcastUpdates,
            pref.BreakingNews,
            pref.Recommendations
        );
    }

    public async Task<Result> AnonymizeAndScheduleDeletionAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _db.Users.FindAsync([userId], ct);
        if (user == null)
            return Result.Failure("User not found.");

        // Anonymize personal attributes while preserving required audit and financial integrity
        var anonymizedId = Guid.NewGuid().ToString("N")[..8];
        user.Email = $"deleted_user_{anonymizedId}@anonymized.diraco.internal";
        user.Username = $"deleted_user_{anonymizedId}";
        user.DisplayName = "Former Arabic Diraco User";
        user.Bio = null;
        user.AvatarUrl = null;
        user.Status = UserStatus.Suspended;
        user.IsAnonymized = true;
        user.UpdatedAtUtc = DateTime.UtcNow;

        // Revoke all refresh tokens
        var tokens = await _db.RefreshTokens.Where(r => r.UserId == userId && !r.IsRevoked).ToListAsync(ct);
        foreach (var t in tokens)
        {
            t.IsRevoked = true;
            t.RevokedAtUtc = DateTime.UtcNow;
        }

        // Delete registered devices
        var devices = await _db.UserDevices.Where(d => d.UserId == userId).ToListAsync(ct);
        _db.UserDevices.RemoveRange(devices);

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("UserAccountAnonymized", nameof(User), userId.ToString(), null, ct);
        return Result.Success();
    }

    public async Task<UserDataExportDto> ExportUserDataAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _db.Users.FindAsync([userId], ct);
        var pref = await GetPreferencesAsync(userId, ct);
        var interests = await GetInterestsAsync(userId, ct);

        var followedCreators = await _db.Follows
            .Where(f => f.FollowerId == userId && f.TargetType == FollowTargetType.Creator)
            .Include(f => f.Followee)
            .Select(f => f.Followee != null ? f.Followee.DisplayName : f.FolloweeId.ToString())
            .ToListAsync(ct);

        var savedItems = await _db.SavedItems
            .Where(s => s.UserId == userId)
            .Select(s => s.ContentType.ToString() + ": " + s.ContentId.ToString())
            .ToListAsync(ct);

        var playlistTitles = await _db.Playlists
            .Where(p => p.UserId == userId)
            .Select(p => p.Title)
            .ToListAsync(ct);

        var recentComments = await _db.Comments
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Take(20)
            .Select(c => c.Content)
            .ToListAsync(ct);

        await _auditService.LogAsync("UserDataExported", nameof(User), userId.ToString(), null, ct);

        return new UserDataExportDto(
            userId,
            user?.Username ?? string.Empty,
            user?.Email ?? string.Empty,
            user?.DisplayName ?? string.Empty,
            user?.Bio,
            user?.CreatedAtUtc ?? DateTime.UtcNow,
            pref,
            interests,
            followedCreators,
            savedItems,
            playlistTitles,
            recentComments,
            DateTime.UtcNow
        );
    }
}
