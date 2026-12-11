using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Domain.Enums;
using ArabicDiraco.Infrastructure.Persistence;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

/// <summary>Shared helpers for the platform governance tests: signing in and calling the API.</summary>
public abstract class PlatformApiTestBase : IClassFixture<CustomWebApplicationFactory>
{
    protected const string SeedPassword = "ArabicDiracoPlatform2025!";
    protected readonly CustomWebApplicationFactory Factory;

    protected PlatformApiTestBase(CustomWebApplicationFactory factory) => Factory = factory;

    protected sealed record Reply(HttpStatusCode Status, JsonNode? Body, HttpResponseMessage Response)
    {
        public JsonNode Json => Body ?? throw new InvalidOperationException("Empty response body.");
        public string? ErrorCode => Body?["error"]?["code"]?.GetValue<string>();
    }

    protected async Task<HttpClient> As(string email)
    {
        var client = Factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, SeedPassword));
        res.StatusCode.Should().Be(HttpStatusCode.OK, $"{email} should be able to sign in");
        var auth = await res.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    protected static async Task<Reply> Send(HttpClient client, HttpMethod method, string url, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (body is not null)
        {
            var json = body is JsonNode node ? node.ToJsonString() : System.Text.Json.JsonSerializer.Serialize(body, CmsJson.Options);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }
        var res = await client.SendAsync(request);
        var text = await res.Content.ReadAsStringAsync();
        JsonNode? parsed = null;
        if (!string.IsNullOrWhiteSpace(text) && res.Content.Headers.ContentType?.MediaType?.Contains("json") == true) parsed = JsonNode.Parse(text);
        return new Reply(res.StatusCode, parsed, res);
    }

    protected static Task<Reply> Get(HttpClient c, string url) => Send(c, HttpMethod.Get, url);
    protected static Task<Reply> Post(HttpClient c, string url, object? body = null) => Send(c, HttpMethod.Post, url, body ?? new { });
    protected static Task<Reply> Put(HttpClient c, string url, object body) => Send(c, HttpMethod.Put, url, body);
    protected static Task<Reply> Delete(HttpClient c, string url) => Send(c, HttpMethod.Delete, url);

    /// <summary>A small collection of notes, with one record.</summary>
    protected static async Task<(string Slug, string RecordId)> CreateNotes(HttpClient admin, string suffix)
    {
        var slug = $"notes-{suffix}";
        var c = await Post(admin, "/api/v1/cms/collections", new
        {
            slug,
            name = "Note",
            pluralName = "Notes",
            fields = new object[]
            {
                new { name = "title", label = "Title", type = "text", required = true },
                new { name = "price", label = "Price", type = "number" }
            },
            settings = new { titleField = "title" }
        });
        c.Status.Should().Be(HttpStatusCode.Created, c.Body?.ToJsonString());
        var r = await Post(admin, $"/api/v1/cms/collections/{slug}/records", new { data = new { title = "First note", price = 10 } });
        r.Status.Should().Be(HttpStatusCode.Created, r.Body?.ToJsonString());
        return (slug, r.Json["id"]!.GetValue<string>());
    }

    protected async Task<string> UserId(HttpClient admin, string email)
    {
        var users = (await Get(admin, $"/api/v1/cms/access/users?q={Uri.EscapeDataString(email)}")).Json.AsArray();
        return users.Single()!["userId"]!.GetValue<string>();
    }

    protected static async Task<JsonArray> Audit(HttpClient admin, string query)
    {
        var page = await Get(admin, $"/api/v1/cms/audit?{query}");
        page.Status.Should().Be(HttpStatusCode.OK, page.Body?.ToJsonString());
        return page.Json["items"]!.AsArray();
    }
}

/// <summary>
/// Phase 1 of the platform over HTTP: approval rules and requests, temporary roles, delegated access, and the
/// searchable, exportable audit trail with refused access recorded.
/// </summary>
public class PlatformGovernanceIntegrationTests : PlatformApiTestBase
{
    public PlatformGovernanceIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task Deleting_behind_an_approval_rule_waits_for_someone_else_and_runs_with_the_approval_recorded()
    {
        var admin = await As("superadmin@diraco.com");
        var (notes, recordId) = await CreateNotes(admin, "approval");

        var role = await Post(admin, "/api/v1/cms/roles", new
        {
            name = $"Careful editor {notes}",
            permissions = new
            {
                rules = new object[]
                {
                    new { resource = $"collection:{notes}", actions = new[] { "read", "update", "delete" }, requireApproval = new[] { "delete" } }
                }
            }
        });
        role.Status.Should().Be(HttpStatusCode.Created, role.Body?.ToJsonString());
        var listenerId = await UserId(admin, "listener@diraco.com");
        (await Put(admin, $"/api/v1/cms/access/users/{listenerId}", new { roles = new[] { role.Json["key"]!.GetValue<string>() } }))
            .Status.Should().Be(HttpStatusCode.OK);

        var listener = await As("listener@diraco.com");
        var record = await Get(listener, $"/api/v1/cms/collections/{notes}/records/{recordId}");
        record.Json["access"]!["needsApproval"]!.AsArray().Select(a => a!.GetValue<string>()).Should().Contain("delete");
        record.Json["access"]!["canDelete"]!.GetValue<bool>().Should().BeFalse("deleting needs approval first");
        record.Json["access"]!["canUpdate"]!.GetValue<bool>().Should().BeTrue();
        (await Get(listener, $"/api/v1/cms/access/check?resource=collection:{notes}&action=delete")).Json["requiresApproval"]!.GetValue<bool>().Should().BeTrue();

        // Deleting directly is refused with a code the admin uses to offer a request instead.
        var direct = await Delete(listener, $"/api/v1/cms/collections/{notes}/records/{recordId}");
        direct.Status.Should().Be(HttpStatusCode.Forbidden);
        direct.ErrorCode.Should().Be("APPROVAL_REQUIRED");

        var ask = new { operation = "cms.record.delete", input = new { collection = notes, id = recordId }, reason = "Duplicate note" };
        var request = await Post(listener, "/api/v1/cms/approvals", ask);
        request.Status.Should().Be(HttpStatusCode.Created, request.Body?.ToJsonString());
        request.Json["status"]!.GetValue<string>().Should().Be("pending");
        request.Json["title"]!.GetValue<string>().Should().Contain("First note");
        request.Json["canDecide"]!.GetValue<bool>().Should().BeFalse();
        var requestId = request.Json["id"]!.GetValue<string>();

        (await Post(listener, "/api/v1/cms/approvals", ask)).ErrorCode.Should().Be("ALREADY_REQUESTED");

        // Nobody approves their own request, and the attempt is recorded.
        (await Post(listener, $"/api/v1/cms/approvals/{requestId}/approve")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Get(admin, "/api/v1/cms/approvals/count")).Json["inbox"]!.GetValue<int>().Should().BeGreaterThan(0);
        (await Get(admin, "/api/v1/cms/approvals?scope=inbox")).Json.AsArray().Select(a => a!["id"]!.GetValue<string>()).Should().Contain(requestId);

        var approved = await Post(admin, $"/api/v1/cms/approvals/{requestId}/approve", new { note = "Fine" });
        approved.Status.Should().Be(HttpStatusCode.OK, approved.Body?.ToJsonString());
        approved.Json["status"]!.GetValue<string>().Should().Be("executed", approved.Json["error"]?.ToJsonString());
        (await Get(admin, $"/api/v1/cms/collections/{notes}/records/{recordId}")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Post(admin, $"/api/v1/cms/approvals/{requestId}/approve")).Status.Should().Be(HttpStatusCode.Conflict);

        // The trail ties the request, the decision and the delete together.
        var trail = await Audit(admin, $"approvalId={requestId}&pageSize=50");
        var actions = trail.Select(i => i!["action"]!.GetValue<string>()).ToList();
        actions.Should().Contain(new[] { "approval.request", "approval.approve", "approval.execute" });
        actions.Should().Contain(a => a.StartsWith("cms.record.delete"));
        var deleteRow = trail.First(i => i!["action"]!.GetValue<string>().StartsWith("cms.record.delete"))!;
        deleteRow["userId"]!.GetValue<string>().Should().Be(listenerId, "the operation runs as the person who asked for it");

        var selfDecision = await Audit(admin, $"action=approval.self_decision&userId={listenerId}");
        selfDecision.Should().NotBeEmpty();
        selfDecision[0]!["outcome"]!.GetValue<string>().Should().Be("denied");
    }

    [Fact]
    public async Task Temporary_roles_from_a_request_or_given_with_an_end_date_lapse_by_themselves()
    {
        var admin = await As("superadmin@diraco.com");
        var (notes, _) = await CreateNotes(admin, "temporary");
        var creator = await As("creator@diraco.com");
        (await Get(creator, $"/api/v1/cms/collections/{notes}/records")).Status.Should().Be(HttpStatusCode.Forbidden);

        (await Post(creator, "/api/v1/cms/approvals", new { operation = "security.role.request", input = new { role = "viewer", days = 7 } }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "access requests need a reason");
        (await Post(creator, "/api/v1/cms/approvals", new { operation = "security.role.request", input = new { role = "super-admin", days = 7 }, reason = "x" }))
            .Status.Should().NotBe(HttpStatusCode.Created);

        var request = await Post(creator, "/api/v1/cms/approvals",
            new { operation = "security.role.request", input = new { role = "viewer", days = 7 }, reason = "Checking the notes this week" });
        request.Status.Should().Be(HttpStatusCode.Created, request.Body?.ToJsonString());
        request.Json["kind"]!.GetValue<string>().Should().Be("access");
        var approved = await Post(admin, $"/api/v1/cms/approvals/{request.Json["id"]}/approve");
        approved.Json["status"]!.GetValue<string>().Should().Be("executed", approved.Json["error"]?.ToJsonString());

        (await Get(await As("creator@diraco.com"), $"/api/v1/cms/collections/{notes}/records")).Status.Should().Be(HttpStatusCode.OK);
        var creatorId = await UserId(admin, "creator@diraco.com");
        var access = (await Get(admin, $"/api/v1/cms/access/users?q=creator@diraco.com")).Json.AsArray().Single()!;
        var assignment = access["assignments"]!.AsArray().Single(a => a!["role"]!.GetValue<string>() == "viewer")!;
        assignment["expiresAtUtc"]!.GetValue<DateTime>().Should().BeCloseTo(DateTime.UtcNow.AddDays(7), TimeSpan.FromMinutes(5));
        assignment["approvalId"]!.GetValue<string>().Should().Be(request.Json["id"]!.GetValue<string>());

        // Once the end date passes, the role stops counting without anyone removing it.
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
            var id = Guid.Parse(creatorId);
            foreach (var r in await db.CmsUserRoles.Where(r => r.UserId == id).ToListAsync()) r.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }
        (await Get(await As("creator@diraco.com"), $"/api/v1/cms/collections/{notes}/records")).Status.Should().Be(HttpStatusCode.Forbidden);

        // An administrator can also give a role with an end date, but never a temporary super administrator.
        var until = DateTime.UtcNow.AddDays(2);
        var given = await Put(admin, $"/api/v1/cms/access/users/{creatorId}",
            new { roles = new[] { "viewer" }, expiresAt = new Dictionary<string, DateTime?> { ["viewer"] = until }, reason = "Review" });
        given.Status.Should().Be(HttpStatusCode.OK, given.Body?.ToJsonString());
        (await Get(await As("creator@diraco.com"), $"/api/v1/cms/collections/{notes}/records")).Status.Should().Be(HttpStatusCode.OK);
        (await Put(admin, $"/api/v1/cms/access/users/{creatorId}",
            new { roles = new[] { "super-admin" }, expiresAt = new Dictionary<string, DateTime?> { ["super-admin"] = until } }))
            .Status.Should().Be(HttpStatusCode.BadRequest);

        var trail = await Audit(admin, $"entityId={creatorId}&action=cms.user.roles");
        trail.Should().NotBeEmpty();
        var detail = await Get(admin, $"/api/v1/cms/audit/{trail[0]!["id"]}");
        detail.Json["changes"]!.AsArray().Should().NotBeEmpty("role changes record what was there before and after");
    }

    [Fact]
    public async Task Delegated_access_is_limited_to_what_the_delegator_holds_and_ends_when_revoked_or_the_delegator_leaves()
    {
        var admin = await As("superadmin@diraco.com");
        var (notes, _) = await CreateNotes(admin, "delegation");
        var listenerId = await UserId(admin, "listener@diraco.com");
        var editorId = await UserId(admin, "editor@diraco.com");

        // Editors can't lend access by default; a role allowing it is added next to their editor role.
        (await Post(await As("editor@diraco.com"), "/api/v1/cms/delegations",
            new { userId = listenerId, rules = new[] { new { resource = $"collection:{notes}", actions = new[] { "read" } } }, expiresAt = DateTime.UtcNow.AddDays(1), reason = "x" }))
            .Status.Should().Be(HttpStatusCode.Forbidden);
        var lender = await Post(admin, "/api/v1/cms/roles", new
        {
            name = "Can delegate",
            permissions = new { rules = new object[] { new { resource = "security.delegations", actions = new[] { "create" } } } }
        });
        lender.Status.Should().Be(HttpStatusCode.Created, lender.Body?.ToJsonString());
        (await Put(admin, $"/api/v1/cms/access/users/{editorId}", new { roles = new[] { "editor", lender.Json["key"]!.GetValue<string>() } }))
            .Status.Should().Be(HttpStatusCode.OK);
        var editor = await As("editor@diraco.com");
        var until = DateTime.UtcNow.AddDays(3);

        // Things nobody may lend.
        (await Post(editor, "/api/v1/cms/delegations", new { userId = listenerId, rules = new[] { new { resource = "*", actions = new[] { "read" } } }, expiresAt = until, reason = "x" }))
            .Status.Should().BeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.Forbidden);
        (await Post(editor, "/api/v1/cms/delegations", new { userId = listenerId, rules = new[] { new { resource = "security.roles", actions = new[] { "read" } } }, expiresAt = until, reason = "x" }))
            .Status.Should().BeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.Forbidden);
        (await Post(editor, "/api/v1/cms/delegations", new { userId = editorId, rules = new[] { new { resource = $"collection:{notes}", actions = new[] { "read" } } }, expiresAt = until, reason = "x" }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "nobody delegates to themselves");
        (await Post(editor, "/api/v1/cms/delegations", new { userId = listenerId, rules = new[] { new { resource = $"collection:{notes}", actions = new[] { "manage" } } }, expiresAt = until, reason = "x" }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "an editor can't manage collections, so can't lend that");
        (await Post(editor, "/api/v1/cms/delegations", new { userId = listenerId, rules = new[] { new { resource = $"collection:{notes}", actions = new[] { "read" } } }, expiresAt = DateTime.UtcNow.AddDays(200), reason = "x" }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "delegations are short-lived");

        var listener = await As("listener@diraco.com");
        (await Get(listener, $"/api/v1/cms/collections/{notes}/records")).Status.Should().Be(HttpStatusCode.Forbidden);
        var lent = await Post(editor, "/api/v1/cms/delegations",
            new { userId = listenerId, rules = new[] { new { resource = $"collection:{notes}", actions = new[] { "read" } } }, expiresAt = until, reason = "Holiday cover" });
        lent.Status.Should().Be(HttpStatusCode.Created, lent.Body?.ToJsonString());
        lent.Json["status"]!.GetValue<string>().Should().Be("active");
        (await Get(listener, $"/api/v1/cms/collections/{notes}/records")).Status.Should().Be(HttpStatusCode.OK);
        (await Get(listener, "/api/v1/cms/delegations")).Json.AsArray().Should().Contain(d => d!["id"]!.GetValue<string>() == lent.Json["id"]!.GetValue<string>());

        // When the delegator's account stops being active, what they lent stops too.
        await SetStatus(editorId, UserStatus.Suspended);
        (await Get(listener, $"/api/v1/cms/collections/{notes}/records")).Status.Should().Be(HttpStatusCode.Forbidden);
        await SetStatus(editorId, UserStatus.Active);
        (await Get(listener, $"/api/v1/cms/collections/{notes}/records")).Status.Should().Be(HttpStatusCode.OK);

        // Only the delegator or a security manager revokes it.
        (await Post(listener, $"/api/v1/cms/delegations/{lent.Json["id"]}/revoke")).Status.Should().Be(HttpStatusCode.Forbidden);
        var revoked = await Post(editor, $"/api/v1/cms/delegations/{lent.Json["id"]}/revoke");
        revoked.Json["status"]!.GetValue<string>().Should().Be("revoked");
        (await Get(listener, $"/api/v1/cms/collections/{notes}/records")).Status.Should().Be(HttpStatusCode.Forbidden);

        var trail = await Audit(admin, $"action=security.delegation&userId={editorId}");
        trail.Select(i => i!["action"]!.GetValue<string>()).Should().Contain(new[] { "security.delegation.create", "security.delegation.revoke" });
    }

    private async Task SetStatus(string userId, UserStatus status)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
        var id = Guid.Parse(userId);
        var user = await db.Users.FirstAsync(u => u.Id == id);
        user.Status = status;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task The_audit_trail_shows_changes_and_refused_access_exports_safely_and_its_chain_verifies()
    {
        var admin = await As("superadmin@diraco.com");
        var (notes, recordId) = await CreateNotes(admin, "audit");
        (await Put(admin, $"/api/v1/cms/collections/{notes}/records/{recordId}", new { data = new { title = "=HYPERLINK(\"x\")", price = 12 } }))
            .Status.Should().Be(HttpStatusCode.OK);

        var updates = await Audit(admin, $"action=cms.record.save&entityId={recordId}");
        updates.Should().NotBeEmpty();
        updates[0]!["actorType"]!.GetValue<string>().Should().Be("user");
        var detail = await Get(admin, $"/api/v1/cms/audit/{updates[0]!["id"]}");
        detail.Json["changes"]!.AsArray().Select(c => c!["path"]!.GetValue<string>()).Should().Contain(p => p.Contains("price"));

        // Refused access is recorded, whether the platform engine or an older role policy refused it.
        var listener = await As("listener@diraco.com");
        var listenerId = await UserId(admin, "listener@diraco.com");
        (await Get(listener, "/api/v1/cms/roles")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Get(listener, "/api/v1/admin/audit-logs")).Status.Should().Be(HttpStatusCode.Forbidden);
        var denied = await Audit(admin, $"action=security.access_denied&userId={listenerId}");
        denied.Select(i => i!["entityId"]!.GetValue<string>()).Should().Contain("security.roles").And.Contain(e => e.StartsWith("endpoint:/api/v1/admin/audit-logs"));
        denied.Should().OnlyContain(i => i!["outcome"]!.GetValue<string>() == "denied");

        // Only auditors read or export the trail.
        (await Get(listener, "/api/v1/cms/audit")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Get(listener, "/api/v1/cms/audit/export?format=csv")).Status.Should().Be(HttpStatusCode.Forbidden);

        var export = await Get(admin, $"/api/v1/cms/audit/export?format=csv&entityId={recordId}");
        export.Status.Should().Be(HttpStatusCode.OK);
        export.Response.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");
        var csv = await export.Response.Content.ReadAsStringAsync();
        csv.Split('\n')[0].Should().Contain("action").And.Contain("hash");
        csv.Should().NotContain(",=HYPERLINK", "cells that start like a formula are neutralised for spreadsheets");
        var json = await Get(admin, $"/api/v1/cms/audit/export?format=json&entityId={recordId}");
        json.Response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        (await Audit(admin, "action=audit.export")).Should().NotBeEmpty();

        var verify = await Post(admin, "/api/v1/cms/audit/chain/verify");
        verify.Status.Should().Be(HttpStatusCode.OK, verify.Body?.ToJsonString());
        verify.Json["check"]!["intact"]!.GetValue<bool>().Should().BeTrue(verify.Json.ToJsonString());
        verify.Json["check"]!["checked"]!.GetValue<long>().Should().BeGreaterThan(0);
        verify.Json["status"]!["unsealedCount"]!.GetValue<long>().Should().Be(0);
    }
}

/// <summary>On PostgreSQL the database itself refuses changes to audit records, and a bypass is caught by the chain.</summary>
public class AuditTamperEvidenceIntegrationTests : PlatformApiTestBase
{
    public AuditTamperEvidenceIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task The_database_refuses_edits_and_deletes_of_audit_records_and_a_bypass_is_detected()
    {
        var admin = await As("superadmin@diraco.com");
        await CreateNotes(admin, "tamper");
        (await Post(admin, "/api/v1/cms/audit/chain/verify")).Json["check"]!["intact"]!.GetValue<bool>().Should().BeTrue();

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
        var status = (await Get(admin, "/api/v1/cms/audit/chain")).Json;
        if (!db.Database.IsNpgsql())
        {
            status["databaseGuard"]!.GetValue<bool>().Should().BeFalse("only PostgreSQL has the guard triggers");
            return;
        }
        status["databaseGuard"]!.GetValue<bool>().Should().BeTrue();

        var target = await db.AuditLogs.AsNoTracking().Where(a => a.Action.StartsWith("cms.collection")).OrderBy(a => a.TimestampUtc).FirstAsync();
        var edit = () => db.Database.ExecuteSqlRawAsync("UPDATE \"AuditLogs\" SET \"Action\" = 'hidden' WHERE \"Id\" = {0}", target.Id);
        (await edit.Should().ThrowAsync<Exception>()).Which.ToString().Should().Contain("append-only");
        var remove = () => db.Database.ExecuteSqlRawAsync("DELETE FROM \"AuditLogs\" WHERE \"Id\" = {0}", target.Id);
        await remove.Should().ThrowAsync<Exception>();
        var unchain = () => db.Database.ExecuteSqlRawAsync("DELETE FROM \"AuditChainEntries\"");
        await unchain.Should().ThrowAsync<Exception>();

        // Personal details may be erased (for example on a privacy request) without breaking the chain.
        await db.Database.ExecuteSqlRawAsync("UPDATE \"AuditLogs\" SET \"UserEmail\" = NULL, \"IpAddress\" = NULL, \"UserAgent\" = NULL WHERE \"Id\" = {0}", target.Id);
        (await Post(admin, "/api/v1/cms/audit/chain/verify")).Json["check"]!["intact"]!.GetValue<bool>().Should().BeTrue();

        // Someone with full database rights switches the guard off and edits a record: the chain shows where.
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"AuditLogs\" DISABLE TRIGGER \"TR_AuditLogs_guard\"");
        await db.Database.ExecuteSqlRawAsync("UPDATE \"AuditLogs\" SET \"Action\" = 'hidden' WHERE \"Id\" = {0}", target.Id);
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"AuditLogs\" ENABLE TRIGGER \"TR_AuditLogs_guard\"");

        var verify = await Post(admin, "/api/v1/cms/audit/chain/verify");
        verify.Json["check"]!["intact"]!.GetValue<bool>().Should().BeFalse();
        verify.Json["check"]!["brokenAuditLogId"]!.GetValue<string>().Should().Be(target.Id.ToString());
        (await Audit(admin, "action=audit.verify&outcome=failed")).Should().NotBeEmpty();
    }
}
