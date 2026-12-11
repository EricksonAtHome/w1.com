using System.ComponentModel.DataAnnotations;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class DeveloperAccount : BaseEntity
{
    public Guid UserId { get; set; }
    public User? User { get; set; }

    [MaxLength(100)]
    public string DisplayName { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? CompanyName { get; set; }

    [MaxLength(255)]
    public string? Website { get; set; }

    [MaxLength(1000)]
    public string? Description { get; set; }

    public DeveloperAccountStatus Status { get; set; } = DeveloperAccountStatus.Active;

    public ICollection<DeveloperApplication> Applications { get; set; } = new List<DeveloperApplication>();
}

public class DeveloperApplication : BaseEntity
{
    public Guid DeveloperAccountId { get; set; }
    public DeveloperAccount? DeveloperAccount { get; set; }

    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    [MaxLength(255)]
    public string? Website { get; set; }

    [MaxLength(500)]
    public string? CallbackUrl { get; set; }

    public AppEnvironment Environment { get; set; } = AppEnvironment.Production;
    public AppStatus Status { get; set; } = AppStatus.Active;
    public ClientType ClientType { get; set; } = ClientType.Confidential;
    public AppClassification Classification { get; set; } = AppClassification.Developer;
    public RateLimitTier RateLimitTier { get; set; } = RateLimitTier.Free;

    [MaxLength(64)]
    public string ClientId { get; set; } = string.Empty;

    [MaxLength(256)]
    public string? ClientSecretHash { get; set; }

    [MaxLength(256)]
    public string? PreviousClientSecretHash { get; set; }
    public DateTime? PreviousClientSecretExpiresAtUtc { get; set; }

    public ICollection<ApiKey> ApiKeys { get; set; } = new List<ApiKey>();
    public ICollection<WebhookEndpoint> WebhookEndpoints { get; set; } = new List<WebhookEndpoint>();
    public ICollection<OAuthAuthorizationCode> AuthorizationCodes { get; set; } = new List<OAuthAuthorizationCode>();
    public ICollection<OAuthToken> Tokens { get; set; } = new List<OAuthToken>();
}

public class ApiKey : BaseEntity
{
    public Guid ApplicationId { get; set; }
    public DeveloperApplication? Application { get; set; }

    [MaxLength(32)]
    public string KeyPrefix { get; set; } = string.Empty;

    [MaxLength(256)]
    public string SecretHash { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public AppEnvironment Environment { get; set; } = AppEnvironment.Production;
    public ApiKeyStatus Status { get; set; } = ApiKeyStatus.Active;

    [MaxLength(1000)]
    public string Scopes { get; set; } = "news:read,podcasts:read,audio:read,books:read,radio:read";

    public DateTime? ExpiresAtUtc { get; set; }
    public DateTime? LastUsedAtUtc { get; set; }
}

public class OAuthAuthorizationCode : BaseEntity
{
    [MaxLength(128)]
    public string CodeHash { get; set; } = string.Empty;

    public Guid ApplicationId { get; set; }
    public DeveloperApplication? Application { get; set; }

    public Guid UserId { get; set; }
    public User? User { get; set; }

    [MaxLength(500)]
    public string RedirectUri { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string Scope { get; set; } = string.Empty;

    [MaxLength(256)]
    public string? CodeChallenge { get; set; }

    [MaxLength(32)]
    public string? CodeChallengeMethod { get; set; }

    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? UsedAtUtc { get; set; }
}

public class OAuthToken : BaseEntity
{
    [MaxLength(256)]
    public string AccessTokenHash { get; set; } = string.Empty;

    [MaxLength(256)]
    public string? RefreshTokenHash { get; set; }

    public Guid ApplicationId { get; set; }
    public DeveloperApplication? Application { get; set; }

    public Guid? UserId { get; set; }
    public User? User { get; set; }

    [MaxLength(1000)]
    public string Scope { get; set; } = string.Empty;

    public DateTime AccessTokenExpiresAtUtc { get; set; }
    public DateTime? RefreshTokenExpiresAtUtc { get; set; }

    public bool IsRevoked { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}

public class WebhookEndpoint : BaseEntity
{
    public Guid ApplicationId { get; set; }
    public DeveloperApplication? Application { get; set; }

    [MaxLength(500)]
    public string Url { get; set; } = string.Empty;

    [MaxLength(256)]
    public string SecretHash { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string Events { get; set; } = string.Empty;

    public WebhookEndpointStatus Status { get; set; } = WebhookEndpointStatus.Active;

    public ICollection<WebhookDelivery> Deliveries { get; set; } = new List<WebhookDelivery>();
}

public class WebhookDelivery : BaseEntity
{
    public Guid WebhookEndpointId { get; set; }
    public WebhookEndpoint? WebhookEndpoint { get; set; }

    [MaxLength(64)]
    public string EventId { get; set; } = string.Empty;

    [MaxLength(64)]
    public string EventType { get; set; } = string.Empty;

    public string PayloadJson { get; set; } = string.Empty;

    public WebhookDeliveryStatus Status { get; set; } = WebhookDeliveryStatus.Pending;

    public int Attempt { get; set; } = 0;
    public int? ResponseStatus { get; set; }
    public long? ResponseTimeMs { get; set; }

    public DateTime? DeliveredAtUtc { get; set; }
    public DateTime? NextRetryAtUtc { get; set; }

    [MaxLength(1000)]
    public string? Error { get; set; }
}

public class ApiUsageEvent : BaseEntity
{
    public Guid ApplicationId { get; set; }
    public Guid? ApiKeyId { get; set; }
    public Guid? UserId { get; set; }

    [MaxLength(200)]
    public string Endpoint { get; set; } = string.Empty;

    [MaxLength(10)]
    public string Method { get; set; } = string.Empty;

    public int StatusCode { get; set; }
    public long ResponseTimeMs { get; set; }

    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}

public class PartnerApplication : BaseEntity
{
    public Guid ApplicationId { get; set; }
    public DeveloperApplication? Application { get; set; }

    [MaxLength(1000)]
    public string RequestedScopes { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string BusinessReason { get; set; } = string.Empty;

    public PartnerStatus Status { get; set; } = PartnerStatus.Pending;

    public Guid? ReviewedBy { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
}

public class DeveloperAuditLog : BaseEntity
{
    public Guid DeveloperAccountId { get; set; }
    public Guid? ApplicationId { get; set; }

    [MaxLength(100)]
    public string Action { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Details { get; set; }

    [MaxLength(64)]
    public string? IpAddress { get; set; }
}

public class IdempotencyRecord : BaseEntity
{
    [MaxLength(128)]
    public string Key { get; set; } = string.Empty;

    public Guid? UserId { get; set; }
    public Guid? ApplicationId { get; set; }

    [MaxLength(255)]
    public string Path { get; set; } = string.Empty;

    [MaxLength(10)]
    public string Method { get; set; } = string.Empty;

    public int StatusCode { get; set; }
    public string ResponseBody { get; set; } = string.Empty;

    public string? ResponseHeadersJson { get; set; }

    public DateTime ExpiresAtUtc { get; set; }
}
