using System.Net;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Infrastructure.Persistence;
using Xunit;
using static ArabicDiraco.IntegrationTests.EnterpriseIntegrationTests;

namespace ArabicDiraco.IntegrationTests;

/// <summary>
/// DIRACO 3.0 §2 over HTTP: shareholdings with history and their rules, who sees which company, resolutions recorded
/// only through a second person's approval, the governance calendar and the database guard on adopted resolutions.
/// </summary>
public class CorporateIntegrationTests : PlatformApiTestBase
{
    public CorporateIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    private static async Task<JsonNode> Party(HttpClient client, string kind, string name, string? registration = null)
    {
        var r = await Post(client, "/api/v1/corporate/parties", new { kind, name, countryCode = "ae", registrationNumber = registration });
        r.Status.Should().Be(HttpStatusCode.Created, r.Body?.ToJsonString());
        return r.Json;
    }

    private static async Task<JsonNode> Holding(HttpClient client, string held, object body)
    {
        var r = await Post(client, $"/api/v1/corporate/entities/{held}/ownership", body);
        r.Status.Should().Be(HttpStatusCode.Created, r.Body?.ToJsonString());
        return r.Json;
    }

    private async Task<string> GiveEditorRole(HttpClient admin, string name, params object[] rules)
    {
        var role = await Post(admin, "/api/v1/cms/roles", new { name, permissions = new { rules } });
        role.Status.Should().Be(HttpStatusCode.Created, role.Body?.ToJsonString());
        var editorId = await UserId(admin, "editor@diraco.com");
        (await Put(admin, $"/api/v1/cms/access/users/{editorId}", new { roles = new[] { role.Json["key"]!.GetValue<string>() } })).Status.Should().Be(HttpStatusCode.OK);
        return editorId;
    }

    private static async Task<List<string>> AuditActions(HttpClient admin) =>
        (await Get(admin, "/api/v1/cms/audit?pageSize=200")).Json["items"]!.AsArray().Select(i => i!["action"]!.GetValue<string>()).ToList();

    [Fact]
    public async Task Shareholdings_stay_at_most_100_percent_never_circle_and_keep_their_history()
    {
        var admin = await As("superadmin@diraco.com");
        await CreateEntity(admin, "co-hold");
        await CreateEntity(admin, "co-ins");
        await CreateEntity(admin, "co-auto");

        var person = await Post(admin, "/api/v1/corporate/parties", new { kind = "person", name = "Sara Investor", registrationNumber = "123" });
        person.Status.Should().Be(HttpStatusCode.BadRequest, "a person has no company registration number");
        var investor = await Party(admin, "person", "Sara Investor");
        var partner = await Party(admin, "organization", "Gulf Partners LLC", "CN-55");
        partner["countryCode"]!.GetValue<string>().Should().Be("AE");

        var main = await Holding(admin, "co-ins", new { ownerEntity = "co-hold", sharesPercent = 80, votingPercent = 80, effectiveFrom = "2026-01-01", evidenceReference = "Share register p.1" });
        var minority = await Holding(admin, "co-ins", new { ownerPartyId = Id(partner), sharesPercent = 20, effectiveFrom = "2026-01-01" });
        await Holding(admin, "co-auto", new { ownerEntity = "co-hold", sharesPercent = 100, effectiveFrom = "2026-01-01" });

        var tooMuch = await Post(admin, "/api/v1/corporate/entities/co-ins/ownership", new { ownerPartyId = Id(investor), sharesPercent = 0.5m, effectiveFrom = "2026-03-01" });
        tooMuch.Status.Should().Be(HttpStatusCode.BadRequest);
        tooMuch.Json["error"]!["details"]!["sharesPercent"]!.GetValue<string>().Should().Contain("100");
        var circle = await Post(admin, "/api/v1/corporate/entities/co-hold/ownership", new { ownerEntity = "co-auto", sharesPercent = 10, effectiveFrom = "2026-03-01" });
        circle.Status.Should().Be(HttpStatusCode.BadRequest);
        circle.Json["error"]!["details"]!["ownerEntity"].Should().NotBeNull();
        (await Post(admin, "/api/v1/corporate/entities/co-ins/ownership", new { ownerEntity = "co-ins", sharesPercent = 1 })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Post(admin, "/api/v1/corporate/entities/co-ins/ownership", new { ownerEntity = "co-hold", ownerPartyId = Id(partner), sharesPercent = 1 }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "a holding has exactly one owner");
        (await Post(admin, "/api/v1/corporate/entities/co-ins/ownership", new { ownerPartyId = Id(investor), sharesPercent = 5.12345m }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "at most four decimals");
        (await Put(admin, $"/api/v1/corporate/entities/co-ins/ownership/{Id(main)}", new { ownerEntity = "co-auto" }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "the owner of a holding can't change");

        // The partner sells to the investor on 1 June: the old holding ends, the new one starts the same day.
        (await Post(admin, $"/api/v1/corporate/entities/co-ins/ownership/{Id(minority)}/end", new { endsOn = "2026-01-01" })).Status.Should().Be(HttpStatusCode.BadRequest);
        var ended = await Post(admin, $"/api/v1/corporate/entities/co-ins/ownership/{Id(minority)}/end", new { endsOn = "2026-06-01", evidenceReference = "SPA 2026-05" });
        ended.Status.Should().Be(HttpStatusCode.OK, ended.Body?.ToJsonString());
        (await Post(admin, $"/api/v1/corporate/entities/co-ins/ownership/{Id(minority)}/end", new { endsOn = "2026-07-01" })).ErrorCode.Should().Be("HOLDING_ENDED");
        (await Put(admin, $"/api/v1/corporate/entities/co-ins/ownership/{Id(minority)}", new { sharesPercent = 10 })).ErrorCode.Should().Be("HOLDING_ENDED");
        (await Post(admin, "/api/v1/corporate/entities/co-ins/ownership", new { ownerPartyId = Id(investor), sharesPercent = 20, effectiveFrom = "2026-05-01" }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "in May the partner still held its 20 %");
        await Holding(admin, "co-ins", new { ownerPartyId = Id(investor), sharesPercent = 20, effectiveFrom = "2026-06-01" });
        (await Put(admin, $"/api/v1/corporate/entities/co-ins/ownership/{Id(main)}", new { sharesPercent = 80.5m })).Status.Should().Be(HttpStatusCode.BadRequest);

        var record = (await Get(admin, "/api/v1/corporate/entities/co-ins")).Json;
        record["owners"]!.AsArray().Should().HaveCount(3);
        record["currentSharesPercent"]!.GetValue<decimal>().Should().Be(100m);
        record["owners"]!.AsArray().Single(o => o!["id"]!.GetValue<string>() == Id(minority))!["current"]!.GetValue<bool>().Should().BeFalse();
        record["profile"]!["structureVersion"]!.GetValue<int>().Should().BeGreaterThan(1);
        (await Get(admin, "/api/v1/corporate/entities/co-hold")).Json["holdings"]!.AsArray().Should().HaveCount(2);

        var structure = (await Get(admin, "/api/v1/corporate/structure?asOf=2026-07-01")).Json;
        var nodes = structure["nodes"]!.AsArray().ToDictionary(n => n!["entity"]!["key"]!.GetValue<string>(), n => n!);
        nodes["co-hold"]["isTopParent"]!.GetValue<bool>().Should().BeTrue();
        nodes["co-ins"]["isTopParent"]!.GetValue<bool>().Should().BeFalse();
        nodes["co-ins"]["ownedByVisibleEntitiesPercent"]!.GetValue<decimal>().Should().Be(80m);
        nodes["co-ins"]["ownedByPartiesPercent"]!.GetValue<decimal>().Should().Be(20m);
        nodes["co-ins"]["groupInterest"]!.AsArray().Single()!["percent"]!.GetValue<decimal>().Should().Be(80m);
        structure["edges"]!.AsArray().Where(e => e!["held"]!.GetValue<string>().StartsWith("co-")).Should().HaveCount(2);
        structure["edges"]!.AsArray().Single(e => e!["held"]!.GetValue<string>() == "co-ins")!["votingPercent"]!.GetValue<decimal>().Should().Be(80m);
        (await Get(admin, "/api/v1/corporate/structure?asOf=2025-12-31")).Json["edges"]!.AsArray()
            .Where(e => e!["held"]!.GetValue<string>().StartsWith("co-")).Should().BeEmpty("nothing was held yet");

        (await AuditActions(admin)).Should().Contain(new[] { "corporate.party.create", "corporate.ownership.add", "corporate.ownership.end" });
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
        var events = await db.OutboxMessages.AsNoTracking().Where(m => m.Type == "corporate.ownership.changed").ToListAsync();
        events.Select(m => JsonNode.Parse(m.Payload)!["change"]!.GetValue<string>()).Should().Contain(new[] { "added", "ended" });
        events.Should().OnlyContain(m => !m.Payload.Contains("Sara") && !m.Payload.Contains("Gulf"), "names are not sent in this event");
    }

    [Fact]
    public async Task People_who_may_read_one_company_see_only_that_company_and_percentages_of_hidden_owners()
    {
        var admin = await As("superadmin@diraco.com");
        await CreateEntity(admin, "vis-hold");
        await CreateEntity(admin, "vis-sub");
        var family = await Party(admin, "organization", "Founders Trust");
        await Holding(admin, "vis-sub", new { ownerEntity = "vis-hold", sharesPercent = 60, effectiveFrom = "2026-01-01" });
        await Holding(admin, "vis-sub", new { ownerPartyId = Id(family), sharesPercent = 40, effectiveFrom = "2026-01-01" });

        var editor = await As("editor@diraco.com");
        (await Get(editor, "/api/v1/corporate/structure")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Get(editor, "/api/v1/corporate/entities/vis-sub")).Status.Should().Be(HttpStatusCode.NotFound);

        var editorId = await GiveEditorRole(admin, "Subsidiary reader vis-sub",
            new { resource = "corporate:vis-sub", actions = new[] { "read" } });
        try
        {
            editor = await As("editor@diraco.com");
            var structure = (await Get(editor, "/api/v1/corporate/structure")).Json;
            structure["someEntitiesHidden"]!.GetValue<bool>().Should().BeTrue();
            var node = structure["nodes"]!.AsArray().Should().ContainSingle().Subject!;
            node["entity"]!["key"]!.GetValue<string>().Should().Be("vis-sub");
            node["ownedByHiddenEntitiesPercent"]!.GetValue<decimal>().Should().Be(60m);
            node["ownedByPartiesPercent"]!.GetValue<decimal>().Should().Be(40m);
            node["groupInterest"]!.AsArray().Should().BeEmpty("the parent is not visible to this reader");
            structure["edges"]!.AsArray().Should().BeEmpty();
            structure.ToJsonString().Should().NotContain("vis-hold");

            var record = (await Get(editor, "/api/v1/corporate/entities/vis-sub")).Json;
            var hidden = record["owners"]!.AsArray().Single(o => o!["sharesPercent"]!.GetValue<decimal>() == 60m)!;
            hidden["ownerHidden"]!.GetValue<bool>().Should().BeTrue();
            hidden["ownerEntity"].Should().BeNull();
            record["access"]!["canUpdate"]!.GetValue<bool>().Should().BeFalse();
            record.ToJsonString().Should().NotContain("vis-hold");

            (await Get(editor, "/api/v1/corporate/entities/vis-hold")).Status.Should().Be(HttpStatusCode.NotFound);
            (await Post(editor, "/api/v1/corporate/entities/vis-sub/ownership", new { ownerPartyId = Id(family), sharesPercent = 1 }))
                .Status.Should().Be(HttpStatusCode.Forbidden);
            (await Get(editor, "/api/v1/corporate/parties")).Status.Should().Be(HttpStatusCode.Forbidden);
            (await Post(editor, "/api/v1/corporate/entities/vis-sub/resolutions", new { title = "Dividend", text = "The board declares a dividend." }))
                .Status.Should().Be(HttpStatusCode.Forbidden);

            var registry = (await Get(editor, "/api/v1/cms/registry")).Json;
            registry["navigation"]!.AsArray().Select(n => n!["path"]!.GetValue<string>()).Should().Contain("/legal/structure");
            var corporate = registry["resources"]!.AsArray().Where(r => r!["key"]!.GetValue<string>().StartsWith("corporate:")).ToList();
            corporate.Where(r => r!["allowedActions"]!.AsArray().Count > 0).Select(r => r!["key"]!.GetValue<string>()).Should().Equal("corporate:vis-sub");
            corporate.Select(r => r!["key"]!.GetValue<string>()).Should().NotContain("corporate:vis-hold");
        }
        finally
        {
            (await Put(admin, $"/api/v1/cms/access/users/{editorId}", new { roles = Array.Empty<string>() })).Status.Should().Be(HttpStatusCode.OK);
        }
        (await Get(await As("editor@diraco.com"), "/api/v1/cms/registry")).Json["navigation"]!.AsArray()
            .Select(n => n!["path"]!.GetValue<string>()).Should().NotContain("/legal/structure");
    }

    [Fact]
    public async Task Officers_are_checked_and_shown_with_their_signing_authority()
    {
        var admin = await As("superadmin@diraco.com");
        await CreateEntity(admin, "off-hold");
        await CreateEntity(admin, "off-sub");
        var director = await Party(admin, "person", "Omar Director");
        var auditor = await Party(admin, "organization", "Audit Firm LLP", "AF-1");

        var bad = await Post(admin, "/api/v1/corporate/entities/off-sub/appointments", new { partyId = Id(auditor), role = "auditor", signingAuthority = "sole" });
        bad.Status.Should().Be(HttpStatusCode.BadRequest, "an auditor can't sign for the company");
        (await Post(admin, "/api/v1/corporate/entities/off-sub/appointments", new { partyId = Id(director), holderEntity = "off-hold", role = "director" }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "one holder");
        (await Post(admin, "/api/v1/corporate/entities/off-sub/appointments", new { partyId = Id(director), role = "king" })).Status.Should().Be(HttpStatusCode.BadRequest);

        var appointed = await Post(admin, "/api/v1/corporate/entities/off-sub/appointments", new
        {
            partyId = Id(director), role = "managing_director", signingAuthority = "sole", startsOn = "2026-01-01", responsibilities = "Day-to-day management"
        });
        appointed.Status.Should().Be(HttpStatusCode.Created, appointed.Body?.ToJsonString());
        var corporateDirector = await Post(admin, "/api/v1/corporate/entities/off-sub/appointments", new { holderEntity = "off-hold", role = "director", signingAuthority = "joint", startsOn = "2026-01-01" });
        corporateDirector.Status.Should().Be(HttpStatusCode.Created, corporateDirector.Body?.ToJsonString());
        await Post(admin, "/api/v1/corporate/entities/off-sub/appointments", new { partyId = Id(auditor), role = "auditor", startsOn = "2026-01-01" });

        var structure = (await Get(admin, "/api/v1/corporate/structure")).Json["nodes"]!.AsArray()
            .Single(n => n!["entity"]!["key"]!.GetValue<string>() == "off-sub")!;
        structure["directors"]!.GetValue<int>().Should().Be(2);

        var ended = await Post(admin, $"/api/v1/corporate/entities/off-sub/appointments/{Id(appointed.Json)}/end", new { endsOn = "2026-12-01" });
        ended.Status.Should().Be(HttpStatusCode.OK, ended.Body?.ToJsonString());
        ended.Json["endsOn"]!.GetValue<string>().Should().Be("2026-12-01");
        (await Put(admin, $"/api/v1/corporate/entities/off-sub/appointments/{Id(appointed.Json)}", new { signingAuthority = "joint" }))
            .Status.Should().Be(HttpStatusCode.Conflict);

        var record = (await Get(admin, "/api/v1/corporate/entities/off-sub")).Json["appointments"]!.AsArray();
        record.Should().HaveCount(3);
        record.Single(a => a!["role"]!.GetValue<string>() == "director")!["holderEntity"]!["key"]!.GetValue<string>().Should().Be("off-hold");

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
        var events = await db.OutboxMessages.AsNoTracking().Where(m => m.Type == "corporate.appointment.changed").ToListAsync();
        events.Should().HaveCountGreaterThanOrEqualTo(4);
        events.Should().OnlyContain(m => !m.Payload.Contains("Omar"));
        (await AuditActions(admin)).Should().Contain(new[] { "corporate.appointment.add", "corporate.appointment.end" });
    }

    [Fact]
    public async Task A_resolution_is_recorded_as_adopted_only_after_someone_else_approves_it_and_is_frozen_afterwards()
    {
        var super = await As("superadmin@diraco.com");
        var admin = await As("admin@diraco.com");
        await CreateEntity(super, "res-co");

        var draft = await Post(super, "/api/v1/corporate/entities/res-co/resolutions", new
        {
            body = "board", title = "Appoint the auditor", text = "The board appoints Audit Firm LLP as auditor for 2027.", meetingOn = "2026-12-10", effectiveOn = "2027-01-01"
        });
        draft.Status.Should().Be(HttpStatusCode.Created, draft.Body?.ToJsonString());
        draft.Json["status"]!.GetValue<string>().Should().Be("draft");
        draft.Json["number"].Should().BeNull();
        draft.Json["access"]!["canRequestAdoption"]!.GetValue<bool>().Should().BeTrue();
        var id = Id(draft.Json);
        // A draft without a request is not waiting, also when read back on its own or in the list.
        var fresh = (await Get(super, $"/api/v1/corporate/entities/res-co/resolutions/{id}")).Json;
        fresh["pendingApprovalId"].Should().BeNull();
        fresh["access"]!["canRequestAdoption"]!.GetValue<bool>().Should().BeTrue();
        fresh["access"]!["canEdit"]!.GetValue<bool>().Should().BeTrue();
        var listed = (await Get(super, "/api/v1/corporate/entities/res-co/resolutions")).Body!.AsArray().Single(r => r!["id"]!.GetValue<string>() == id)!;
        listed["pendingApprovalId"].Should().BeNull();
        listed["access"]!["canRequestAdoption"]!.GetValue<bool>().Should().BeTrue();
        (await Post(super, "/api/v1/corporate/entities/res-co/resolutions", new { title = "x", text = "short" })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Post(super, $"/api/v1/corporate/entities/res-co/resolutions/{id}/adopt", new { })).Status.Should().Be(HttpStatusCode.NotFound,
            "there is no way to adopt without an approval request");

        var request = await Post(super, "/api/v1/cms/approvals", new { operation = "corporate.resolution.adopt", input = new { entity = "res-co", resolution = id }, reason = "Minutes signed" });
        request.Status.Should().Be(HttpStatusCode.Created, request.Body?.ToJsonString());
        request.Json["impact"]!.GetValue<string>().Should().Be("high");
        var pending = (await Get(super, $"/api/v1/corporate/entities/res-co/resolutions/{id}")).Json;
        pending["pendingApprovalId"]!.GetValue<string>().Should().Be(request.Json["id"]!.GetValue<string>());
        pending["access"]!["canEdit"]!.GetValue<bool>().Should().BeFalse();
        (await Put(super, $"/api/v1/corporate/entities/res-co/resolutions/{id}", new { title = "Appoint another auditor" })).ErrorCode.Should().Be("RESOLUTION_PENDING");
        (await Post(super, "/api/v1/cms/approvals", new { operation = "corporate.resolution.adopt", input = new { entity = "res-co", resolution = id } }))
            .ErrorCode.Should().Be("RESOLUTION_PENDING");

        (await Post(super, $"/api/v1/cms/approvals/{request.Json["id"]}/approve", new { note = "self" })).Status.Should().Be(HttpStatusCode.Forbidden);
        var approved = await Post(admin, $"/api/v1/cms/approvals/{request.Json["id"]}/approve", new { note = "Checked against the signed minutes" });
        approved.Status.Should().Be(HttpStatusCode.OK, approved.Body?.ToJsonString());
        approved.Json["status"]!.GetValue<string>().Should().Be("executed", approved.Body?.ToJsonString());

        var adopted = (await Get(super, $"/api/v1/corporate/entities/res-co/resolutions/{id}")).Json;
        adopted["status"]!.GetValue<string>().Should().Be("adopted");
        adopted["number"]!.GetValue<int>().Should().Be(1);
        adopted["adoptedApprovalId"]!.GetValue<string>().Should().Be(request.Json["id"]!.GetValue<string>());
        (await Put(super, $"/api/v1/corporate/entities/res-co/resolutions/{id}", new { title = "Changed" })).ErrorCode.Should().Be("RESOLUTION_NOT_DRAFT");
        (await Post(super, $"/api/v1/corporate/entities/res-co/resolutions/{id}/withdraw")).ErrorCode.Should().Be("RESOLUTION_NOT_DRAFT");
        (await Post(super, "/api/v1/cms/approvals", new { operation = "corporate.resolution.adopt", input = new { entity = "res-co", resolution = id } }))
            .ErrorCode.Should().Be("RESOLUTION_NOT_DRAFT");

        // A draft whose text changes behind the approver's back (here: directly in the database) is not adopted.
        var second = await Post(super, "/api/v1/corporate/entities/res-co/resolutions", new { body = "shareholders", title = "Dividend 2026", text = "The shareholders declare a dividend of AED 1 per share." });
        var secondId = Id(second.Json);
        var secondRequest = await Post(super, "/api/v1/cms/approvals", new { operation = "corporate.resolution.adopt", input = new { entity = "res-co", resolution = secondId } });
        secondRequest.Status.Should().Be(HttpStatusCode.Created);
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
            var row = await db.BoardResolutions.SingleAsync(r => r.Id == Guid.Parse(secondId));
            row.Text = "The shareholders declare a dividend of AED 100 per share.";
            await db.SaveChangesAsync();
        }
        var refused = await Post(admin, $"/api/v1/cms/approvals/{secondRequest.Json["id"]}/approve", new { note = "ok" });
        refused.Json["status"]!.GetValue<string>().Should().Be("failed");
        refused.Json["error"]!.GetValue<string>().Should().Contain("changed");
        (await Get(super, $"/api/v1/corporate/entities/res-co/resolutions/{secondId}")).Json["status"]!.GetValue<string>().Should().Be("draft");

        var withdrawn = await Post(super, $"/api/v1/corporate/entities/res-co/resolutions/{secondId}/withdraw");
        withdrawn.Json["status"]!.GetValue<string>().Should().Be("withdrawn");

        var third = await Post(super, "/api/v1/corporate/entities/res-co/resolutions", new { body = "board", title = "Open a bank account", text = "The board resolves to open an account with a UAE bank." });
        var thirdRequest = await Post(super, "/api/v1/cms/approvals", new { operation = "corporate.resolution.adopt", input = new { entity = "res-co", resolution = Id(third.Json) } });
        (await Post(admin, $"/api/v1/cms/approvals/{thirdRequest.Json["id"]}/approve", new { note = "ok" })).Json["status"]!.GetValue<string>().Should().Be("executed");
        var list = (await Get(super, "/api/v1/corporate/entities/res-co/resolutions")).Json.AsArray();
        list.Where(r => r!["status"]!.GetValue<string>() == "adopted").Select(r => r!["number"]!.GetValue<int>()).Should().BeEquivalentTo(new[] { 1, 2 });

        var trail = (await Get(super, $"/api/v1/cms/audit?approvalId={request.Json["id"]}&pageSize=50")).Json["items"]!.AsArray();
        trail.Select(i => i!["action"]!.GetValue<string>()).Should().Contain("corporate.resolution.adopt");
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
            var adoptedEvents = (await db.OutboxMessages.AsNoTracking().Where(m => m.Type == "corporate.resolution.adopted").ToListAsync())
                .Where(m => JsonNode.Parse(m.Payload)!["entity"]!.GetValue<string>() == "res-co").ToList();
            adoptedEvents.Should().HaveCount(2, "the refused one is not announced");
            adoptedEvents.Should().Contain(m => m.CorrelationId == $"approval:{request.Json["id"]}");
        }

        // Someone who may not see the company can't ask either.
        var editor = await As("editor@diraco.com");
        (await Post(editor, "/api/v1/cms/approvals", new { operation = "corporate.resolution.adopt", input = new { entity = "res-co", resolution = Id(third.Json) } }))
            .Status.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task The_governance_calendar_rolls_recurring_items_forward_and_shows_expiring_approvals_to_those_allowed()
    {
        var super = await As("superadmin@diraco.com");
        var admin = await As("admin@diraco.com");
        await CreateEntity(super, "cal-co");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var overdueDay = today.AddDays(-45).ToString("yyyy-MM-dd");

        var item = await Post(super, "/api/v1/corporate/entities/cal-co/calendar", new
        {
            title = "Annual general meeting", kind = "shareholders_meeting", dueOn = overdueDay, recurrence = "yearly", ownerEmail = "secretary@diraco.com"
        });
        item.Status.Should().Be(HttpStatusCode.Created, item.Body?.ToJsonString());
        (await Post(super, "/api/v1/corporate/entities/cal-co/calendar", new { title = "x", kind = "party", dueOn = overdueDay })).Status.Should().Be(HttpStatusCode.BadRequest);

        var calendar = (await Get(super, "/api/v1/corporate/calendar?entity=cal-co")).Json;
        var shown = calendar["items"]!.AsArray().Single(i => i!["id"]?.GetValue<string>() == Id(item.Json))!;
        shown["overdue"]!.GetValue<bool>().Should().BeTrue("open items before the period stay visible");

        var done = await Post(super, $"/api/v1/corporate/calendar/{Id(item.Json)}/complete");
        done.Status.Should().Be(HttpStatusCode.OK, done.Body?.ToJsonString());
        done.Json["status"]!.GetValue<string>().Should().Be("done");
        var nextId = done.Json["nextItemId"]!.GetValue<string>();
        (await Post(super, $"/api/v1/corporate/calendar/{Id(item.Json)}/complete")).ErrorCode.Should().Be("CALENDAR_CLOSED");
        (await Put(super, $"/api/v1/corporate/calendar/{Id(item.Json)}", new { title = "Changed" })).ErrorCode.Should().Be("CALENDAR_CLOSED");

        var later = (await Get(super, $"/api/v1/corporate/calendar?entity=cal-co&to={today.AddYears(1):yyyy-MM-dd}")).Json["items"]!.AsArray();
        var next = later.Single(i => i!["id"]?.GetValue<string>() == nextId)!;
        next["dueOn"]!.GetValue<string>().Should().Be(today.AddDays(-45).AddYears(1).ToString("yyyy-MM-dd"));
        next["recurrence"]!.GetValue<string>().Should().Be("yearly");
        (await Post(super, $"/api/v1/corporate/calendar/{nextId}/cancel")).Json["status"]!.GetValue<string>().Should().Be("cancelled");
        (await Get(super, "/api/v1/corporate/calendar?entity=cal-co")).Json["items"]!.AsArray().Where(i => i!["derived"]!.GetValue<bool>() == false)
            .Should().BeEmpty("done and cancelled items are left out unless asked for");
        (await Get(super, "/api/v1/corporate/calendar?entity=cal-co&from=2026-01-01&to=2030-01-01")).Status.Should().Be(HttpStatusCode.BadRequest, "at most three years");

        // A product of the entity with an approved licence that expires: shown to those who may read its register.
        (await Post(super, "/api/v1/products", new { key = "cal-prod", name = "DIRACO Calendar", host = "cal-prod.diraco.com" })).Status.Should().Be(HttpStatusCode.Created);
        (await Send(super, HttpMethod.Patch, "/api/v1/products/cal-prod", new { legalEntityKey = "cal-co" })).Status.Should().Be(HttpStatusCode.OK);
        var licence = await Post(super, "/api/v1/regulatory/cal-prod", new { jurisdiction = "ae-du", category = "licence", title = "Broker licence", regulator = "Central Bank of the UAE" });
        licence.Status.Should().Be(HttpStatusCode.Created, licence.Body?.ToJsonString());
        var expires = today.AddDays(60).ToString("yyyy-MM-dd");
        (await Post(admin, $"/api/v1/regulatory/cal-prod/{Id(licence.Json)}/decision", new { decision = "approved", note = "Licence seen", validUntilUtc = expires }))
            .Status.Should().Be(HttpStatusCode.OK);
        var derived = (await Get(super, "/api/v1/corporate/calendar?entity=cal-co")).Json["items"]!.AsArray().Single(i => i!["derived"]!.GetValue<bool>())!;
        derived["kind"]!.GetValue<string>().Should().Be("regulatory_expires");
        derived["dueOn"]!.GetValue<string>().Should().Be(expires);
        derived["link"]!.GetValue<string>().Should().Be("/legal/regulatory?product=cal-prod");
        derived["id"].Should().BeNull();

        // An office with an end date shows as its own date; one that already ended does not.
        var secretary = await Party(super, "person", "Lina Secretary");
        var ends = today.AddDays(20).ToString("yyyy-MM-dd");
        foreach (var (role, endsOn) in new[] { ("secretary", ends), ("managing_director", today.AddDays(-5).ToString("yyyy-MM-dd")) })
        {
            var office = await Post(super, "/api/v1/corporate/entities/cal-co/appointments", new { partyId = Id(secretary), role, startsOn = "2025-01-01" });
            office.Status.Should().Be(HttpStatusCode.Created, office.Body?.ToJsonString());
            (await Post(super, $"/api/v1/corporate/entities/cal-co/appointments/{Id(office.Json)}/end", new { endsOn })).Status.Should().Be(HttpStatusCode.OK);
        }
        var officeEnds = (await Get(super, "/api/v1/corporate/calendar?entity=cal-co")).Json["items"]!.AsArray()
            .Where(i => i!["kind"]!.GetValue<string>() == "appointment_ends").ToList();
        officeEnds.Should().ContainSingle();
        officeEnds[0]!["title"]!.GetValue<string>().Should().Be("Lina Secretary: term as secretary ends");
        officeEnds[0]!["dueOn"]!.GetValue<string>().Should().Be(ends);
        officeEnds[0]!["link"]!.GetValue<string>().Should().Be("/legal/structure/cal-co?tab=officers");
        officeEnds[0]!["canUpdate"]!.GetValue<bool>().Should().BeFalse();

        var editorId = await GiveEditorRole(super, "Company secretary cal-co", new { resource = "corporate:cal-co", actions = new[] { "read", "update" } });
        try
        {
            var editor = await As("editor@diraco.com");
            var mine = (await Get(editor, "/api/v1/corporate/calendar")).Json["items"]!.AsArray();
            mine.Should().NotContain(i => i!["kind"]!.GetValue<string>() == "regulatory_expires", "the regulatory register is not theirs to read");
            mine.Should().Contain(i => i!["kind"]!.GetValue<string>() == "appointment_ends", "they may read the company's officers");
            var own = await Post(editor, "/api/v1/corporate/entities/cal-co/calendar", new { title = "File the annual return", kind = "filing", dueOn = today.AddDays(10).ToString("yyyy-MM-dd") });
            own.Status.Should().Be(HttpStatusCode.Created, own.Body?.ToJsonString());
            own.Json["canUpdate"]!.GetValue<bool>().Should().BeTrue();
        }
        finally
        {
            (await Put(super, $"/api/v1/cms/access/users/{editorId}", new { roles = Array.Empty<string>() })).Status.Should().Be(HttpStatusCode.OK);
        }
        (await AuditActions(super)).Should().Contain(new[] { "corporate.calendar.create", "corporate.calendar.complete", "corporate.calendar.cancel" });
    }

    [Fact]
    public async Task On_PostgreSQL_an_adopted_resolution_cannot_be_changed_or_deleted_even_directly()
    {
        var super = await As("superadmin@diraco.com");
        var admin = await As("admin@diraco.com");
        await CreateEntity(super, "guard-co");
        var draft = await Post(super, "/api/v1/corporate/entities/guard-co/resolutions", new { title = "Approve the accounts", text = "The board approves the 2026 accounts." });
        var request = await Post(super, "/api/v1/cms/approvals", new { operation = "corporate.resolution.adopt", input = new { entity = "guard-co", resolution = Id(draft.Json) } });
        (await Post(admin, $"/api/v1/cms/approvals/{request.Json["id"]}/approve", new { note = "ok" })).Json["status"]!.GetValue<string>().Should().Be("executed");
        var other = await Post(super, "/api/v1/corporate/entities/guard-co/resolutions", new { title = "Still a draft", text = "A draft that stays a draft." });

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
        if (!db.Database.IsNpgsql()) return; // The guard triggers exist only on PostgreSQL.

        var id = Guid.Parse(Id(draft.Json));
        async Task Refused(string sql, object parameter, string reason)
        {
            var act = () => db.Database.ExecuteSqlRawAsync(sql, parameter);
            (await act.Should().ThrowAsync<Exception>()).Which.ToString().Should().ContainEquivalentOf(reason, sql);
        }
        await Refused("UPDATE \"BoardResolutions\" SET \"Text\" = 'changed' WHERE \"Id\" = {0}", id, "can't be changed");
        await Refused("UPDATE \"BoardResolutions\" SET \"Number\" = 7 WHERE \"Id\" = {0}", id, "can't be changed");
        await Refused("UPDATE \"BoardResolutions\" SET \"Status\" = 'withdrawn', \"Number\" = NULL WHERE \"Id\" = {0}", id, "can't be changed");
        await Refused("DELETE FROM \"BoardResolutions\" WHERE \"Id\" = {0}", id, "can't be deleted");
        await Refused("TRUNCATE \"BoardResolutions\"", id, "emptied in bulk");
        await Refused("UPDATE \"BoardResolutions\" SET \"Number\" = 5 WHERE \"Id\" = {0}", Guid.Parse(Id(other.Json)), "Only adopted resolutions have a number");
        await Refused("UPDATE \"BoardResolutions\" SET \"Status\" = 'adopted' WHERE \"Id\" = {0}", Guid.Parse(Id(other.Json)), "with a number and the approval");

        var stored = await db.BoardResolutions.AsNoTracking().SingleAsync(r => r.Id == id);
        stored.Text.Should().Be("The board approves the 2026 accounts.");
        stored.Number.Should().Be(1);
        (await db.Database.ExecuteSqlRawAsync("UPDATE \"BoardResolutions\" SET \"Title\" = 'Draft renamed' WHERE \"Id\" = {0}", Guid.Parse(Id(other.Json))))
            .Should().Be(1, "drafts stay editable");
    }
}
