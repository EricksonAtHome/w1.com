using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

public record UserPreferenceDto(
    Guid UserId,
    string Language,
    string Country,
    string ThemePreference,
    bool ExplicitContentAllowed,
    bool AutoplayEnabled,
    bool EmailNotificationsEnabled,
    bool PushNotificationsEnabled,
    bool PersonalizedRecommendationsEnabled,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc
);

public record UpdateUserPreferenceRequest(
    string? Language,
    string? Country,
    string? ThemePreference,
    bool? ExplicitContentAllowed,
    bool? AutoplayEnabled,
    bool? EmailNotificationsEnabled,
    bool? PushNotificationsEnabled,
    bool? PersonalizedRecommendationsEnabled
);

public record UserInterestDto(
    Guid CategoryId,
    string CategoryName,
    string CategorySlug,
    double Weight,
    DateTime CreatedAtUtc
);

public record UserInterestItemRequest(
    Guid CategoryId,
    double Weight = 1.0
);

public record UpdateUserInterestsRequest(
    List<UserInterestItemRequest> Interests
);

public record CompleteOnboardingRequest(
    List<Guid>? CategoryIds = null,
    List<Guid>? CreatorIds = null,
    List<Guid>? PodcastIds = null
);

public record UserNotificationPreferenceDto(
    Guid UserId,
    bool PushEnabled,
    bool EmailEnabled,
    bool CreatorUpdates,
    bool PodcastUpdates,
    bool BreakingNews,
    bool Recommendations
);

public record UpdateNotificationPreferenceRequest(
    bool? PushEnabled,
    bool? EmailEnabled,
    bool? CreatorUpdates,
    bool? PodcastUpdates,
    bool? BreakingNews,
    bool? Recommendations
);

public record UserSecuritySessionDto(
    Guid Id,
    string? DeviceId,
    string DeviceType,
    string Platform,
    string AppVersion,
    string? MaskedIpAddress,
    DateTime CreatedAtUtc,
    DateTime LastActiveAtUtc,
    bool IsCurrent
);

public record UserDataExportDto(
    Guid UserId,
    string Username,
    string Email,
    string DisplayName,
    string? Bio,
    DateTime CreatedAtUtc,
    UserPreferenceDto? Preferences,
    List<UserInterestDto> Interests,
    List<string> FollowedCreators,
    List<string> SavedItemTitles,
    List<string> PlaylistTitles,
    List<string> RecentComments,
    DateTime ExportedAtUtc
);
