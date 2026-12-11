using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Products;

namespace ArabicDiraco.Infrastructure.Services;

/// <summary>
/// Checks a product domain by requesting <c>/.well-known/diraco-portal</c> on it, like a browser would, and records
/// the certificate. Connects directly (no proxy), follows no redirects, reads at most 4 KB, and refuses addresses on
/// private, loopback or link-local networks (checked on the address actually connected to, so a DNS answer can't
/// steer the check into the internal network) unless local hosts are allowed for development.
/// </summary>
public sealed class ProductDomainProbe : IProductDomainProbe
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private const int MaxBytes = 4096;

    private readonly ProductOptions _options;
    private readonly ILogger<ProductDomainProbe> _logger;

    public ProductDomainProbe(ProductOptions options, ILogger<ProductDomainProbe> logger)
    {
        _options = options;
        _logger = logger;
    }

    public async Task<ProductDomainProbeResult> ProbeAsync(string host, CancellationToken ct)
    {
        var https = !string.Equals(_options.CheckScheme, "http", StringComparison.OrdinalIgnoreCase);
        X509Certificate2? certificate = null;
        var policyErrors = SslPolicyErrors.None;
        var blocked = false;

        using var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            ConnectTimeout = TimeSpan.FromSeconds(5),
            AutomaticDecompression = DecompressionMethods.None,
            MaxResponseHeadersLength = 32,
            ConnectCallback = async (context, token) =>
            {
                var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, token);
                var usable = addresses.Where(a => _options.AllowLocalHosts || IsPublic(a)).ToArray();
                if (usable.Length == 0)
                {
                    blocked = addresses.Length > 0;
                    throw new HttpRequestException(blocked ? "The host points to a private network address." : "The host has no address.");
                }
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(usable, context.DnsEndPoint.Port, token);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
            SslOptions = new SslClientAuthenticationOptions
            {
                // Accept every certificate so the check can still see whether the portal answers, but record the
                // certificate and any problem with it: an invalid certificate is reported as such.
                RemoteCertificateValidationCallback = (_, cert, _, errors) =>
                {
                    if (cert is not null) certificate = new X509Certificate2(cert);
                    policyErrors = errors;
                    return true;
                }
            }
        };
        using var client = new HttpClient(handler) { Timeout = Timeout };

        var challenge = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var authority = _options.CheckPort is { } port ? $"{host}:{port}" : host;
        var url = $"{(https ? "https" : "http")}://{authority}{ProductPortalCheck.Path}?challenge={challenge}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.UserAgent.ParseAdd("DIRACO-DomainCheck/1.0");

        string sslStatus = https ? ProductSslStatuses.Unknown : ProductSslStatuses.None;
        DateTime? sslExpires = null;
        string? sslIssuer = null;
        void ReadCertificate()
        {
            if (!https) return;
            if (certificate is null) { sslStatus = ProductSslStatuses.Unknown; return; }
            sslExpires = certificate.NotAfter.ToUniversalTime();
            sslIssuer = certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: true);
            sslStatus = policyErrors != SslPolicyErrors.None
                ? ProductSslStatuses.Invalid
                : ProductDomainChecks.SslStatusFor(sslExpires.Value, DateTime.UtcNow);
        }

        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            ReadCertificate();
            var sslNote = policyErrors == SslPolicyErrors.None ? null : $" The certificate is not valid for this host ({policyErrors}).";
            var code = (int)response.StatusCode;
            if (code is >= 300 and < 400)
                return new(true, false, null, $"The address redirects to {response.Headers.Location}. Point it at the portal directly.{sslNote}",
                    sslStatus, sslExpires, sslIssuer);
            if (code != 200)
                return new(true, false, null, $"The address answered with HTTP {code} instead of the portal.{sslNote}", sslStatus, sslExpires, sslIssuer);

            var body = await ReadLimitedAsync(response, ct);
            if (body is null) return new(true, false, null, "The answer was too large to be the portal's.", sslStatus, sslExpires, sslIssuer);
            try
            {
                using var json = JsonDocument.Parse(body);
                var root = json.RootElement;
                string? Text(string name) => root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                var isPortal = Text("portal") == ProductPortalCheck.Marker && Text("challenge") == challenge &&
                               string.Equals(Text("host"), host, StringComparison.OrdinalIgnoreCase);
                if (!isPortal)
                    return new(true, false, null, $"The address answers, but not with the DIRACO portal for this host.{sslNote}", sslStatus, sslExpires, sslIssuer);
                return new(true, true, Text("product"), sslNote?.Trim(), sslStatus, sslExpires, sslIssuer);
            }
            catch (JsonException)
            {
                return new(true, false, null, $"The address answers, but not with the DIRACO portal.{sslNote}", sslStatus, sslExpires, sslIssuer);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            ReadCertificate();
            return new(false, false, null, "The address did not answer within 10 seconds.", sslStatus, sslExpires, sslIssuer);
        }
        catch (HttpRequestException ex)
        {
            ReadCertificate();
            _logger.LogDebug(ex, "Domain check for {Host} failed.", host);
            var message = blocked ? "The host points to a private network address, which is never checked."
                : ex.InnerException is SocketException se && se.SocketErrorCode == SocketError.HostNotFound ? "The host has no DNS record yet."
                : ex.Message.Contains("no address", StringComparison.OrdinalIgnoreCase) ? "The host has no DNS record yet."
                : $"The address could not be reached ({Short(ex)}).";
            return new(false, false, null, message, https && certificate is null ? ProductSslStatuses.Unknown : sslStatus, sslExpires, sslIssuer);
        }
        finally
        {
            certificate?.Dispose();
        }
    }

    private static string Short(Exception ex)
    {
        var inner = ex.InnerException ?? ex;
        var text = inner.Message;
        return text.Length > 160 ? text[..160] : text;
    }

    private static async Task<string?> ReadLimitedAsync(HttpResponseMessage response, CancellationToken ct)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[MaxBytes + 1];
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), ct);
            if (read == 0) break;
            total += read;
        }
        return total > MaxBytes ? null : System.Text.Encoding.UTF8.GetString(buffer, 0, total);
    }

    /// <summary>False for loopback, private, carrier-grade NAT, link-local, multicast, reserved and documentation ranges.</summary>
    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address)) return false;
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return !(b[0] == 0 || b[0] == 10 || b[0] == 127 || b[0] >= 224 ||
                     (b[0] == 100 && b[1] >= 64 && b[1] <= 127) ||
                     (b[0] == 169 && b[1] == 254) ||
                     (b[0] == 172 && b[1] >= 16 && b[1] <= 31) ||
                     (b[0] == 192 && b[1] == 0 && b[2] == 0) ||
                     (b[0] == 192 && b[1] == 0 && b[2] == 2) ||
                     (b[0] == 192 && b[1] == 168) ||
                     (b[0] == 198 && (b[1] == 18 || b[1] == 19)) ||
                     (b[0] == 198 && b[1] == 51 && b[2] == 100) ||
                     (b[0] == 203 && b[1] == 0 && b[2] == 113));
        }
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (address.Equals(IPAddress.IPv6None) || address.Equals(IPAddress.IPv6Any)) return false;
            if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast || address.IsIPv6UniqueLocal) return false;
            var b = address.GetAddressBytes();
            if (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0d && b[3] == 0xb8) return false; // documentation 2001:db8::/32
            if (b[0] == 0x00 && b[1] == 0x64 && b[2] == 0xff && b[3] == 0x9b) return false; // NAT64 64:ff9b::/96
            return true;
        }
        return false;
    }
}
