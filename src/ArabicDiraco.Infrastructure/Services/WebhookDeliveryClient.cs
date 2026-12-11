using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;

namespace ArabicDiraco.Infrastructure.Services;

public record WebhookDeliveryResult(
    bool Success,
    int? StatusCode,
    long ResponseTimeMs,
    string? Error,
    bool ShouldRetry
);

public class WebhookDeliveryClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<WebhookDeliveryClient> _logger;

    public WebhookDeliveryClient(HttpClient httpClient, ILogger<WebhookDeliveryClient> logger)
    {
        _httpClient = httpClient;
        _httpClient.Timeout = TimeSpan.FromSeconds(5);
        _logger = logger;
    }

    public async Task<WebhookDeliveryResult> DeliverAsync(
        string targetUrl,
        string secret,
        string eventId,
        string payloadJson,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();

        // 1. SSRF Validation
        var (isValidUrl, ssrfReason) = await ValidateDestinationUrlAsync(targetUrl);
        if (!isValidUrl)
        {
            sw.Stop();
            _logger.LogWarning("Webhook blocked by SSRF defense for URL {Url}: {Reason}", targetUrl, ssrfReason);
            return new WebhookDeliveryResult(false, (int)HttpStatusCode.BadRequest, sw.ElapsedMilliseconds, $"SSRF Protection: {ssrfReason}", false);
        }

        // 2. Compute HMAC signature
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var signature = ComputeHmacSignature(timestamp, payloadJson, secret);

        // 3. Dispatch POST request
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, targetUrl);
            request.Content = new StringContent(payloadJson, Encoding.UTF8, "application/json");
            request.Headers.Add("X-ArabicDiraco-Signature", $"t={timestamp},v1={signature}");
            request.Headers.Add("X-ArabicDiraco-Event-ID", eventId);
            request.Headers.Add("User-Agent", "Arabic Diraco-Webhook-Delivery/1.0");

            var response = await _httpClient.SendAsync(request, ct);
            sw.Stop();

            var statusCode = (int)response.StatusCode;
            var isSuccess = response.IsSuccessStatusCode;

            // Determine if error is retryable
            // Permanent 4xx errors (except 408 Timeout and 429 TooManyRequests) should NOT be retried
            var isPermanentClientError = statusCode >= 400 && statusCode < 500 && statusCode != 408 && statusCode != 429;
            var shouldRetry = !isSuccess && !isPermanentClientError;

            return new WebhookDeliveryResult(
                isSuccess,
                statusCode,
                sw.ElapsedMilliseconds,
                isSuccess ? null : $"HTTP {statusCode} {response.ReasonPhrase}",
                shouldRetry
            );
        }
        catch (TaskCanceledException ex)
        {
            sw.Stop();
            return new WebhookDeliveryResult(false, (int)HttpStatusCode.RequestTimeout, sw.ElapsedMilliseconds, "Request timed out after 5s", true);
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new WebhookDeliveryResult(false, null, sw.ElapsedMilliseconds, ex.Message, true);
        }
    }

    public static string ComputeHmacSignature(long timestamp, string payload, string secret)
    {
        var stringToSign = $"{timestamp}.{payload}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(stringToSign));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static async Task<(bool IsValid, string? Reason)> ValidateDestinationUrlAsync(string targetUrl)
    {
        if (!Uri.TryCreate(targetUrl, UriKind.Absolute, out var uri))
        {
            return (false, "Invalid URL format.");
        }

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return (false, "Only HTTP and HTTPS protocols are allowed.");
        }

        var host = uri.DnsSafeHost.ToLowerInvariant();

        // Disallow loopback names
        if (host == "localhost" || host.EndsWith(".localhost") || host.EndsWith(".local") || host.EndsWith(".internal"))
        {
            return (false, "Local/internal hostnames are forbidden.");
        }

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(host);
            if (addresses.Length == 0)
            {
                return (false, "Host could not be resolved.");
            }

            foreach (var ip in addresses)
            {
                if (IsPrivateOrRestrictedIp(ip))
                {
                    return (false, $"Destination IP {ip} is in a private, loopback, or cloud-metadata network.");
                }
            }
        }
        catch (Exception ex)
        {
            return (false, $"DNS resolution error: {ex.Message}");
        }

        return (true, null);
    }

    public static bool IsPrivateOrRestrictedIp(IPAddress ip)
    {
        if (IPAddress.IsLoopback(ip)) return true;

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = ip.GetAddressBytes();

            // 10.0.0.0/8
            if (bytes[0] == 10) return true;

            // 172.16.0.0/12
            if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) return true;

            // 192.168.0.0/16
            if (bytes[0] == 192 && bytes[1] == 168) return true;

            // 169.254.0.0/16 (Link local / AWS/GCP/Azure Cloud Metadata 169.254.169.254)
            if (bytes[0] == 169 && bytes[1] == 254) return true;

            // 127.0.0.0/8
            if (bytes[0] == 127) return true;

            // 0.0.0.0/8
            if (bytes[0] == 0) return true;
        }
        else if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast) return true;

            var bytes = ip.GetAddressBytes();
            // Unique local fc00::/7
            if ((bytes[0] & 0xfe) == 0xfc) return true;
        }

        return false;
    }
}
