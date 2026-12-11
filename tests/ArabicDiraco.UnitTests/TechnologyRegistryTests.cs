using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using ArabicDiraco.Application.Technology;
using ArabicDiraco.Infrastructure.Technology;
using Xunit;

namespace ArabicDiraco.UnitTests;

/// <summary>DIRACO 3.1 G2: licence policy, SPDX expressions, CycloneDX import, repository health and the GitHub inspector.</summary>
public class TechnologyRegistryTests
{
    private static readonly TechnologyLicencePolicy Policy = TechnologyLicencePolicy.Default;

    private static string RepoFile(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray()))) dir = dir.Parent;
        return dir is null ? throw new FileNotFoundException(string.Join('/', parts)) : Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray());
    }

    public static IEnumerable<object?[]> Vectors()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(RepoFile("tools", "supplychain", "testdata", "policy-vectors.json")));
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var expr = c.GetProperty("expression").ValueKind == JsonValueKind.Null ? null : c.GetProperty("expression").GetString();
            var outcomes = c.GetProperty("outcomes").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
            yield return new object?[] { expr, c.GetProperty("class").GetString(), JsonSerializer.Serialize(outcomes) };
        }
    }

    [Theory]
    [MemberData(nameof(Vectors))]
    public void Shared_policy_vectors_give_the_same_answers_as_the_python_check(string? expression, string expectedClass, string outcomesJson)
    {
        Policy.Classify(expression).Should().Be(expectedClass, expression);
        foreach (var (method, outcome) in JsonSerializer.Deserialize<Dictionary<string, string>>(outcomesJson)!)
            Policy.Evaluate(expression, method).Outcome.Should().Be(outcome, $"{expression} used as {method}");
    }

    [Fact]
    public void The_policy_file_is_the_same_one_the_ci_check_reads()
    {
        var embedded = Policy.Version;
        using var doc = JsonDocument.Parse(File.ReadAllText(RepoFile("src", "ArabicDiraco.Application", "Technology", "licence-policy.json")));
        doc.RootElement.GetProperty("version").GetInt32().Should().Be(embedded);
        Policy.Order.Should().Contain(new[] { "permissive", "weak-copyleft", "strong-copyleft", "network-copyleft", "source-available", "commercial", "unknown" });
        // AGPL, SSPL, BUSL and commercial components never go into the closed platform as a library.
        foreach (var lic in new[] { "AGPL-3.0-only", "SSPL-1.0", "BUSL-1.1", "LicenseRef-Commercial", "GPL-3.0-only" })
            Policy.Evaluate(lic, TechnologyMethods.Library).Outcome.Should().NotBe(LicenceOutcomes.Allowed, lic);
        Policy.Evaluate("AGPL-3.0-only", TechnologyMethods.Service).Outcome.Should().Be(LicenceOutcomes.Owner);
        Policy.Evaluate("BUSL-1.1", TechnologyMethods.Library).Outcome.Should().Be(LicenceOutcomes.Forbidden);
    }

    [Theory]
    [InlineData("Apache License, Version 2.0", "Apache-2.0")]
    [InlineData("mit", "MIT")]
    [InlineData("MIT or apache-2.0", "MIT OR Apache-2.0")]
    public void Normalize_writes_canonical_spdx(string input, string expected) => Policy.Normalize(input).Should().Be(expected);

    [Fact]
    public void A_policy_that_misses_a_rule_is_refused()
    {
        var broken = """{"version":1,"methods":["library","service","tool","reference"],"outcomes":["allowed","review","owner","forbidden"],"order":["permissive","unknown"],"classes":{"permissive":{"label":"P","licences":["MIT"],"rules":{"library":"allowed","service":"allowed","tool":"allowed"}},"unknown":{"label":"U","licences":[],"rules":{"library":"review","service":"review","tool":"review","reference":"allowed"}}},"aliases":{},"exceptions":{"linking":[]}}""";
        var act = () => new TechnologyLicencePolicy(broken);
        act.Should().Throw<Exception>();
    }

    [Theory]
    [InlineData("https://github.com/open-telemetry/opentelemetry-collector", true, "open-telemetry", "opentelemetry-collector")]
    [InlineData("https://github.com/qdrant/qdrant.git", true, "qdrant", "qdrant")]
    [InlineData("https://github.com/qdrant/qdrant/", true, "qdrant", "qdrant")]
    [InlineData("http://github.com/qdrant/qdrant", false, "", "")]
    [InlineData("https://github.com.evil.example/qdrant/qdrant", false, "", "")]
    [InlineData("https://github.com/qdrant/qdrant/tree/main", false, "", "")]
    [InlineData("https://github.com/qdrant/../secret", false, "", "")]
    [InlineData("https://user:pass@github.com/qdrant/qdrant", false, "", "")]
    [InlineData("https://github.com/qdrant/.hidden", false, "", "")]
    [InlineData(null, false, "", "")]
    public void Only_plain_github_repository_addresses_can_be_inspected(string? url, bool ok, string owner, string repo)
    {
        GitHubRepositoryAddress.TryParse(url, out var o, out var r).Should().Be(ok);
        if (ok) (o, r).Should().Be((owner, repo));
    }

    [Fact]
    public void Repository_health_reads_maintenance_and_advisories()
    {
        var now = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);
        TechnologyHealth.Maintenance(true, now, now).Should().Be("archived");
        TechnologyHealth.Maintenance(false, null, now).Should().Be("unknown");
        TechnologyHealth.Maintenance(false, now.AddDays(-400), now).Should().Be("stale");
        TechnologyHealth.Maintenance(false, now.AddDays(-200), now).Should().Be("slow");
        TechnologyHealth.Maintenance(false, now.AddDays(-3), now).Should().Be("active");

        TechnologyHealth.Security(Array.Empty<TechnologyAdvisoryDto>(), now).Should().Be("none_published");
        TechnologyHealth.Security(Array.Empty<TechnologyAdvisoryDto>(), now, read: false).Should().Be("unknown");
        TechnologyHealth.Security(new[] { new TechnologyAdvisoryDto("GHSA-1", "critical", now.AddDays(-500), "old", null) }, now).Should().Be("older_only");
        TechnologyHealth.Security(new[] { new TechnologyAdvisoryDto("GHSA-2", "medium", now.AddDays(-10), "x", null) }, now).Should().Be("recent_moderate");
        TechnologyHealth.Security(new[] { new TechnologyAdvisoryDto("GHSA-3", "high", now.AddDays(-10), "x", null) }, now).Should().Be("recent_high");
        TechnologyHealth.NeedsAttention("active", "recent_high").Should().BeTrue();
        TechnologyHealth.NeedsAttention("stale", "none_published").Should().BeTrue();
        TechnologyHealth.NeedsAttention("active", "older_only").Should().BeFalse();
    }

    private const string Bom = """
    {
      "bomFormat": "CycloneDX", "specVersion": "1.6",
      "metadata": { "timestamp": "2026-12-10T08:00:00Z", "component": { "name": "arabicdiraco" },
        "properties": [ { "name": "diraco:commit", "value": "6fa357be" }, { "name": "diraco:branch", "value": "claude/x" } ] },
      "components": [
        { "type": "library", "name": "svelte", "version": "5.1.0", "purl": "pkg:npm/svelte@5.1.0", "licenses": [ { "license": { "id": "MIT" } } ] },
        { "type": "library", "group": "@sveltejs", "name": "kit", "version": "2.8.0", "purl": "pkg:npm/%40sveltejs/kit@2.8.0", "licenses": [ { "expression": "MIT" } ] },
        { "type": "library", "name": "Npgsql", "version": "9.0.0", "purl": "pkg:nuget/Npgsql@9.0.0", "licenses": [ { "license": { "id": "PostgreSQL" } } ] },
        { "type": "library", "name": "some-gpl", "version": "1.0.0", "purl": "pkg:npm/some-gpl@1.0.0", "licenses": [ { "license": { "id": "GPL-3.0-only" } } ] },
        { "type": "library", "name": "build-only-gpl", "version": "1.0.0", "purl": "pkg:npm/build-only-gpl@1.0.0", "scope": "excluded", "licenses": [ { "license": { "id": "GPL-3.0-only" } } ] },
        { "type": "library", "name": "dual", "version": "1.0.0", "purl": "pkg:npm/dual@1.0.0", "licenses": [ { "license": { "id": "MIT" } }, { "license": { "id": "Apache-2.0" } } ] },
        { "type": "library", "name": "mystery", "version": "0.1.0", "purl": "pkg:pypi/mystery@0.1.0" },
        { "type": "library", "name": "svelte", "version": "5.1.0", "purl": "pkg:npm/svelte@5.1.0", "licenses": [ { "license": { "id": "MIT" } } ] },
        { "type": "library", "name": "parent", "version": "1.0.0", "purl": "pkg:npm/parent@1.0.0", "licenses": [ { "license": { "id": "ISC" } } ],
          "components": [ { "type": "library", "name": "child", "version": "2.0.0", "purl": "pkg:npm/child@2.0.0", "licenses": [ { "license": { "name": "BSD" } } ] } ] }
      ]
    }
    """;

    [Fact]
    public void CycloneDx_components_are_read_with_licences_scope_and_ecosystem()
    {
        using var doc = JsonDocument.Parse(Bom);
        var bom = CycloneDxReader.Read(doc);
        bom.SpecVersion.Should().Be("1.6");
        bom.Commit.Should().Be("6fa357be");
        bom.Branch.Should().Be("claude/x");
        bom.Name.Should().Be("arabicdiraco");
        bom.Components.Should().HaveCount(9, "the duplicate svelte entry counts once and nested components count");
        var byName = bom.Components.ToDictionary(c => c.Name);
        byName["@sveltejs/kit"].Ecosystem.Should().Be("npm");
        byName["Npgsql"].Ecosystem.Should().Be("nuget");
        byName["mystery"].Ecosystem.Should().Be("pypi");
        byName["mystery"].LicenceExpression.Should().BeNull();
        byName["build-only-gpl"].Method.Should().Be(TechnologyMethods.Tool);
        byName["some-gpl"].Method.Should().Be(TechnologyMethods.Library);
        byName["dual"].LicenceExpression.Should().Be("MIT AND Apache-2.0", "several entries all count, so no copyleft licence is missed");
        byName["child"].LicenceExpression.Should().Be("BSD");

        Policy.Evaluate(byName["some-gpl"].LicenceExpression, byName["some-gpl"].Method).Outcome.Should().Be(LicenceOutcomes.Forbidden);
        Policy.Evaluate(byName["build-only-gpl"].LicenceExpression, byName["build-only-gpl"].Method).Outcome.Should().Be(LicenceOutcomes.Allowed);
        Policy.Evaluate(byName["mystery"].LicenceExpression, byName["mystery"].Method).Outcome.Should().Be(LicenceOutcomes.Review);
        Policy.Evaluate(byName["child"].LicenceExpression, TechnologyMethods.Library).Outcome.Should().Be(LicenceOutcomes.Allowed);
    }

    [Theory]
    [InlineData("""{"bomFormat":"SPDX","specVersion":"1.6","components":[]}""")]
    [InlineData("""{"bomFormat":"CycloneDX","specVersion":"1.2","components":[]}""")]
    [InlineData("""{"specVersion":"1.6"}""")]
    public void Other_formats_and_old_cyclonedx_versions_are_refused(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var act = () => CycloneDxReader.Read(doc);
        act.Should().Throw<FormatException>();
    }

    // ------------------------------------------------------------ GitHub inspector (no network: a stub answers)

    private sealed class StubHandler : HttpMessageHandler
    {
        public readonly List<HttpRequestMessage> Requests = new();
        public readonly Dictionary<string, (HttpStatusCode Status, string Body)> Answers = new();
        public readonly Dictionary<string, Dictionary<string, string>> Headers = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            var key = request.RequestUri!.PathAndQuery;
            var (status, body) = Answers.TryGetValue(key, out var a) ? a : (HttpStatusCode.NotFound, "{}");
            var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            if (Headers.TryGetValue(key, out var extra))
                foreach (var (name, value) in extra) response.Headers.TryAddWithoutValidation(name, value);
            return Task.FromResult(response);
        }
    }

    private static GitHubSourceInspector Inspector(StubHandler handler, string? token = null) =>
        new(new HttpClient(handler), new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["GitHub:Token"] = token }).Build(),
            NullLogger<GitHubSourceInspector>.Instance);

    [Fact]
    public async Task The_inspector_reads_only_metadata_from_the_github_api()
    {
        var handler = new StubHandler();
        handler.Answers["/repos/qdrant/qdrant"] = (HttpStatusCode.OK, """{"description":"Vector search","language":"Rust","license":{"spdx_id":"Apache-2.0"},"archived":false,"pushed_at":"2026-12-01T10:00:00Z","stargazers_count":25000}""");
        handler.Answers["/repos/qdrant/qdrant/releases/latest"] = (HttpStatusCode.OK, """{"tag_name":"v1.13.0","published_at":"2026-11-20T00:00:00Z"}""");
        handler.Answers["/repos/qdrant/qdrant/security-advisories?state=published&per_page=100"] = (HttpStatusCode.OK,
            """[{"ghsa_id":"GHSA-aaaa-bbbb-cccc","severity":"high","published_at":"2026-06-01T00:00:00Z","summary":"Path traversal","html_url":"https://github.com/qdrant/qdrant/security/advisories/GHSA-aaaa-bbbb-cccc"},{"ghsa_id":"GHSA-x","severity":"weird","summary":"s","html_url":"https://evil.example/x"}]""");

        var result = await Inspector(handler, "test-token").InspectAsync("https://github.com/qdrant/qdrant", CancellationToken.None);
        result.LicenceSpdx.Should().Be("Apache-2.0");
        result.Language.Should().Be("Rust");
        result.Stars.Should().Be(25000);
        result.LatestRelease.Should().Be("v1.13.0");
        result.AdvisoriesRead.Should().BeTrue();
        result.Advisories.Should().HaveCount(2);
        result.Advisories[0].Severity.Should().Be("high");
        result.Advisories[1].Severity.Should().Be("unknown");
        result.Advisories[1].Url.Should().BeNull("only links to github.com are kept");

        handler.Requests.Should().OnlyContain(r => r.RequestUri!.Host == "api.github.com" && r.Method == HttpMethod.Get);
        handler.Requests[0].Headers.Authorization!.Scheme.Should().Be("Bearer");
    }

    [Fact]
    public async Task Missing_repositories_refusals_and_rate_limits_are_reported_and_advisories_can_be_unknown()
    {
        var handler = new StubHandler();
        var missing = () => Inspector(handler).InspectAsync("https://github.com/nobody/nothing", CancellationToken.None);
        await missing.Should().ThrowAsync<TechnologyInspectionException>();

        handler.Answers["/repos/a/b"] = (HttpStatusCode.OK, """{"license":null,"archived":true}""");
        handler.Answers["/repos/a/b/security-advisories?state=published&per_page=100"] = (HttpStatusCode.Forbidden, "{}");
        var result = await Inspector(handler).InspectAsync("https://github.com/a/b", CancellationToken.None);
        result.IsArchived.Should().BeTrue();
        result.LicenceSpdx.Should().BeNull();
        result.LatestRelease.Should().BeNull("404 means no release");
        result.AdvisoriesRead.Should().BeFalse();

        handler.Answers["/repos/m/n"] = (HttpStatusCode.OK, """{"license":{"spdx_id":"MIT"}}""");
        var hidden = await Inspector(handler).InspectAsync("https://github.com/m/n", CancellationToken.None);
        hidden.AdvisoriesRead.Should().BeFalse("GitHub answers 404 when it won't show the advisories; that is unknown, not none");

        handler.Answers["/repos/c/d"] = (HttpStatusCode.TooManyRequests, "{}");
        var limited = () => Inspector(handler).InspectAsync("https://github.com/c/d", CancellationToken.None);
        (await limited.Should().ThrowAsync<TechnologyInspectionException>()).WithMessage("*rate limit*");

        // A 403 is only a rate limit when GitHub says so; otherwise it is a refusal, with GitHub's reason.
        handler.Answers["/repos/e/f"] = (HttpStatusCode.Forbidden, """{"message":"API rate limit exceeded"}""");
        handler.Headers["/repos/e/f"] = new() { ["x-ratelimit-remaining"] = "0" };
        (await ((Func<Task>)(() => Inspector(handler).InspectAsync("https://github.com/e/f", CancellationToken.None)))
            .Should().ThrowAsync<TechnologyInspectionException>()).WithMessage("*rate limit*");
        handler.Answers["/repos/g/h"] = (HttpStatusCode.Forbidden, """{"message":"Resource not\u0007 accessible by integration"}""");
        (await ((Func<Task>)(() => Inspector(handler).InspectAsync("https://github.com/g/h", CancellationToken.None)))
            .Should().ThrowAsync<TechnologyInspectionException>()).WithMessage("GitHub refused the request: Resource not accessible by integration");
        handler.Answers["/repos/i/j"] = (HttpStatusCode.Forbidden, "{\"message\":\"" + new string('x', 500) + "\"}");
        (await ((Func<Task>)(() => Inspector(handler).InspectAsync("https://github.com/i/j", CancellationToken.None)))
            .Should().ThrowAsync<TechnologyInspectionException>()).Which.Message.Length.Should().BeLessThan(240);
        handler.Answers["/repos/k/l"] = (HttpStatusCode.Forbidden, "not json");
        (await ((Func<Task>)(() => Inspector(handler).InspectAsync("https://github.com/k/l", CancellationToken.None)))
            .Should().ThrowAsync<TechnologyInspectionException>()).WithMessage("*may be private*");

        var notGithub = () => Inspector(handler).InspectAsync("https://gitlab.com/a/b", CancellationToken.None);
        await notGithub.Should().ThrowAsync<TechnologyInspectionException>();
    }
}
