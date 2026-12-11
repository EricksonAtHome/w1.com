namespace ArabicDiraco.Application.Common;

public class DatabaseOptions
{
    public const string SectionName = "ConnectionStrings";
    public string DefaultConnection { get; set; } = string.Empty;
    public int CommandTimeoutSeconds { get; set; } = 30;
    public int MaxRetryCount { get; set; } = 5;
    public int MaxRetryDelaySeconds { get; set; } = 30;
    public int MinPoolSize { get; set; } = 5;
    public int MaxPoolSize { get; set; } = 100;
}

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Secret { get; set; } = string.Empty;
    public string Issuer { get; set; } = "https://diraco.com";
    public string Audience { get; set; } = "https://diraco.com";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}

public class RedisOptions
{
    public const string SectionName = "Redis";
    public string ConnectionString { get; set; } = string.Empty;
    public int ConnectTimeoutMs { get; set; } = 2000;
    public int SyncTimeoutMs { get; set; } = 2000;
    public bool AbortOnConnectFail { get; set; } = false;
    public bool Enabled { get; set; } = true;
}

public class StorageOptions
{
    public const string SectionName = "Storage";
    public string Provider { get; set; } = "Local"; // Local or S3
    public string Bucket { get; set; } = "arabicdiraco-media";
    public string? Endpoint { get; set; }
    public string? AccessKey { get; set; }
    public string? SecretKey { get; set; }
    public string? CdnBaseUrl { get; set; }
    public long MaxUploadSizeBytes { get; set; } = 524_288_000; // 500MB
}

public class PaymentOptions
{
    public const string SectionName = "Payment";
    public bool PaymentsEnabled { get; set; } = true;
    public string Provider { get; set; } = "Simulated"; // Stripe, Adyen, Simulated
    public string? PublicKey { get; set; }
    public string? SecretKey { get; set; }
    public string? WebhookSecret { get; set; }
    public decimal PlatformFeePercentage { get; set; } = 0.15m; // 15%
}

public class NotificationOptions
{
    public const string SectionName = "Notifications";
    public bool PushEnabled { get; set; } = true;
    public bool EmailEnabled { get; set; } = true;
    public string? FcmServerKey { get; set; }
    public string? SmtpHost { get; set; }
}

public class MediaOptions
{
    public const string SectionName = "Media";
    public int MaxProcessingTimeMinutes { get; set; } = 30;
    public int MaxConcurrentJobs { get; set; } = 4;
    public long MaxTempDiskBytes { get; set; } = 10_737_418_240; // 10 GB
    public string[] AllowedAudioExtensions { get; set; } = [".mp3", ".wav", ".aac", ".flac", ".m4a", ".ogg"];
    public string[] AllowedVideoExtensions { get; set; } = [".mp4", ".mov", ".mkv", ".webm"];
    public string[] AllowedImageExtensions { get; set; } = [".jpg", ".jpeg", ".png", ".webp"];
}

public class FeatureFlagOptions
{
    public const string SectionName = "FeatureFlags";
    public bool VideoEnabled { get; set; } = true;
    public bool PremiumContentEnabled { get; set; } = true;
    public bool PaymentsEnabled { get; set; } = true;
    public bool RecommendationsEnabled { get; set; } = true;
    public bool NewSearchEnabled { get; set; } = true;
    public bool OutboxProcessingEnabled { get; set; } = true;
}

public class MaintenanceModeOptions
{
    public const string SectionName = "MaintenanceMode";
    public bool Enabled { get; set; } = false;
    public string Message { get; set; } = "Arabic Diraco platform is currently undergoing scheduled maintenance. Write operations are temporarily disabled.";
    public string[] AllowedPathPrefixes { get; set; } = ["/health", "/swagger", "/api/v1/home", "/api/v1/discovery"];
}

public class WorkerOptions
{
    public const string SectionName = "Workers";
    public int MediaWorkers { get; set; } = 4;
    public int AnalyticsWorkers { get; set; } = 2;
    public int OutboxWorkers { get; set; } = 2;
    public int JobHeartbeatTimeoutMinutes { get; set; } = 15;
    public int JobMaxAttempts { get; set; } = 5;
}
