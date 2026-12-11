using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Technology;

namespace ArabicDiraco.Infrastructure.Technology;

/// <summary>
/// Reads a GitHub repository's public metadata through the GitHub REST API: the repository (licence detected by GitHub,
/// language, archived flag, last push, stars), its latest release and its published security advisories. Only
/// <c>https://api.github.com</c> is called, with an owner and repository name that passed
/// <see cref="GitHubRepositoryAddress"/>; nothing from the repository itself is downloaded or run. An optional
/// read-only token (<c>GitHub:Token</c>, from the environment) raises the rate limit.
/// </summary>
public sealed class GitHubSourceInspector : ITechnologySourceInspector
{
    public static readonly Uri ApiBase = new("https://api.github.com/");
    private const int MaxAdvisories = 100;
    private readonly HttpClient _http;
    private readonly ILogger<GitHubSourceInspector> _logger;

    public GitHubSourceInspector(HttpClient http, IConfiguration configuration, ILogger<GitHubSourceInspector> logger)
    {
        _http = http;
        _logger = logger;
        _http.BaseAddress = ApiBase;
        _http.Timeout = TimeSpan.FromSeconds(20);
        _http.MaxResponseContentBufferSize = 4 * 1024 * 1024;
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("diraco-technology-registry", "1.0"));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        _http.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        var token = configuration["GitHub:Token"];
        if (!string.IsNullOrWhiteSpace(token)) _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
    }

    public bool CanInspect(string? repositoryUrl) => GitHubRepositoryAddress.TryParse(repositoryUrl, out _, out _);

    public async Task<TechnologyInspection> InspectAsync(string repositoryUrl, CancellationToken ct)
    {
        if (!GitHubRepositoryAddress.TryParse(repositoryUrl, out var owner, out var repo))
            throw new TechnologyInspectionException("Not a GitHub repository address.");
        var path = $"repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repo)}";

        using var repoDoc = await GetAsync(path, ct)
            ?? throw new TechnologyInspectionException("GitHub doesn't know this repository, or it isn't public.");
        var root = repoDoc.RootElement;
        var licence = root.TryGetProperty("license", out var l) && l.ValueKind == JsonValueKind.Object ? Str(l, "spdx_id") : null;

        string? release = null;
        DateTime? releaseAt = null;
        using (var rel = await GetAsync($"{path}/releases/latest", ct))
        {
            if (rel is not null)
            {
                release = Str(rel.RootElement, "tag_name") is { } tag ? (tag.Length > 120 ? tag[..120] : tag) : null;
                releaseAt = Date(rel.RootElement, "published_at");
            }
        }

        var advisories = new List<TechnologyAdvisoryDto>();
        var advisoriesRead = true;
        try
        {
            using var adv = await GetAsync($"{path}/security-advisories?state=published&per_page={MaxAdvisories}", ct);
            // A repository with no advisories answers 200 with an empty list; 404 means GitHub won't show them to us
            // (private repository or no access), so they are unknown rather than none.
            if (adv is null) advisoriesRead = false;
            else if (adv.RootElement.ValueKind == JsonValueKind.Array)
                foreach (var a in adv.RootElement.EnumerateArray().Take(MaxAdvisories))
                {
                    var id = Str(a, "ghsa_id");
                    if (id is null) continue;
                    var severity = (Str(a, "severity") ?? "unknown").ToLowerInvariant();
                    var url = Str(a, "html_url");
                    advisories.Add(new TechnologyAdvisoryDto(id, severity is "low" or "medium" or "high" or "critical" ? severity : "unknown",
                        Date(a, "published_at"), Trim(Str(a, "summary") ?? "", 300),
                        url is not null && url.StartsWith("https://github.com/", StringComparison.Ordinal) ? url : null));
                }
        }
        catch (TechnologyInspectionException ex)
        {
            advisoriesRead = false;
            _logger.LogInformation("Advisories of {Owner}/{Repo} could not be read: {Message}", owner, repo, ex.Message);
        }

        return new TechnologyInspection(
            Str(root, "description") is { } d ? Trim(d, 500) : null,
            Str(root, "language") is { } lang ? Trim(lang, 40) : null,
            licence is { Length: > 0 and <= 100 } ? licence : null,
            root.TryGetProperty("archived", out var archived) && archived.ValueKind == JsonValueKind.True,
            Date(root, "pushed_at"),
            root.TryGetProperty("stargazers_count", out var stars) && stars.TryGetInt32(out var n) ? n : null,
            release, releaseAt, advisories, advisoriesRead);
    }

    /// <summary>The parsed body, or null on 404. Other failures throw <see cref="TechnologyInspectionException"/>.</summary>
    private async Task<JsonDocument?> GetAsync(string path, CancellationToken ct)
    {
        HttpResponseMessage response;
        try
        {
            response = await _http.GetAsync(path, HttpCompletionOption.ResponseContentRead, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new TechnologyInspectionException("GitHub didn't answer. Try again later.");
        }
        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            if (response.StatusCode == HttpStatusCode.TooManyRequests || (response.StatusCode == HttpStatusCode.Forbidden && IsRateLimited(response)))
                throw new TechnologyInspectionException("GitHub's rate limit was reached. Try again later, or set a read-only GitHub token on the server.");
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
            {
                var reason = await ReasonAsync(response, ct);
                throw new TechnologyInspectionException(reason is null
                    ? "GitHub refused the request. The repository may be private, or the server's network or token doesn't allow it."
                    : $"GitHub refused the request: {reason}");
            }
            if (!response.IsSuccessStatusCode)
                throw new TechnologyInspectionException($"GitHub answered {(int)response.StatusCode}.");
            try
            {
                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                return await JsonDocument.ParseAsync(stream, new JsonDocumentOptions { MaxDepth = 32 }, ct);
            }
            catch (JsonException)
            {
                throw new TechnologyInspectionException("GitHub's answer could not be read.");
            }
        }
    }

    /// <summary>GitHub marks a rate-limited 403 with no remaining requests (primary limit) or a retry-after header (secondary limit).</summary>
    private static bool IsRateLimited(HttpResponseMessage response) =>
        (response.Headers.TryGetValues("x-ratelimit-remaining", out var left) && left.FirstOrDefault() == "0") || response.Headers.RetryAfter is not null;

    /// <summary>The <c>message</c> of a refusal, as plain text of at most 200 characters, or null.</summary>
    private static async Task<string?> ReasonAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, new JsonDocumentOptions { MaxDepth = 8 }, ct);
            var message = Str(doc.RootElement, "message");
            if (string.IsNullOrWhiteSpace(message)) return null;
            var clean = new string(message.Where(c => !char.IsControl(c)).ToArray()).Trim();
            return clean.Length <= 200 ? clean : clean[..197].TrimEnd() + "…";
        }
        catch (Exception ex) when (ex is JsonException or IOException or HttpRequestException)
        {
            return null;
        }
    }

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static DateTime? Date(JsonElement e, string name) =>
        Str(e, name) is { } s && DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var d) ? d : null;

    private static string Trim(string s, int max) => s.Length <= max ? s : s[..max];
}
