using System.Text.Json.Serialization;

namespace ArabicDiraco.Application.DTOs;

// Developer Account
public record DeveloperAccountDto(
    Guid Id,
    Guid UserId,
    string DisplayName,
    string? CompanyName,
    string? Website,
    string? Description,
    string Status,
    DateTime CreatedAtUtc
);

public record CreateDeveloperAccountRequest(
    string DisplayName,
    string? CompanyName,
    string? Website,
    string? Description
);

public record UpdateDeveloperAccountRequest(
    string DisplayName,
    string? CompanyName,
    string? Website,
    string? Description
);

// Developer Application
public record DeveloperApplicationDto(
    Guid Id,
    Guid DeveloperAccountId,
    string Name,
    string? Description,
    string? Website,
    string? CallbackUrl,
    string Environment,
    string Status,
    string ClientType,
    string Classification,
    string RateLimitTier,
    string ClientId,
    DateTime CreatedAtUtc
);

public record CreateDeveloperApplicationRequest(
    string Name,
    string? Description,
    string? Website,
    string? CallbackUrl,
    string? Environment,
    string? ClientType
);

public record UpdateDeveloperApplicationRequest(
    string Name,
    string? Description,
    string? Website,
    string? CallbackUrl
);

public record CreatedApplicationResponse(
    DeveloperApplicationDto Application,
    string? ClientSecret
);

public record RotateClientSecretResponse(
    string ClientId,
    string ClientSecret,
    DateTime? PreviousSecretExpiresAtUtc
);

// API Keys
public record ApiKeyDto(
    Guid Id,
    Guid ApplicationId,
    string KeyPrefix,
    string Name,
    string Environment,
    string Status,
    string Scopes,
    DateTime? ExpiresAtUtc,
    DateTime? LastUsedAtUtc,
    DateTime CreatedAtUtc
);

public record CreateApiKeyRequest(
    string Name,
    string? Environment,
    string? Scopes,
    DateTime? ExpiresAtUtc
);

public record CreatedApiKeyResponse(
    ApiKeyDto ApiKey,
    string PlainTextApiKey
);

// OAuth 2.0
public record OAuthAuthorizeRequest(
    [property: JsonPropertyName("response_type")] string ResponseType,
    [property: JsonPropertyName("client_id")] string ClientId,
    [property: JsonPropertyName("redirect_uri")] string RedirectUri,
    [property: JsonPropertyName("scope")] string Scope,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("code_challenge")] string? CodeChallenge,
    [property: JsonPropertyName("code_challenge_method")] string? CodeChallengeMethod
);

public record OAuthConsentRequest(
    string ClientId,
    string RedirectUri,
    string Scope,
    string State,
    string? CodeChallenge,
    string? CodeChallengeMethod,
    bool Approved
);

public record OAuthConsentResponse(
    string? RedirectUri,
    string? Code,
    string? State,
    string? Error,
    string? ErrorDescription
);

public record OAuthTokenRequest(
    [property: JsonPropertyName("grant_type")] string GrantType,
    [property: JsonPropertyName("code")] string? Code,
    [property: JsonPropertyName("redirect_uri")] string? RedirectUri,
    [property: JsonPropertyName("client_id")] string? ClientId,
    [property: JsonPropertyName("client_secret")] string? ClientSecret,
    [property: JsonPropertyName("code_verifier")] string? CodeVerifier,
    [property: JsonPropertyName("refresh_token")] string? RefreshToken,
    [property: JsonPropertyName("scope")] string? Scope
);

public record OAuthTokenResponse(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("token_type")] string TokenType,
    [property: JsonPropertyName("expires_in")] int ExpiresIn,
    [property: JsonPropertyName("refresh_token")] string? RefreshToken,
    [property: JsonPropertyName("scope")] string Scope
);

public record OAuthRevokeRequest(
    [property: JsonPropertyName("token")] string Token,
    [property: JsonPropertyName("token_type_hint")] string? TokenTypeHint,
    [property: JsonPropertyName("client_id")] string? ClientId,
    [property: JsonPropertyName("client_secret")] string? ClientSecret
);

// Webhooks
public record WebhookEndpointDto(
    Guid Id,
    Guid ApplicationId,
    string Url,
    string Events,
    string Status,
    DateTime CreatedAtUtc
);

public record CreateWebhookEndpointRequest(
    Guid ApplicationId,
    string Url,
    List<string> Events
);

public record UpdateWebhookEndpointRequest(
    string Url,
    List<string>? Events,
    string? Status
);

public record CreatedWebhookEndpointResponse(
    WebhookEndpointDto Endpoint,
    string Secret
);

public record RotateWebhookSecretResponse(
    Guid EndpointId,
    string Secret
);

public record WebhookDeliveryDto(
    Guid Id,
    Guid WebhookEndpointId,
    string EventId,
    string EventType,
    string Status,
    int Attempt,
    int? ResponseStatus,
    long? ResponseTimeMs,
    DateTime? DeliveredAtUtc,
    DateTime? NextRetryAtUtc,
    string? Error,
    DateTime CreatedAtUtc
);

public record TestWebhookRequest(
    string? EventType
);

// Analytics & Quotas
public record DeveloperAnalyticsDto(
    long TotalRequests,
    long ErrorRequests,
    double AverageLatencyMs,
    Dictionary<int, int> StatusCodes,
    Dictionary<string, int> TopEndpoints,
    long QuotaLimit,
    long QuotaRemaining
);

public record DeveloperUsageDto(
    long RequestsUsed,
    long RequestsLimit,
    long UploadBytesUsed,
    long UploadBytesLimit,
    long ProcessingMinutesUsed,
    long ProcessingMinutesLimit,
    long WebhookDeliveriesUsed,
    long WebhookDeliveriesLimit
);

public record DeveloperAuditLogDto(
    Guid Id,
    Guid DeveloperAccountId,
    Guid? ApplicationId,
    string Action,
    string? Details,
    string? IpAddress,
    DateTime CreatedAtUtc
);

// Partner Applications
public record PartnerApplicationDto(
    Guid Id,
    Guid ApplicationId,
    string ApplicationName,
    string RequestedScopes,
    string BusinessReason,
    string Status,
    Guid? ReviewedBy,
    DateTime? ReviewedAtUtc,
    DateTime CreatedAtUtc
);

public record CreatePartnerApplicationRequest(
    Guid ApplicationId,
    string RequestedScopes,
    string BusinessReason
);

public record ReviewPartnerApplicationRequest(
    bool Approved,
    string? Notes
);

// Sandbox, Status & Export
public record SandboxTestUserRequest(
    string Email,
    string Password,
    string DisplayName,
    string? Role
);

public record SandboxTestUserResponse(
    Guid UserId,
    string Email,
    string DisplayName,
    string Role,
    string Token
);

public record ApiStatusDto(
    string Status,
    string Version,
    DateTime TimestampUtc,
    Dictionary<string, string> Services
);

public record CreatorExportDto(
    Guid CreatorId,
    string DisplayName,
    string Handle,
    string? Bio,
    int FollowersCount,
    List<object> Articles,
    List<object> Podcasts,
    List<object> Episodes,
    List<object> AudioTracks,
    List<object> Playlists,
    object AnalyticsSummary
);
