using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Interfaces;

public interface IDeveloperAccountService
{
    Task<DeveloperAccountDto?> GetMyAccountAsync(Guid userId, CancellationToken ct = default);
    Task<DeveloperAccountDto> CreateAccountAsync(Guid userId, CreateDeveloperAccountRequest request, CancellationToken ct = default);
    Task<DeveloperAccountDto> UpdateAccountAsync(Guid userId, UpdateDeveloperAccountRequest request, CancellationToken ct = default);
}

public interface IDeveloperApplicationService
{
    Task<List<DeveloperApplicationDto>> GetMyApplicationsAsync(Guid userId, CancellationToken ct = default);
    Task<DeveloperApplicationDto> GetApplicationByIdAsync(Guid userId, Guid appId, CancellationToken ct = default);
    Task<CreatedApplicationResponse> CreateApplicationAsync(Guid userId, CreateDeveloperApplicationRequest request, CancellationToken ct = default);
    Task<DeveloperApplicationDto> UpdateApplicationAsync(Guid userId, Guid appId, UpdateDeveloperApplicationRequest request, CancellationToken ct = default);
    Task<bool> DeleteApplicationAsync(Guid userId, Guid appId, CancellationToken ct = default);
    Task<RotateClientSecretResponse> RotateClientSecretAsync(Guid userId, Guid appId, CancellationToken ct = default);
    Task<bool> ValidateClientCredentialsAsync(string clientId, string clientSecret, CancellationToken ct = default);
}

public interface IApiKeyService
{
    Task<CreatedApiKeyResponse> CreateApiKeyAsync(Guid userId, Guid appId, CreateApiKeyRequest request, CancellationToken ct = default);
    Task<bool> RevokeApiKeyAsync(Guid userId, Guid appId, Guid keyId, CancellationToken ct = default);
    Task<ApiKey?> ValidateApiKeyAsync(string plainTextKey, AppEnvironment expectedEnv, CancellationToken ct = default);
}

public interface IOAuthService
{
    Task<OAuthConsentResponse> ProcessAuthorizationConsentAsync(Guid userId, OAuthConsentRequest request, CancellationToken ct = default);
    Task<OAuthTokenResponse> ExchangeTokenAsync(OAuthTokenRequest request, CancellationToken ct = default);
    Task<bool> RevokeTokenAsync(OAuthRevokeRequest request, CancellationToken ct = default);
}

public interface IWebhookService
{
    Task<List<WebhookEndpointDto>> GetEndpointsAsync(Guid userId, CancellationToken ct = default);
    Task<CreatedWebhookEndpointResponse> CreateEndpointAsync(Guid userId, CreateWebhookEndpointRequest request, CancellationToken ct = default);
    Task<WebhookEndpointDto> UpdateEndpointAsync(Guid userId, Guid endpointId, UpdateWebhookEndpointRequest request, CancellationToken ct = default);
    Task<bool> DeleteEndpointAsync(Guid userId, Guid endpointId, CancellationToken ct = default);
    Task<RotateWebhookSecretResponse> RotateSecretAsync(Guid userId, Guid endpointId, CancellationToken ct = default);
    Task<WebhookDeliveryDto> TriggerTestWebhookAsync(Guid userId, Guid endpointId, string? eventType, CancellationToken ct = default);
    Task QueueWebhookEventAsync(string eventType, object data, CancellationToken ct = default);
    /// <summary>
    /// Queues one platform event for every active endpoint subscribed to its type, keeping the event's own id. Safe to
    /// call again for the same event: endpoints that already have it are skipped. Returns how many deliveries were queued.
    /// </summary>
    Task<int> QueuePlatformEventAsync(string eventId, string eventType, int version, DateTime occurredAtUtc, System.Text.Json.Nodes.JsonObject data, CancellationToken ct = default);
}

public interface IApiUsageService
{
    Task LogUsageAsync(ApiUsageEvent usageEvent, CancellationToken ct = default);
    Task<DeveloperAnalyticsDto> GetAnalyticsAsync(Guid userId, string period, CancellationToken ct = default);
    Task<DeveloperUsageDto> GetUsageSummaryAsync(Guid userId, CancellationToken ct = default);
    Task<List<DeveloperAuditLogDto>> GetAuditLogsAsync(Guid userId, CancellationToken ct = default);
    Task LogAuditAsync(Guid developerAccountId, Guid? appId, string action, string? details, string? ipAddress, CancellationToken ct = default);
}

public interface IPartnerService
{
    Task<PartnerApplicationDto> RequestPartnerAccessAsync(Guid userId, CreatePartnerApplicationRequest request, CancellationToken ct = default);
    Task<List<PartnerApplicationDto>> GetPendingPartnerApplicationsAsync(CancellationToken ct = default);
    Task<PartnerApplicationDto> ReviewPartnerApplicationAsync(Guid partnerAppId, Guid adminUserId, ReviewPartnerApplicationRequest request, CancellationToken ct = default);
    Task<bool> SuspendApplicationAsync(Guid appId, string reason, CancellationToken ct = default);
}

public interface ISandboxService
{
    Task<SandboxTestUserResponse> CreateTestUserAsync(SandboxTestUserRequest request, CancellationToken ct = default);
}

public interface ICreatorExportService
{
    Task<CreatorExportDto> ExportCreatorDataAsync(Guid creatorUserId, CancellationToken ct = default);
}

public interface IMfaService
{
    Task<string> GenerateMfaSecretAsync(Guid userId, CancellationToken ct = default);
    Task<bool> VerifyMfaCodeAsync(Guid userId, string code, CancellationToken ct = default);
}

public interface IRequestSignatureService
{
    string GenerateSignature(string payload, string secret, long timestamp);
    bool VerifySignature(string payload, string signatureHeader, string secret, long maxAgeSeconds = 300);
}

public interface IIdempotencyService
{
    Task<IdempotencyRecord?> GetRecordAsync(string key, CancellationToken ct = default);
    Task SaveRecordAsync(IdempotencyRecord record, CancellationToken ct = default);
}

// Third-party Integrations
public interface IPaymentIntegration
{
    Task<bool> ProcessPaymentAsync(string transactionId, decimal amount, string currency, CancellationToken ct = default);
}

public interface IEmailIntegration
{
    Task<bool> SendEmailAsync(string to, string subject, string body, CancellationToken ct = default);
}

public interface IPushIntegration
{
    Task<bool> SendPushNotificationAsync(string deviceToken, string title, string message, CancellationToken ct = default);
}

public interface IStorageIntegration
{
    Task<string> UploadFileAsync(string fileName, Stream content, string contentType, CancellationToken ct = default);
}

public interface ICdnIntegration
{
    Task PurgeCacheAsync(string path, CancellationToken ct = default);
}

public interface IAnalyticsIntegration
{
    Task SendEventAsync(string eventName, Dictionary<string, object> properties, CancellationToken ct = default);
}
