namespace ArabicDiraco.Api.Configuration;

/// <summary>
/// The websites that may call the API from a browser with cookies or tokens (CORS with credentials).
/// Only the exact origins in App:AllowedOrigins (comma separated), App:FrontendUrl and App:AdminUrl are
/// allowed; any other website is refused. Wildcards are never accepted. In Development, pages on this
/// computer (localhost / 127.0.0.1, any port) are allowed as well, so the apps can run locally.
/// </summary>
public static class CorsOrigins
{
    /// <summary>The allowed origins from configuration, normalized ("https://example.com", no path or trailing slash).</summary>
    public static IReadOnlyList<string> FromConfiguration(IConfiguration configuration)
    {
        var values = (configuration["App:AllowedOrigins"] ?? string.Empty)
            .Split(new[] { ',', ';', ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Append(configuration["App:FrontendUrl"])
            .Append(configuration["App:AdminUrl"]);

        var origins = new List<string>();
        foreach (var value in values)
        {
            if (string.IsNullOrWhiteSpace(value)) continue;
            var origin = Normalize(value)
                ?? throw new InvalidOperationException(
                    $"App:AllowedOrigins contains '{value}', which is not an allowed website address. Use full addresses such as https://example.com, without wildcards.");
            if (!origins.Contains(origin)) origins.Add(origin);
        }
        return origins;
    }

    /// <summary>"https://Example.com/" becomes "https://example.com"; wildcards, paths and other schemes give null.</summary>
    public static string? Normalize(string value)
    {
        var text = value.Trim();
        if (text.Contains('*')) return null;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)) return null;
        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) return null;
        if (!string.IsNullOrEmpty(uri.UserInfo) || uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)) return null;
        return uri.GetLeftPart(UriPartial.Authority).ToLowerInvariant();
    }

    /// <summary>Whether a browser origin may call the API.</summary>
    public static bool IsAllowed(string? origin, IReadOnlyCollection<string> allowed, bool allowLoopback)
    {
        if (string.IsNullOrWhiteSpace(origin)) return false;
        var normalized = Normalize(origin);
        if (normalized is null) return false;
        if (allowed.Contains(normalized)) return true;
        return allowLoopback && Uri.TryCreate(normalized, UriKind.Absolute, out var uri) && uri.IsLoopback;
    }
}
