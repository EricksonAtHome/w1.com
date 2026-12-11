namespace ArabicDiraco.Domain.Enums;

public enum DeveloperAccountStatus
{
    Active = 0,
    Suspended = 1,
    PendingReview = 2
}

public enum AppEnvironment
{
    Sandbox = 0,
    Production = 1
}

public enum AppStatus
{
    Active = 0,
    Suspended = 1,
    PendingReview = 2
}

public enum ClientType
{
    Public = 0,
    Confidential = 1
}

public enum AppClassification
{
    Developer = 0,
    Partner = 1,
    Internal = 2
}

public enum RateLimitTier
{
    Free = 0,
    Pro = 1,
    Partner = 2,
    Internal = 3
}

public enum ApiKeyStatus
{
    Active = 0,
    Revoked = 1,
    Expired = 2
}

public enum WebhookEndpointStatus
{
    Active = 0,
    Disabled = 1,
    Failed = 2
}

public enum WebhookDeliveryStatus
{
    Pending = 0,
    Delivered = 1,
    Failed = 2,
    Exhausted = 3
}

public enum PartnerStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    Suspended = 3
}
