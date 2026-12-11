using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Interfaces;

public interface ITokenService
{
    string GenerateAccessToken(User user);
    RefreshToken GenerateRefreshToken(Guid userId, string? ipAddress, string? userAgent);
    Guid? ValidateAccessToken(string token);
}

/// <summary>
/// Whether money can be taken right now. Every flow that records a charge asks this first, so nothing is marked paid
/// unless a payment provider really takes the money (only simulated payments in development and tests).
/// </summary>
public interface IPaymentAvailability
{
    /// <summary>Null when payments can be taken, otherwise why not.</summary>
    string? RefusalReason();
}

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Email { get; }
    UserRole? Role { get; }
    bool IsAuthenticated { get; }
    bool IsInRole(UserRole role);
}

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string passwordHash);
}

public record StorageMetadata(
    string StorageKey,
    long ContentLength,
    string ContentType,
    DateTimeOffset? LastModified,
    string? ETag
);

public interface IStorageService
{
    Task<string> UploadAsync(Stream stream, string storageKey, string contentType, CancellationToken ct = default);
    Task<Stream?> DownloadAsync(string storageKey, CancellationToken ct = default);
    Task<bool> DeleteAsync(string storageKey, CancellationToken ct = default);
    Task<bool> ExistsAsync(string storageKey, CancellationToken ct = default);
    Task<StorageMetadata?> GetMetadataAsync(string storageKey, CancellationToken ct = default);
    Task<string> CreateSignedUrlAsync(string storageKey, TimeSpan expiry, HttpMethod? httpMethod = null, CancellationToken ct = default);

    // Backward compatibility methods
    Task<Stream?> GetFileStreamAsync(string storageKey, CancellationToken ct = default);
    string GetPublicUrl(string storageKey);
    string GenerateSecureMediaToken(string storageKey, TimeSpan expiry);
    bool ValidateMediaToken(string storageKey, string token);
}

public record AudioMetadataResult(
    double DurationSeconds,
    int BitrateKbps,
    int SampleRate,
    int Channels,
    string Codec,
    string Format,
    string? WaveformDataJson
);

public record AudioTranscodeResult(
    Stream StreamingStream,
    string StorageKeySuffix,
    string ContentType,
    int BitrateKbps
);

public record HlsAsset(
    string RelativePath,
    byte[] Content,
    string ContentType
);

public record AudioHlsResult(
    string MasterManifestRelativePath,
    List<int> Qualities,
    List<HlsAsset> Assets,
    byte[]? CompatibleAudioContent,
    string CompatibleAudioFileName
);

public interface IAudioProcessor
{
    Task<AudioMetadataResult> ExtractMetadataAsync(Stream stream, string fileName, CancellationToken ct = default);
    Task<AudioTranscodeResult> TranscodeToStreamingFormatAsync(Stream inputStream, string inputFileName, CancellationToken ct = default);
    Task<AudioHlsResult> GenerateHlsAsync(Stream inputStream, string inputFileName, int? sourceBitrateKbps = null, CancellationToken ct = default);
    Task<bool> ValidateAudioFileAsync(Stream stream, string fileName, CancellationToken ct = default);
}

public record ImageDimensionsResult(int Width, int Height, string Format);

public record ImageVariantsResult(
    Stream? ThumbnailStream,
    string? ThumbnailSuffix,
    Stream? MediumStream,
    string? MediumSuffix
);

public interface IImageProcessor
{
    Task<ImageDimensionsResult> ExtractDimensionsAsync(Stream stream, string fileName, CancellationToken ct = default);
    Task<ImageVariantsResult> GenerateVariantsAsync(Stream inputStream, string inputFileName, CancellationToken ct = default);
    Task<bool> ValidateImageFileAsync(Stream stream, string fileName, CancellationToken ct = default);
}

public record MediaMetadataResult(
    int? DurationSeconds,
    int? Width,
    int? Height,
    int? BitrateKbps,
    string? Codec,
    string? ThumbnailUrl,
    string? WaveformDataJson
);

public interface IMediaProcessor
{
    Task ProcessMediaAsync(Guid mediaId, CancellationToken ct = default);
    Task<MediaMetadataResult> ExtractMetadataAsync(Stream fileStream, string fileName, MediaType mediaType, CancellationToken ct = default);
    Task<bool> ValidateFileAsync(Stream fileStream, string fileName, MediaType mediaType, CancellationToken ct = default);
}

public interface IMediaProcessingQueue
{
    ValueTask EnqueueAsync(Guid mediaId, CancellationToken ct = default);
    ValueTask<Guid> DequeueAsync(CancellationToken ct = default);
}

public interface ICdnService
{
    string GetPublicUrl(string storageKey);
    string GetSignedUrl(string storageKey, TimeSpan expiry);
    bool ValidateSignedUrlToken(string storageKey, string token);
    Task<bool> PurgeAsync(IEnumerable<string> storageKeysOrUrls, CancellationToken ct = default);
}

public interface IMultipartUploadService
{
    Task<string> InitiateMultipartUploadAsync(string storageKey, string contentType, CancellationToken ct = default);
    Task<string> UploadPartAsync(string storageKey, string uploadId, int partNumber, Stream content, CancellationToken ct = default);
    Task<bool> CompleteMultipartUploadAsync(string storageKey, string uploadId, IEnumerable<(int PartNumber, string ETag)> parts, CancellationToken ct = default);
    Task<bool> AbortMultipartUploadAsync(string storageKey, string uploadId, CancellationToken ct = default);
}

public interface IMediaUploadPolicy
{
    long GetMaxUploadSizeBytes(UserRole role, MediaType mediaType);
    bool IsAllowedMediaType(UserRole role, MediaType mediaType);
}

public record StorageUsageResult(long UsedBytes, long LimitBytes, long RemainingBytes);

public interface IStorageQuotaService
{
    Task<StorageUsageResult> GetCreatorStorageUsageAsync(Guid creatorUserId, CancellationToken ct = default);
    Task<bool> HasAvailableQuotaAsync(Guid creatorUserId, long uploadSizeBytes, CancellationToken ct = default);
    long GetRoleQuotaBytes(UserRole role);
}

public record MagicBytesValidationResult(bool IsValid, string DetectedFormat, string? ErrorMessage);

public interface IUploadValidationService
{
    Task<MagicBytesValidationResult> ValidateFileAsync(Stream stream, string fileName, string contentType, MediaType mediaType, CancellationToken ct = default);
}

public interface IStorageCleanupService
{
    Task<int> CleanupAbandonedUploadsAsync(TimeSpan olderThan, CancellationToken ct = default);
    Task<int> CleanupSoftDeletedMediaAsync(TimeSpan olderThan, CancellationToken ct = default);
}

public interface IVideoProcessor
{
    Task<bool> ValidateVideoFileAsync(Stream stream, string fileName, CancellationToken ct = default);
    Task<MediaMetadataResult> ExtractMetadataAsync(Stream stream, string fileName, CancellationToken ct = default);
}

public interface IMediaProcessingJobService
{
    Task<MediaProcessingJob> CreateJobAsync(Guid mediaId, JobType jobType, CancellationToken ct = default);
    Task<MediaProcessingJob> CreateJobAsync(Guid mediaId, JobType jobType, JobPriority priority, CancellationToken ct = default);
    Task<MediaProcessingJob?> ClaimNextJobAsync(string workerId, CancellationToken ct = default);
    Task UpdateProgressAsync(Guid jobId, int progress, CancellationToken ct = default);
    Task UpdateHeartbeatAsync(Guid jobId, CancellationToken ct = default);
    Task CompleteJobAsync(Guid jobId, CancellationToken ct = default);
    Task FailJobAsync(Guid jobId, Exception ex, bool isPermanent, CancellationToken ct = default);
    Task CancelJobAsync(Guid jobId, CancellationToken ct = default);
    Task<int> ReclaimStuckJobsAsync(TimeSpan timeout, CancellationToken ct = default);
    Task<bool> RetryDeadLetterJobAsync(Guid jobId, CancellationToken ct = default);
    Task<List<MediaProcessingJob>> GetDeadLetterJobsAsync(int page = 1, int pageSize = 50, CancellationToken ct = default);
}

public interface IUploadLimitService : IMediaUploadPolicy
{
}

public interface IFeatureFlagService
{
    bool IsEnabled(string featureKey);
    Task<bool> IsEnabledAsync(string featureKey, CancellationToken ct = default);
}

public interface IMediaModerationService
{
    Task<(bool IsAllowed, string? Reason)> ValidateContentAsync(Stream stream, string fileName, string contentType, CancellationToken ct = default);
}

public interface IRssFeedService
{
    Task<string> GeneratePodcastRssAsync(Guid podcastId, string baseUrl, CancellationToken ct = default);
}

public record SearchResultItemDto(
    string Type,
    Guid Id,
    string Title,
    string? Description,
    string? ImageUrl,
    string? CreatorName,
    DateTime? PublishedAtUtc,
    double RelevanceScore
);

public interface ISearchService
{
    Task<PagedList<SearchResultItemDto>> SearchAsync(string query, string? typeFilter, int page, int pageSize, CancellationToken ct = default);
    Task<PagedList<SearchResultItemDto>> SearchAdvancedAsync(
        string query,
        string? typeFilter = null,
        string? category = null,
        string? tag = null,
        string? creator = null,
        string? dateRange = null,
        string? sort = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default);
}

public interface ITrendingService
{
    Task<List<TrendingItemDto>> GetTrendingAsync(string? type, string? window = "week", int limit = 20, CancellationToken ct = default);
}

public interface IRecommendationService
{
    Task<DiscoveryFeedDto> GetDiscoveryFeedAsync(Guid? userId, int limit = 20, CancellationToken ct = default);
    Task<List<RecommendationItemDto>> GetRecommendationsAsync(Guid? userId, int limit = 20, CancellationToken ct = default);
    Task<HomeFeedDto> GetHomeFeedAsync(Guid? userId, CancellationToken ct = default);
    Task<Result> DismissRecommendationAsync(Guid? userId, ContentType contentType, Guid contentId, string? reason, CancellationToken ct = default);
    Task<FollowingFeedDto> GetFollowingFeedAsync(Guid userId, int limit = 20, CancellationToken ct = default);

    // Legacy methods
    Task<List<Article>> GetRecommendedNewsAsync(Guid? userId, int limit = 10, CancellationToken ct = default);
    Task<List<Podcast>> GetRecommendedPodcastsAsync(Guid? userId, int limit = 10, CancellationToken ct = default);
    Task<List<AudioTrack>> GetRecommendedAudioTracksAsync(Guid? userId, int limit = 10, CancellationToken ct = default);
    Task<List<Book>> GetRecommendedBooksAsync(Guid? userId, int limit = 10, CancellationToken ct = default);
}

public interface ICommentModerationService
{
    Task<(bool IsApproved, CommentStatus Status, string? Reason)> ValidateCommentAsync(string content, Guid userId, CancellationToken ct = default);
}

public interface IDomainEventDispatcher
{
    Task DispatchAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default) where TEvent : ArabicDiraco.Domain.Events.IDomainEvent;
}

public interface INotificationService
{
    Task SendNotificationAsync(Guid userId, string title, string message, NotificationType type, ContentType? targetType = null, Guid? targetId = null, CancellationToken ct = default);
}

public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken ct = default);
    Task SetAsync<T>(string key, T value, TimeSpan? expiry = null, CancellationToken ct = default);
    Task RemoveAsync(string key, CancellationToken ct = default);
}

public interface IAuditService
{
    Task LogAsync(string action, string entityName, string? entityId = null, object? details = null, CancellationToken ct = default);
}

public interface IEmailService
{
    Task SendEmailConfirmationAsync(string toEmail, string token, CancellationToken ct = default);
    Task SendPasswordResetAsync(string toEmail, string token, CancellationToken ct = default);
    Task SendWelcomeEmailAsync(string toEmail, string displayName, CancellationToken ct = default);
    Task SendSecurityAlertAsync(string toEmail, string alertType, string details, CancellationToken ct = default);
    Task SendCreatorVerificationResultAsync(string toEmail, bool isApproved, string? notes, CancellationToken ct = default);
    Task SendSubscriptionConfirmationAsync(string toEmail, string creatorName, decimal amount, string currency, CancellationToken ct = default);
    Task SendPaymentReceiptAsync(string toEmail, string transactionId, decimal amount, string currency, CancellationToken ct = default);
}

public interface IPushNotificationService
{
    Task<bool> SendPushAsync(Guid userId, string title, string message, NotificationType type, Dictionary<string, string>? data = null, CancellationToken ct = default);
}

public interface IContentAccessService
{
    Task<ContentAccessCheckResultDto> CheckAccessAsync(Guid? userId, ContentType contentType, Guid contentId, CancellationToken ct = default);
}

public interface IPaymentService
{
    Task<Result<PaymentDto>> ProcessPaymentAsync(Guid userId, CreatePaymentRequest request, CancellationToken ct = default);
    Task<PaymentDto?> GetPaymentByIdAsync(Guid paymentId, Guid requesterId, bool requesterIsAdmin, CancellationToken ct = default);
    Task<Result> ProcessWebhookAsync(string provider, string? signature, string payloadJson, CancellationToken ct = default);
}

public interface IAnalyticsPipelineService
{
    Task IngestEventAsync(Guid? userId, IngestAnalyticsEventRequest request, string? clientIp, string? userAgent, CancellationToken ct = default);
    Task<CreatorAnalyticsSummaryDto> GetCreatorAnalyticsAsync(Guid creatorUserId, string period, CancellationToken ct = default);
    Task<Result<ContentAnalyticsDto>> GetContentAnalyticsAsync(Guid creatorUserId, ContentType contentType, Guid contentId, CancellationToken ct = default);
    Task<PlatformAnalyticsReportDto> GetPlatformAnalyticsAsync(CancellationToken ct = default);
    Task<long> RecordShareAsync(ContentType contentType, Guid contentId, string? targetPlatform, CancellationToken ct = default);
}

public interface IPlaybackSessionService
{
    Task<Result> UpdatePlaybackProgressAsync(Guid userId, PlaybackProgressUpdateRequest request, CancellationToken ct = default);
    Task<List<ListeningHistoryDto>> GetContinueListeningAsync(Guid userId, int limit = 10, CancellationToken ct = default);
}

public interface IUserPersonalizationService
{
    Task<UserPreferenceDto> GetPreferencesAsync(Guid userId, CancellationToken ct = default);
    Task<UserPreferenceDto> UpdatePreferencesAsync(Guid userId, UpdateUserPreferenceRequest request, CancellationToken ct = default);
    Task<List<UserInterestDto>> GetInterestsAsync(Guid userId, CancellationToken ct = default);
    Task<List<UserInterestDto>> UpdateInterestsAsync(Guid userId, UpdateUserInterestsRequest request, CancellationToken ct = default);
    Task<Result> CompleteOnboardingAsync(Guid userId, CompleteOnboardingRequest request, CancellationToken ct = default);
    Task<UserNotificationPreferenceDto> GetNotificationPreferencesAsync(Guid userId, CancellationToken ct = default);
    Task<UserNotificationPreferenceDto> UpdateNotificationPreferencesAsync(Guid userId, UpdateNotificationPreferenceRequest request, CancellationToken ct = default);
    Task<Result> AnonymizeAndScheduleDeletionAsync(Guid userId, CancellationToken ct = default);
    Task<UserDataExportDto> ExportUserDataAsync(Guid userId, CancellationToken ct = default);
}

public interface IMonetizationService
{
    Task<Result<CreatorSubscriptionDto>> SubscribeToCreatorAsync(Guid userId, Guid creatorId, CancellationToken ct = default);
    Task<Result> CancelCreatorSubscriptionAsync(Guid userId, Guid creatorId, CancellationToken ct = default);
    Task<List<CreatorSubscriptionDto>> GetUserSubscriptionsAsync(Guid userId, CancellationToken ct = default);
    Task<CreatorMonetizationSettingsDto> GetCreatorMonetizationSettingsAsync(Guid creatorUserId, CancellationToken ct = default);
    Task<Result<CreatorMonetizationSettingsDto>> UpdateCreatorMonetizationSettingsAsync(Guid creatorUserId, UpdateCreatorMonetizationRequest request, CancellationToken ct = default);
    Task<Result<CreatorPayoutDto>> RequestPayoutAsync(Guid creatorUserId, RequestPayoutDto request, CancellationToken ct = default);
    Task<List<CreatorPayoutDto>> GetCreatorPayoutsAsync(Guid creatorUserId, CancellationToken ct = default);
    Task<List<CreatorEarningDto>> GetCreatorEarningsAsync(Guid creatorUserId, CancellationToken ct = default);
    Task<AdminRevenueSummaryDto> GetAdminRevenueSummaryAsync(CancellationToken ct = default);
}

public interface IDeviceAndSessionService
{
    Task<UserDeviceDto> RegisterDeviceAsync(Guid userId, RegisterDeviceRequest request, CancellationToken ct = default);
    Task<List<UserDeviceDto>> GetUserDevicesAsync(Guid userId, CancellationToken ct = default);
    Task<Result> DeleteDeviceAsync(Guid userId, Guid deviceId, CancellationToken ct = default);
    Task<List<UserSecuritySessionDto>> GetUserSessionsAsync(Guid userId, string? currentToken, CancellationToken ct = default);
    Task<Result> RevokeSessionAsync(Guid userId, Guid sessionId, CancellationToken ct = default);
    Task<Result> RevokeAllSessionsExceptCurrentAsync(Guid userId, string? currentToken, CancellationToken ct = default);
}

// Future AI Abstractions
public interface IRecommendationModel
{
    Task<double> PredictRelevanceAsync(Guid userId, ContentType contentType, Guid contentId, CancellationToken ct = default);
}

public interface IContentClassificationService
{
    Task<List<string>> ClassifyContentAsync(string text, CancellationToken ct = default);
}

public interface IContentModerationService
{
    Task<(bool IsSafe, string? FlagReason)> AnalyzeContentSafetyAsync(string text, CancellationToken ct = default);
}

