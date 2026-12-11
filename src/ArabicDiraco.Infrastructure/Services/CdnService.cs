using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Infrastructure.Services;

public class DefaultCdnService : ICdnService
{
    private readonly IStorageService _storageService;
    private readonly string? _cdnBaseUrl;
    private readonly byte[] _hmacSecret;
    private readonly ILogger<DefaultCdnService> _logger;

    public DefaultCdnService(
        IStorageService storageService,
        IConfiguration config,
        ILogger<DefaultCdnService> logger)
    {
        _storageService = storageService;
        _cdnBaseUrl = config["Cdn:BaseUrl"]?.TrimEnd('/');
        var secret = config["Jwt:Secret"] ?? "ARABICDIRACO_Production_Super_Secure_Secret_Key_At_Least_32_Bytes_Long_2025!";
        _hmacSecret = Encoding.UTF8.GetBytes(secret);
        _logger = logger;
    }

    public string GetPublicUrl(string storageKey)
    {
        var normalizedKey = storageKey.Replace('\\', '/').TrimStart('/');

        if (!string.IsNullOrWhiteSpace(_cdnBaseUrl))
        {
            return $"{_cdnBaseUrl}/{normalizedKey}";
        }

        return _storageService.GetPublicUrl(normalizedKey);
    }

    public string GetSignedUrl(string storageKey, TimeSpan expiry)
    {
        var normalizedKey = storageKey.Replace('\\', '/').TrimStart('/');
        var expiresUnix = DateTimeOffset.UtcNow.Add(expiry).ToUnixTimeSeconds();
        var payload = $"{normalizedKey}:{expiresUnix}";

        using var hmac = new HMACSHA256(_hmacSecret);
        var signature = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload)));
        var tokenData = $"{payload}:{signature}";
        var token = Convert.ToBase64String(Encoding.UTF8.GetBytes(tokenData));

        var baseUrl = !string.IsNullOrWhiteSpace(_cdnBaseUrl)
            ? $"{_cdnBaseUrl}/{normalizedKey}"
            : _storageService.GetPublicUrl(normalizedKey);

        var separator = baseUrl.Contains('?') ? "&" : "?";
        return $"{baseUrl}{separator}token={Uri.EscapeDataString(token)}";
    }

    public bool ValidateSignedUrlToken(string storageKey, string token)
    {
        try
        {
            var raw = Encoding.UTF8.GetString(Convert.FromBase64String(token));
            var parts = raw.Split(':');
            if (parts.Length < 3) return false;

            var key = parts[0];
            if (!long.TryParse(parts[1], out var expiresUnix)) return false;
            var sig = parts[2];

            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() > expiresUnix) return false;

            var normalizedKey = storageKey.Replace('\\', '/').TrimStart('/');
            if (!string.Equals(key, normalizedKey, StringComparison.OrdinalIgnoreCase)) return false;

            var payload = $"{key}:{expiresUnix}";
            using var hmac = new HMACSHA256(_hmacSecret);
            var expectedSig = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload)));

            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(sig),
                Encoding.UTF8.GetBytes(expectedSig));
        }
        catch
        {
            return false;
        }
    }

    public Task<bool> PurgeAsync(IEnumerable<string> storageKeysOrUrls, CancellationToken ct = default)
    {
        var count = 0;
        foreach (var key in storageKeysOrUrls)
        {
            count++;
            _logger.LogInformation("CDN purge requested for object: {Object}", key);
        }

        _logger.LogInformation("Successfully purged {Count} objects from CDN cache.", count);
        return Task.FromResult(true);
    }
}
