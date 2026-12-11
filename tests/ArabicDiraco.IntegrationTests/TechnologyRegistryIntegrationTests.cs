using System.Collections.Concurrent;
using System.Net;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ArabicDiraco.Application.Technology;
using ArabicDiraco.Infrastructure.Persistence;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

/// <summary>A repository inspection that answers from a table instead of GitHub.</summary>
public sealed class FakeTechnologyInspector : ITechnologySourceInspector
{
    public ConcurrentDictionary<string, TechnologyInspection> Answers { get; } = new(StringComparer.Ordinal);

    public bool CanInspect(string? repositoryUrl) => GitHubRepositoryAddress.TryParse(repositoryUrl, out _, out _);

    public Task<TechnologyInspection> InspectAsync(string repositoryUrl, CancellationToken ct) =>
        Answers.TryGetValue(repositoryUrl, out var found)
            ? Task.FromResult(found)
            : throw new TechnologyInspectionException("GitHub doesn't know this repository, or it isn't public.");

    public static TechnologyInspection Healthy(string licence, params TechnologyAdvisoryDto[] advisories) =>
        new("A project", "Go", licence, false, DateTime.UtcNow.AddDays(-3), 1000, "v1.0.0", DateTime.UtcNow.AddDays(-20), advisories);
}

public sealed class TechnologyWebApplicationFactory : CustomWebApplicationFactory
{
    public FakeTechnologyInspector Inspector { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<ITechnologySourceInspector>();
            services.AddSingleton<ITechnologySourceInspector>(Inspector);
        });
    }
}

/// <summary>
/// DIRACO 3.1 G2 over HTTP: the technology registry's lifecycle, the licence policy, approval for integration and
/// licence acceptance by other people, repository inspection, history, and SBOM import.
/// </summary>
public class TechnologyRegistryIntegrationTests : PlatformApiTestBase, IClassFixture<TechnologyWebApplicationFactory>
{
    private readonly TechnologyWebApplicationFactory _tech;

    public TechnologyRegistryIntegrationTests(TechnologyWebApplicationFactory factory) : base(factory) => _tech = factory;

    private static Task<Reply> Patch(HttpClient c, string url, object body) => Send(c, HttpMethod.Patch, url, body);

    private static async Task<JsonNode> Create(HttpClient admin, string key, string licence, string method, string? repo = null)
    {
        var res = await Post(admin, "/api/v1/technology/projects", new
        {
            key, name = $"Project {key}", purpose = "Solves a problem in DIRACO", category = "monitoring", method,
            licenceExpression = licence, repositoryUrl = repo ?? $"https://github.com/example/{key}"
        });
        res.Status.Should().Be(HttpStatusCode.Created, res.Body?.ToJsonString());
        return res.Json;
    }

    /// <summary>Gives editor@ a role that may decide technology approvals, so a third person can approve critical ones.</summary>
    private async Task<HttpClient> TechnologyOfficer(HttpClient superAdmin, string suffix)
    {
        var role = await Post(superAdmin, "/api/v1/cms/roles", new
        {
            name = $"Technology officer {suffix}",
            permissions = new { rules = new object[] { new { resource = "technology-registry", actions = new[] { "read", "publish", "manage" } } } }
        });
        role.Status.Should().Be(HttpStatusCode.Created, role.Body?.ToJsonString());
        var editorId = await UserId(superAdmin, "editor@diraco.com");
        (await Put(superAdmin, $"/api/v1/cms/access/users/{editorId}", new { roles = new[] { "editor", role.Json["key"]!.GetValue<string>() } }))
            .Status.Should().Be(HttpStatusCode.OK);
        return await As("editor@diraco.com");
    }

    private static string[] Blockers(JsonNode project) => project["blockers"]!.AsArray().Select(b => b!.GetValue<string>()).ToArray();

    [Fact]
    public async Task Approval_for_integration_needs_the_reviews_an_inspection_and_someone_else()
    {
        var admin = await As("admin@diraco.com");
        var superAdmin = await As("superadmin@diraco.com");
        var listener = await As("listener@diraco.com");
        var editor = await As("editor@diraco.com");
        (await Get(listener, "/api/v1/technology/projects")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Post(editor, "/api/v1/technology/projects", new { key = "nope", name = "Nope", purpose = "No permission" }))
            .Status.Should().Be(HttpStatusCode.Forbidden);

        var repo = "https://github.com/example/otel-collector";
        _tech.Inspector.Answers[repo] = FakeTechnologyInspector.Healthy("Apache-2.0");
        (await Post(admin, "/api/v1/technology/projects", new { key = "otel-direct", name = "x", purpose = "xyz", classification = "approved_integration" }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "nobody approves a project for integration by creating it");
        var created = await Post(admin, "/api/v1/technology/projects", new
        {
            key = "otel-collector", name = "OpenTelemetry Collector", purpose = "Collects traces and metrics", category = "monitoring",
            method = "service", repositoryUrl = repo + ".git"
        });
        created.Status.Should().Be(HttpStatusCode.Created, created.Body?.ToJsonString());
        created.Json["repositoryUrl"]!.GetValue<string>().Should().Be(repo);
        created.Json["stage"]!.GetValue<string>().Should().Be("research");
        created.Json["licence"]!["class"]!.GetValue<string>().Should().Be("unknown");
        (await Post(admin, "/api/v1/technology/projects", new { key = "otel-collector", name = "Twice", purpose = "Duplicate" }))
            .Status.Should().Be(HttpStatusCode.BadRequest);

        (await Post(admin, "/api/v1/technology/projects/otel-collector/submit", new { reason = "Too early" })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Patch(admin, "/api/v1/technology/projects/otel-collector", new { stage = "integration" })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Patch(admin, "/api/v1/technology/projects/otel-collector", new { stage = "approval" })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Patch(admin, "/api/v1/technology/projects/otel-collector", new { classification = "approved_integration" })).Status.Should().Be(HttpStatusCode.BadRequest);
        var moved = await Patch(admin, "/api/v1/technology/projects/otel-collector", new { stage = "technical_proposal", note = "Reviews done" });
        moved.Status.Should().Be(HttpStatusCode.OK, moved.Body?.ToJsonString());
        Blockers(moved.Json).Should().ContainMatch("*Inspect the repository*");

        var inspected = await Post(admin, "/api/v1/technology/projects/otel-collector/inspect");
        inspected.Status.Should().Be(HttpStatusCode.OK, inspected.Body?.ToJsonString());
        inspected.Json["licence"]!["expression"]!.GetValue<string>().Should().Be("Apache-2.0", "GitHub's licence fills an empty licence");
        inspected.Json["licence"]!["outcome"]!.GetValue<string>().Should().Be("allowed");
        inspected.Json["maintenanceStatus"]!.GetValue<string>().Should().Be("active");
        inspected.Json["securityStatus"]!.GetValue<string>().Should().Be("none_published");
        Blockers(inspected.Json).Should().BeEmpty();

        var submitted = await Post(admin, "/api/v1/technology/projects/otel-collector/submit", new { reason = "Needed for tracing" });
        submitted.Status.Should().Be(HttpStatusCode.OK, submitted.Body?.ToJsonString());
        submitted.Json["impact"]!.GetValue<string>().Should().Be("high");
        var approvalId = submitted.Json["id"]!.GetValue<string>();
        var waiting = (await Get(admin, "/api/v1/technology/projects/otel-collector")).Json;
        waiting["stage"]!.GetValue<string>().Should().Be("approval");
        waiting["pendingApprovals"]!.AsArray().Should().ContainSingle();
        (await Post(admin, "/api/v1/technology/projects/otel-collector/submit", new { reason = "Again" })).Status.Should().Be(HttpStatusCode.Conflict);
        (await Delete(admin, "/api/v1/technology/projects/otel-collector")).Status.Should().Be(HttpStatusCode.Conflict, "an approval request is open");

        (await Post(admin, $"/api/v1/cms/approvals/{approvalId}/approve")).Status.Should().Be(HttpStatusCode.Forbidden, "nobody approves their own request");
        var approved = await Post(superAdmin, $"/api/v1/cms/approvals/{approvalId}/approve", new { note = "Licence and repository checked" });
        approved.Status.Should().Be(HttpStatusCode.OK, approved.Body?.ToJsonString());
        approved.Json["status"]!.GetValue<string>().Should().Be("executed", approved.Json.ToJsonString());

        var project = (await Get(admin, "/api/v1/technology/projects/otel-collector")).Json;
        project["classification"]!.GetValue<string>().Should().Be("approved_integration");
        project["stage"]!.GetValue<string>().Should().Be("integration");
        project["approvedByEmail"]!.GetValue<string>().Should().Be("superadmin@diraco.com");
        (await Patch(admin, "/api/v1/technology/projects/otel-collector", new { stage = "monitoring" })).Status.Should().Be(HttpStatusCode.OK);
        (await Delete(admin, "/api/v1/technology/projects/otel-collector")).Status.Should().Be(HttpStatusCode.Conflict, "approved projects aren't removed");

        // Changing the licence after approval withdraws the approval.
        var changed = await Patch(admin, "/api/v1/technology/projects/otel-collector", new { licenceExpression = "GPL-3.0-only" });
        changed.Status.Should().Be(HttpStatusCode.OK, changed.Body?.ToJsonString());
        changed.Json["classification"]!.GetValue<string>().Should().Be("evaluate");
        changed.Json["stage"]!.GetValue<string>().Should().Be("licence_review");
        changed.Json["approvedByEmail"].Should().BeNull();

        var history = (await Get(admin, "/api/v1/technology/projects/otel-collector/history")).Json.AsArray()
            .Select(h => h!["kind"]!.GetValue<string>()).ToList();
        history.Should().ContainInOrder("approval_reset", "stage", "approved", "inspected", "stage", "created");

        var audit = await Audit(admin, "action=technology.project.approve");
        audit.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Forbidden_licences_stop_and_copyleft_needs_the_owner_to_accept_it_with_two_people()
    {
        var admin = await As("admin@diraco.com");
        var superAdmin = await As("superadmin@diraco.com");
        var repo = "https://github.com/example/agpl-thing";
        _tech.Inspector.Answers[repo] = FakeTechnologyInspector.Healthy("AGPL-3.0-only");
        await Create(admin, "agpl-thing", "AGPL-3.0-only", "library", repo);
        (await Patch(admin, "/api/v1/technology/projects/agpl-thing", new { stage = "technical_proposal" })).Status.Should().Be(HttpStatusCode.OK);
        var inspected = (await Post(admin, "/api/v1/technology/projects/agpl-thing/inspect")).Json;
        inspected["licence"]!["outcome"]!.GetValue<string>().Should().Be("forbidden");
        Blockers(inspected).Should().ContainMatch("*AGPL*");
        var refused = await Post(admin, "/api/v1/technology/projects/agpl-thing/submit", new { reason = "Please" });
        refused.Status.Should().Be(HttpStatusCode.BadRequest, "AGPL code can't go into the closed platform as a library");
        (await Post(admin, "/api/v1/technology/projects/agpl-thing/licence-acceptance", new { reason = "Please" }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "a forbidden use can't be accepted either");

        // As a separate service AGPL may be used, but only once the owner accepts the licence.
        var service = await Patch(admin, "/api/v1/technology/projects/agpl-thing", new { method = "service" });
        service.Json["licence"]!["outcome"]!.GetValue<string>().Should().Be("owner");
        (await Post(admin, "/api/v1/technology/projects/agpl-thing/submit", new { reason = "Please" })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Post(admin, "/api/v1/technology/projects/agpl-thing/licence-acceptance", new { })).Status.Should().Be(HttpStatusCode.BadRequest, "a reason is required");
        var request = await Post(admin, "/api/v1/technology/projects/agpl-thing/licence-acceptance",
            new { reason = "Runs as its own service; we publish our changes to it, as the AGPL asks." });
        request.Status.Should().Be(HttpStatusCode.OK, request.Body?.ToJsonString());
        request.Json["impact"]!.GetValue<string>().Should().Be("critical");
        request.Json["requiredApprovals"]!.GetValue<int>().Should().BeGreaterThanOrEqualTo(2);
        var id = request.Json["id"]!.GetValue<string>();

        var first = await Post(superAdmin, $"/api/v1/cms/approvals/{id}/approve", new { note = "Agreed" });
        first.Json["status"]!.GetValue<string>().Should().Be("pending", "a licensing commitment needs two people");
        var officer = await TechnologyOfficer(superAdmin, "lic");
        var second = await Post(officer, $"/api/v1/cms/approvals/{id}/approve", new { note = "Second pair of eyes" });
        second.Json["status"]!.GetValue<string>().Should().Be("executed", second.Json.ToJsonString());

        var accepted = (await Get(admin, "/api/v1/technology/projects/agpl-thing")).Json;
        accepted["licence"]!["accepted"]!.GetValue<bool>().Should().BeTrue();
        Blockers(accepted).Should().BeEmpty();
        (await Post(admin, "/api/v1/technology/projects/agpl-thing/submit", new { reason = "Licence accepted" })).Status.Should().Be(HttpStatusCode.OK);

        // Using it another way needs a new acceptance.
        var tool = await Patch(admin, "/api/v1/technology/projects/agpl-thing", new { method = "tool" });
        tool.Json["licence"]!["accepted"]!.GetValue<bool>().Should().BeFalse();
    }

    [Fact]
    public async Task Reviewed_licences_need_notes_and_risky_repositories_need_a_security_review()
    {
        var admin = await As("admin@diraco.com");
        var repo = "https://github.com/example/lgpl-lib";
        _tech.Inspector.Answers[repo] = FakeTechnologyInspector.Healthy("LGPL-3.0-only",
            new TechnologyAdvisoryDto("GHSA-1234-5678-90ab", "critical", DateTime.UtcNow.AddDays(-30), "Remote code execution", null));
        await Create(admin, "lgpl-lib", "", "library", repo);
        await Patch(admin, "/api/v1/technology/projects/lgpl-lib", new { stage = "technical_proposal" });
        var inspected = (await Post(admin, "/api/v1/technology/projects/lgpl-lib/inspect")).Json;
        inspected["licence"]!["outcome"]!.GetValue<string>().Should().Be("review");
        inspected["securityStatus"]!.GetValue<string>().Should().Be("recent_high");
        inspected["advisories"]!.AsArray().Should().ContainSingle();
        Blockers(inspected).Should().HaveCount(2);

        var fixedUp = await Patch(admin, "/api/v1/technology/projects/lgpl-lib", new
        {
            licenceNotes = "Dynamically linked, unmodified: LGPL allows this in a closed product.",
            decisionNotes = "We pin 2.4.1, released after the fix for GHSA-1234-5678-90ab."
        });
        Blockers(fixedUp.Json).Should().BeEmpty();

        (await Post(admin, "/api/v1/technology/projects/missing-one/inspect")).Status.Should().Be(HttpStatusCode.NotFound);
        await Create(admin, "gitlab-thing", "MIT", "tool", "https://gitlab.com/example/thing");
        (await Post(admin, "/api/v1/technology/projects/gitlab-thing/inspect")).Status.Should().Be(HttpStatusCode.BadRequest);
        await Create(admin, "gone-repo", "MIT", "tool", "https://github.com/example/gone-repo");
        (await Post(admin, "/api/v1/technology/projects/gone-repo/inspect")).Status.Should().Be(HttpStatusCode.BadGateway);
        (await Post(admin, "/api/v1/technology/projects", new { key = "bad-url", name = "Bad", purpose = "Bad address", repositoryUrl = "javascript:alert(1)" }))
            .Status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task The_policy_and_list_tell_what_each_licence_allows()
    {
        var admin = await As("admin@diraco.com");
        var catalog = (await Get(admin, "/api/v1/technology/catalog")).Json;
        catalog["stages"]!.AsArray().Select(s => s!.GetValue<string>()).Should().StartWith(new[] { "research", "licence_review" });
        catalog["licenceClasses"]!.AsArray().Should().HaveCount(7);

        var check = (await Get(admin, "/api/v1/technology/licence-check?expression=" + Uri.EscapeDataString("SSPL-1.0"))).Json;
        check["class"]!.GetValue<string>().Should().Be("source-available");
        check["outcomes"]!["library"]!.GetValue<string>().Should().Be("forbidden");
        check["outcomes"]!["reference"]!.GetValue<string>().Should().Be("allowed");

        var access = (await Get(admin, "/api/v1/technology/access")).Json;
        foreach (var flag in new[] { "canRead", "canCreate", "canUpdate", "canDelete", "canSubmit", "canReadSbom", "canImportSbom" })
            access[flag]!.GetValue<bool>().Should().BeTrue(flag);
        var listener = await As("listener@diraco.com");
        var none = (await Get(listener, "/api/v1/technology/access")).Json;
        none["canRead"]!.GetValue<bool>().Should().BeFalse("a listener has no platform role");
        none["canImportSbom"]!.GetValue<bool>().Should().BeFalse();
        (await Get(listener, "/api/v1/technology/projects")).Status.Should().Be(HttpStatusCode.Forbidden);

        await Create(admin, "list-mit", "MIT", "library");
        await Create(admin, "list-busl", "BUSL-1.1", "service");
        var list = (await Get(admin, "/api/v1/technology/projects?licenceClass=source-available")).Json;
        list["items"]!.AsArray().Select(i => i!["key"]!.GetValue<string>()).Should().Contain("list-busl").And.NotContain("list-mit");
        list["canCreate"]!.GetValue<bool>().Should().BeTrue();
        list["canSubmit"]!.GetValue<bool>().Should().BeTrue();
        (await Get(admin, "/api/v1/technology/projects?q=list-mit")).Json["items"]!.AsArray().Should().ContainSingle();

        (await Delete(admin, "/api/v1/technology/projects/list-mit")).Status.Should().Be(HttpStatusCode.NoContent);
        (await Get(admin, "/api/v1/technology/projects/list-mit")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Post(admin, "/api/v1/technology/projects", new { key = "list-mit", name = "Again", purpose = "Key stays taken" }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "a removed project's identifier isn't reused, so its history stays unambiguous");
    }

    private static JsonObject Sbom(params (string Name, string Purl, string? Licence, string? Scope)[] components) => new()
    {
        ["bomFormat"] = "CycloneDX",
        ["specVersion"] = "1.6",
        ["metadata"] = new JsonObject
        {
            ["timestamp"] = "2026-12-10T08:00:00Z",
            ["component"] = new JsonObject { ["name"] = "arabicdiraco" },
            ["properties"] = new JsonArray(new JsonObject { ["name"] = "diraco:commit", ["value"] = "6fa357be" })
        },
        ["components"] = new JsonArray(components.Select(c =>
        {
            var o = new JsonObject { ["type"] = "library", ["name"] = c.Name, ["version"] = "1.0.0", ["purl"] = c.Purl };
            if (c.Licence is not null) o["licenses"] = new JsonArray(new JsonObject { ["license"] = new JsonObject { ["id"] = c.Licence } });
            if (c.Scope is not null) o["scope"] = c.Scope;
            return (JsonNode)o;
        }).ToArray())
    };

    [Fact]
    public async Task Sboms_are_imported_and_every_component_is_checked_against_the_policy()
    {
        var admin = await As("admin@diraco.com");
        var editor = await As("editor@diraco.com");
        var bom = Sbom(("svelte", "pkg:npm/svelte@1.0.0", "MIT", null), ("Npgsql", "pkg:nuget/Npgsql@1.0.0", "PostgreSQL", null),
            ("gpl-lib", "pkg:npm/gpl-lib@1.0.0", "GPL-3.0-only", null), ("gpl-build", "pkg:npm/gpl-build@1.0.0", "GPL-3.0-only", "excluded"),
            ("mystery", "pkg:pypi/mystery@1.0.0", null, null), ("agpl-lib", "pkg:npm/agpl-lib@1.0.0", "AGPL-3.0-only", null));

        (await Post(editor, "/api/v1/technology/sboms", bom)).Status.Should().Be(HttpStatusCode.Forbidden);
        var imported = await Post(admin, "/api/v1/technology/sboms?name=web%20build", bom);
        imported.Status.Should().Be(HttpStatusCode.Created, imported.Body?.ToJsonString());
        imported.Json["componentCount"]!.GetValue<int>().Should().Be(6);
        imported.Json["allowedCount"]!.GetValue<int>().Should().Be(3);
        imported.Json["forbiddenCount"]!.GetValue<int>().Should().Be(2);
        imported.Json["reviewCount"]!.GetValue<int>().Should().Be(1);
        imported.Json["commit"]!.GetValue<string>().Should().Be("6fa357be");
        imported.Json["name"]!.GetValue<string>().Should().Be("web build");

        var id = imported.Json["id"]!.GetValue<string>();
        var detail = (await Get(admin, $"/api/v1/technology/sboms/{id}?outcome=forbidden")).Json;
        detail["total"]!.GetValue<int>().Should().Be(2);
        detail["components"]!.AsArray().Select(c => c!["name"]!.GetValue<string>()).Should().BeEquivalentTo("gpl-lib", "agpl-lib");
        var all = (await Get(admin, $"/api/v1/technology/sboms/{id}")).Json;
        all["components"]![0]!["outcome"]!.GetValue<string>().Should().Be("forbidden", "problems come first");
        all["byEcosystem"]!["npm"]!.GetValue<int>().Should().Be(4);
        (await Get(admin, "/api/v1/technology/sboms")).Json.AsArray().Should().Contain(s => s!["id"]!.GetValue<string>() == id);

        (await Post(admin, "/api/v1/technology/sboms", new { bomFormat = "SPDX" })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Post(admin, "/api/v1/technology/sboms", Sbom())).Status.Should().Be(HttpStatusCode.BadRequest, "an empty SBOM says nothing");
        (await Audit(admin, "action=technology.sbom.import")).Should().NotBeEmpty();
    }

    [Fact]
    public async Task Decisions_and_sboms_are_a_permanent_record_in_the_database()
    {
        var admin = await As("admin@diraco.com");
        var project = await Create(admin, "guarded-proj", "MIT", "library");
        var bom = await Post(admin, "/api/v1/technology/sboms", Sbom(("svelte", "pkg:npm/svelte@1.0.0", "MIT", null)));

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
        if (!db.Database.IsNpgsql()) return; // The guard triggers exist only on PostgreSQL.

        var projectId = Guid.Parse(project["id"]!.GetValue<string>());
        var snapshotId = Guid.Parse(bom.Json["id"]!.GetValue<string>());
        async Task Refused(string sql, Guid id)
        {
            var act = () => db.Database.ExecuteSqlRawAsync(sql, id);
            (await act.Should().ThrowAsync<Exception>()).Which.ToString().Should().ContainEquivalentOf("permanent record", sql);
        }
        await Refused("UPDATE \"TechnologyDecisions\" SET \"Note\" = 'rewritten' WHERE \"ProjectId\" = {0}", projectId);
        await Refused("DELETE FROM \"TechnologyDecisions\" WHERE \"ProjectId\" = {0}", projectId);
        await Refused("UPDATE \"SbomComponents\" SET \"Outcome\" = 'allowed' WHERE \"SnapshotId\" = {0}", snapshotId);
        await Refused("DELETE FROM \"SbomSnapshots\" WHERE \"Id\" = {0}", snapshotId);
        (await db.TechnologyDecisions.CountAsync(d => d.ProjectId == projectId)).Should().Be(1);
    }
}
