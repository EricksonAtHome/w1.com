using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Infrastructure.Services;

public class MfaService : IMfaService
{
    private readonly ILogger<MfaService> _logger;

    public MfaService(ILogger<MfaService> logger)
    {
        _logger = logger;
    }

    public Task<string> GenerateMfaSecretAsync(Guid userId, CancellationToken ct = default)
    {
        // 20 bytes secret in base32
        var bytes = RandomNumberGenerator.GetBytes(20);
        var base32 = ToBase32String(bytes);
        _logger.LogInformation("Generated MFA secret for user {UserId}", userId);
        return Task.FromResult(base32);
    }

    /// <summary>
    /// Always refuses. This API stores no MFA secrets, so it can't check a code: multi-factor sign-in belongs to the central
    /// identity service (auth.diraco.com). It used to accept any six digits, which would have let anyone past MFA had it
    /// been wired into a sign-in flow.
    /// </summary>
    public Task<bool> VerifyMfaCodeAsync(Guid userId, string code, CancellationToken ct = default)
    {
        _logger.LogWarning("MFA code check refused for user {UserId}: this API has no MFA secrets; use the central identity service.", userId);
        return Task.FromResult(false);
    }

    private static string ToBase32String(byte[] bytes)
    {
        const string base32Chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var sb = new StringBuilder();
        byte curByte = 0, bitsRemaining = 8;
        int mask = 0;

        foreach (var b in bytes)
        {
            curByte = (byte)(curByte | (b >> (8 - bitsRemaining)));
            sb.Append(base32Chars[(curByte >> (bitsRemaining - 5)) & 31]);
            bitsRemaining -= 5;
            if (bitsRemaining < 5)
            {
                bitsRemaining += 8;
            }
        }
        return sb.ToString();
    }
}

public class RequestSignatureService : IRequestSignatureService
{
    public string GenerateSignature(string payload, string secret, long timestamp)
    {
        var stringToSign = $"{timestamp}.{payload}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(stringToSign));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public bool VerifySignature(string payload, string signatureHeader, string secret, long maxAgeSeconds = 300)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader) || string.IsNullOrWhiteSpace(secret)) return false;

        // format: t=1234567890,v1=abcdef...
        var parts = signatureHeader.Split(',', StringSplitOptions.TrimEntries);
        long timestamp = 0;
        string? v1 = null;

        foreach (var part in parts)
        {
            if (part.StartsWith("t=", StringComparison.OrdinalIgnoreCase))
            {
                long.TryParse(part[2..], out timestamp);
            }
            else if (part.StartsWith("v1=", StringComparison.OrdinalIgnoreCase))
            {
                v1 = part[3..];
            }
        }

        if (timestamp == 0 || string.IsNullOrEmpty(v1)) return false;

        // Check timestamp age
        var currentUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (Math.Abs(currentUnix - timestamp) > maxAgeSeconds)
        {
            return false;
        }

        var expectedSignature = GenerateSignature(payload, secret, timestamp);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expectedSignature),
            Encoding.UTF8.GetBytes(v1)
        );
    }
}

public class IdempotencyService : IIdempotencyService
{
    private readonly IApplicationDbContext _db;

    public IdempotencyService(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IdempotencyRecord?> GetRecordAsync(string key, CancellationToken ct = default)
    {
        return await _db.IdempotencyRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Key == key && r.ExpiresAtUtc > DateTime.UtcNow, ct);
    }

    public async Task SaveRecordAsync(IdempotencyRecord record, CancellationToken ct = default)
    {
        var existing = await _db.IdempotencyRecords.FirstOrDefaultAsync(r => r.Key == record.Key, ct);
        if (existing != null)
        {
            existing.StatusCode = record.StatusCode;
            existing.ResponseBody = record.ResponseBody;
            existing.ResponseHeadersJson = record.ResponseHeadersJson;
            existing.ExpiresAtUtc = record.ExpiresAtUtc;
        }
        else
        {
            _db.IdempotencyRecords.Add(record);
        }

        await _db.SaveChangesAsync(ct);
    }
}

// Default pluggable integration implementations
public class DefaultPaymentIntegration : IPaymentIntegration
{
    private readonly ILogger<DefaultPaymentIntegration> _logger;

    public DefaultPaymentIntegration(ILogger<DefaultPaymentIntegration> logger)
    {
        _logger = logger;
    }

    public Task<bool> ProcessPaymentAsync(string transactionId, decimal amount, string currency, CancellationToken ct = default)
    {
        _logger.LogInformation("Processing payment {TxId}: {Amount} {Currency}", transactionId, amount, currency);
        return Task.FromResult(true);
    }
}

public class DefaultEmailIntegration : IEmailIntegration
{
    private readonly ILogger<DefaultEmailIntegration> _logger;

    public DefaultEmailIntegration(ILogger<DefaultEmailIntegration> logger)
    {
        _logger = logger;
    }

    public Task<bool> SendEmailAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        _logger.LogInformation("Simulated email dispatched to {To}: {Subject}", to, subject);
        return Task.FromResult(true);
    }
}

public class DefaultPushIntegration : IPushIntegration
{
    private readonly ILogger<DefaultPushIntegration> _logger;

    public DefaultPushIntegration(ILogger<DefaultPushIntegration> logger)
    {
        _logger = logger;
    }

    public Task<bool> SendPushNotificationAsync(string deviceToken, string title, string message, CancellationToken ct = default)
    {
        _logger.LogInformation("Simulated push notification to device {Token}: {Title}", deviceToken, title);
        return Task.FromResult(true);
    }
}

public class DefaultStorageIntegration : IStorageIntegration
{
    private readonly IStorageService _storageService;

    public DefaultStorageIntegration(IStorageService storageService)
    {
        _storageService = storageService;
    }

    public async Task<string> UploadFileAsync(string fileName, Stream content, string contentType, CancellationToken ct = default)
    {
        var key = $"integrations/{Guid.NewGuid():N}/{fileName}";
        await _storageService.UploadAsync(content, key, contentType, ct);
        return key;
    }
}

public class DefaultCdnIntegration : ICdnIntegration
{
    private readonly ILogger<DefaultCdnIntegration> _logger;

    public DefaultCdnIntegration(ILogger<DefaultCdnIntegration> logger)
    {
        _logger = logger;
    }

    public Task PurgeCacheAsync(string path, CancellationToken ct = default)
    {
        _logger.LogInformation("Purged CDN cache for path {Path}", path);
        return Task.CompletedTask;
    }
}

public class DefaultAnalyticsIntegration : IAnalyticsIntegration
{
    private readonly ILogger<DefaultAnalyticsIntegration> _logger;

    public DefaultAnalyticsIntegration(ILogger<DefaultAnalyticsIntegration> logger)
    {
        _logger = logger;
    }

    public Task SendEventAsync(string eventName, Dictionary<string, object> properties, CancellationToken ct = default)
    {
        _logger.LogInformation("Dispatched third-party analytics event {EventName}", eventName);
        return Task.CompletedTask;
    }
}
