using System.Net;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Infrastructure.Persistence;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

/// <summary>
/// Enterprise phases E1–E2 over HTTP: legal entities, the regulatory register with its second-person rule and launch
/// gate, and the general ledger (drafts, posting, reversal, periods, foreign currency, reports, approvals).
/// </summary>
public class EnterpriseIntegrationTests : PlatformApiTestBase
{
    public EnterpriseIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    internal static async Task<JsonNode> CreateEntity(HttpClient admin, string key, string currency = "AED")
    {
        var r = await Post(admin, "/api/v1/legal-entities", new
        {
            key, name = $"DIRACO {key}", legalName = $"DIRACO {key} FZ-LLC", countryCode = "ae", functionalCurrency = currency.ToLowerInvariant(),
            fiscalYearStartMonth = 1, timeZone = "Asia/Dubai", registrationNumber = "FZ-1"
        });
        r.Status.Should().Be(HttpStatusCode.Created, r.Body?.ToJsonString());
        return r.Json;
    }

    internal static async Task<Dictionary<string, string>> StarterChart(HttpClient admin, string entity)
    {
        var r = await Post(admin, $"/api/v1/ledger/{entity}/accounts/starter");
        r.Status.Should().Be(HttpStatusCode.Created, r.Body?.ToJsonString());
        return r.Json.AsArray().ToDictionary(a => a!["code"]!.GetValue<string>(), a => a!["id"]!.GetValue<string>());
    }

    internal static object Line(string account, string? debit = null, string? credit = null, string? currency = null, string? rate = null, string? source = null) =>
        new { accountId = account, debit, credit, currency, exchangeRate = rate, rateSource = source };

    internal static async Task<JsonNode> Draft(HttpClient client, string entity, string date, string description, params object[] lines)
    {
        var r = await Post(client, $"/api/v1/ledger/{entity}/entries", new { entryDate = date, description, lines });
        r.Status.Should().Be(HttpStatusCode.Created, r.Body?.ToJsonString());
        return r.Json;
    }

    internal static string Id(JsonNode node) => node["id"]!.GetValue<string>();

    // ------------------------------------------------------------------ Legal entities

    [Fact]
    public async Task Legal_entities_are_checked_normalised_and_restricted_to_administrators()
    {
        var admin = await As("superadmin@diraco.com");
        var entity = await CreateEntity(admin, "le-norm");
        entity["countryCode"]!.GetValue<string>().Should().Be("AE");
        entity["functionalCurrency"]!.GetValue<string>().Should().Be("AED");
        entity["status"]!.GetValue<string>().Should().Be("active");

        var bad = await Post(admin, "/api/v1/legal-entities", new { key = "X", name = "", legalName = "a", countryCode = "ZZ", functionalCurrency = "XXX", timeZone = "Mars/Base" });
        bad.Status.Should().Be(HttpStatusCode.BadRequest);
        var details = bad.Json["error"]!["details"]!.AsObject().Select(p => p.Key).ToList();
        details.Should().Contain(new[] { "key", "name", "countryCode", "functionalCurrency", "timeZone" });

        var taken = await Post(admin, "/api/v1/legal-entities", new { key = "le-norm", name = "Again", legalName = "Again LLC", countryCode = "AE", functionalCurrency = "AED", timeZone = "UTC" });
        taken.Status.Should().Be(HttpStatusCode.BadRequest);
        taken.Json["error"]!["details"]!["key"].Should().NotBeNull();

        // The key can't change; other fields can.
        var renamed = await Send(admin, HttpMethod.Patch, "/api/v1/legal-entities/le-norm", new { key = "le-other", name = "DIRACO UAE" });
        renamed.Status.Should().Be(HttpStatusCode.BadRequest, renamed.Body?.ToJsonString());
        (await Send(admin, HttpMethod.Patch, "/api/v1/legal-entities/le-norm", new { name = "DIRACO UAE" })).Json["name"]!.GetValue<string>().Should().Be("DIRACO UAE");

        // Staff without a rule for legal entities see nothing.
        var editor = await As("editor@diraco.com");
        (await Get(editor, "/api/v1/legal-entities")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Post(editor, "/api/v1/legal-entities", new { key = "le-editor", name = "x", legalName = "x x", countryCode = "AE", functionalCurrency = "AED", timeZone = "UTC" }))
            .Status.Should().Be(HttpStatusCode.Forbidden);
        (await Get(editor, "/api/v1/ledger/le-norm/accounts")).Status.Should().Be(HttpStatusCode.NotFound, "a ledger the user can't read doesn't exist for them");

        var audit = (await Get(admin, "/api/v1/cms/audit?entity=legal-entity&pageSize=20")).Json["items"]!.AsArray()
            .Select(i => i!["action"]!.GetValue<string>()).ToList();
        audit.Should().Contain(new[] { "legal.entity.create", "legal.entity.update" });
    }

    // ------------------------------------------------------------------ Regulatory register and launch gate

    [Fact]
    public async Task Launch_needs_an_entity_and_approved_requirements_decided_by_a_second_person()
    {
        var super = await As("superadmin@diraco.com");
        var admin = await As("admin@diraco.com");
        (await Post(super, "/api/v1/products", new { key = "reg-a", name = "DIRACO Regulated", host = "reg-a.diraco.com" })).Status.Should().Be(HttpStatusCode.Created);

        var noEntity = await Post(super, "/api/v1/products/reg-a/status", new { status = "active" });
        noEntity.Status.Should().Be(HttpStatusCode.BadRequest);
        noEntity.Json["error"]!["message"]!.GetValue<string>().Should().Contain("legal entity");

        await CreateEntity(super, "le-reg");
        var linked = await Send(super, HttpMethod.Patch, "/api/v1/products/reg-a", new { legalEntityKey = "le-reg" });
        linked.Status.Should().Be(HttpStatusCode.OK, linked.Body?.ToJsonString());
        linked.Json["legalEntity"]!["key"]!.GetValue<string>().Should().Be("le-reg");
        linked.Json["readiness"]!["ready"]!.GetValue<bool>().Should().BeTrue();
        (await Send(super, HttpMethod.Patch, "/api/v1/products/reg-a", new { legalEntityKey = "no-such-entity" })).Status.Should().Be(HttpStatusCode.BadRequest);

        var created = await Post(super, "/api/v1/regulatory/reg-a", new
        {
            jurisdiction = "ae-du", category = "licence", title = "Insurance broker licence", regulator = "Central Bank of the UAE", isRequiredForLaunch = true
        });
        created.Status.Should().Be(HttpStatusCode.Created, created.Body?.ToJsonString());
        created.Json["jurisdiction"]!.GetValue<string>().Should().Be("AE-DU");
        created.Json["status"]!.GetValue<string>().Should().Be("open");
        var id = Id(created.Json);

        var blocked = await Post(super, "/api/v1/products/reg-a/status", new { status = "active" });
        blocked.Status.Should().Be(HttpStatusCode.BadRequest);
        blocked.Json["error"]!["message"]!.GetValue<string>().Should().Contain("Insurance broker licence");

        // The person who wrote the item can't approve it or make it optional.
        var own = await Post(super, $"/api/v1/regulatory/reg-a/{id}/decision", new { decision = "approved", note = "ok" });
        own.Status.Should().Be(HttpStatusCode.Forbidden, own.Body?.ToJsonString());
        (await Send(super, HttpMethod.Patch, $"/api/v1/regulatory/reg-a/{id}", new { isRequiredForLaunch = false })).Status.Should().Be(HttpStatusCode.Forbidden);

        // Someone without a rule for the register doesn't see it.
        var editor = await As("editor@diraco.com");
        (await Post(editor, $"/api/v1/regulatory/reg-a/{id}/decision", new { decision = "approved" })).Status.Should().Be(HttpStatusCode.NotFound);
        (await Get(editor, "/api/v1/regulatory")).Status.Should().Be(HttpStatusCode.Forbidden);

        // A second person decides; a rejection needs a note.
        (await Post(admin, $"/api/v1/regulatory/reg-a/{id}/decision", new { decision = "rejected" })).Status.Should().Be(HttpStatusCode.BadRequest);
        var approved = await Post(admin, $"/api/v1/regulatory/reg-a/{id}/decision", new { decision = "approved", note = "Licence seen, file 2026/77" });
        approved.Status.Should().Be(HttpStatusCode.OK, approved.Body?.ToJsonString());
        approved.Json["status"]!.GetValue<string>().Should().Be("approved");
        approved.Json["reviewedByEmail"]!.GetValue<string>().Should().Be("admin@diraco.com");
        (await Post(admin, $"/api/v1/regulatory/reg-a/{id}/decision", new { decision = "approved", note = "again" })).ErrorCode.Should().Be("ALREADY_DECIDED");

        (await Post(super, "/api/v1/products/reg-a/status", new { status = "active" })).Status.Should().Be(HttpStatusCode.OK);

        // Changing an approved item sends it back for review; the product can't come back from maintenance until re-approved.
        var edited = await Send(super, HttpMethod.Patch, $"/api/v1/regulatory/reg-a/{id}", new { reference = "LIC-998" });
        edited.Json["status"]!.GetValue<string>().Should().Be("in_review");
        (await Post(super, "/api/v1/products/reg-a/status", new { status = "maintenance" })).Status.Should().Be(HttpStatusCode.OK);
        (await Post(super, "/api/v1/products/reg-a/status", new { status = "active" })).Status.Should().Be(HttpStatusCode.BadRequest);
        var reapproved = await Post(admin, $"/api/v1/regulatory/reg-a/{id}/decision", new { decision = "approved", note = "Reference updated", validUntilUtc = "2099-06-30" });
        reapproved.Status.Should().Be(HttpStatusCode.OK, reapproved.Body?.ToJsonString());
        reapproved.Json["validUntilUtc"]!.GetValue<string>().Should().StartWith("2099-06-30", "a plain date is kept as that day in UTC");
        (await Post(super, "/api/v1/products/reg-a/status", new { status = "active" })).Status.Should().Be(HttpStatusCode.OK);

        // A reviewed item stays as evidence; reopening needs a reason.
        (await Delete(super, $"/api/v1/regulatory/reg-a/{id}")).Status.Should().Be(HttpStatusCode.Conflict);
        (await Post(admin, $"/api/v1/regulatory/reg-a/{id}/reopen", new { reason = "" })).Status.Should().Be(HttpStatusCode.BadRequest);

        // An entity with a live product can't be switched off; the product's own entity can't be removed while live.
        (await Send(super, HttpMethod.Patch, "/api/v1/legal-entities/le-reg", new { status = "inactive" })).Status.Should().Be(HttpStatusCode.BadRequest);

        var register = (await Get(admin, "/api/v1/regulatory/reg-a")).Json;
        register["items"]!.AsArray().Should().ContainSingle();
        var trail = (await Get(super, "/api/v1/cms/audit?pageSize=100")).Json["items"]!.AsArray().Select(i => i!["action"]!.GetValue<string>()).ToList();
        trail.Should().Contain(new[] { "legal.requirement.create", "legal.requirement.update", "legal.requirement.decide" });
    }

    [Fact]
    public async Task Regulated_modules_need_an_approved_legal_review_before_launch()
    {
        var super = await As("superadmin@diraco.com");
        var catalog = (await Get(super, "/api/v1/products/catalog")).Json["modules"]!.AsArray();
        var regulated = catalog.Where(m => m!["regulated"]!.GetValue<bool>()).Select(m => m!["key"]!.GetValue<string>()).ToList();
        if (regulated.Count == 0) return; // No regulated business module is registered yet.

        (await Post(super, "/api/v1/products", new { key = "reg-b", name = "DIRACO Regulated B", host = "reg-b.diraco.com" })).Status.Should().Be(HttpStatusCode.Created);
        await CreateEntity(super, "le-reg-b");
        (await Send(super, HttpMethod.Patch, "/api/v1/products/reg-b", new { legalEntityKey = "le-reg-b", modules = new[] { new { key = regulated[0] } } }))
            .Status.Should().Be(HttpStatusCode.OK);
        (await Post(super, "/api/v1/products/reg-b/status", new { status = "active" })).Status.Should().Be(HttpStatusCode.BadRequest);
    }

    // ------------------------------------------------------------------ General ledger

    [Fact]
    public async Task Entries_post_in_balance_stay_immutable_and_are_corrected_by_reversal()
    {
        var admin = await As("superadmin@diraco.com");
        await CreateEntity(admin, "le-gl");
        var acc = await StarterChart(admin, "le-gl");
        acc.Keys.Should().Contain(new[] { "1000", "3000", "4000", "6100", "7900" });
        (await Post(admin, "/api/v1/ledger/le-gl/accounts/starter")).ErrorCode.Should().Be("CHART_EXISTS");

        var usd = await Post(admin, "/api/v1/ledger/le-gl/accounts", new { code = "1010", name = "Bank USD", type = "asset", currency = "usd" });
        usd.Status.Should().Be(HttpStatusCode.Created, usd.Body?.ToJsonString());
        acc["1010"] = Id(usd.Json);
        var codeTaken = await Post(admin, "/api/v1/ledger/le-gl/accounts", new { code = "1010", name = "Again", type = "asset" });
        codeTaken.Status.Should().Be(HttpStatusCode.BadRequest);
        codeTaken.Json["error"]!["details"]!["code"].Should().NotBeNull();

        // A draft may be out of balance; posting checks.
        var draft = await Draft(admin, "le-gl", "2026-03-05", "Capital injection", Line(acc["1000"], debit: "100000.00"), Line(acc["3000"], credit: "99999.99"));
        draft["status"]!.GetValue<string>().Should().Be("draft");
        draft["number"].Should().BeNull();
        draft["totals"]!["difference"]!.GetValue<string>().Should().Be("0.01");
        draft["totals"]!["balanced"]!.GetValue<bool>().Should().BeFalse();
        (await Post(admin, $"/api/v1/ledger/le-gl/entries/{Id(draft)}/post")).Status.Should().Be(HttpStatusCode.BadRequest);

        var tooPrecise = await Put(admin, $"/api/v1/ledger/le-gl/entries/{Id(draft)}", new
        {
            entryDate = "2026-03-05", description = "Capital injection", lines = new[] { Line(acc["1000"], debit: "100000.001"), Line(acc["3000"], credit: "100000") }
        });
        tooPrecise.Status.Should().Be(HttpStatusCode.BadRequest);
        tooPrecise.Json["error"]!["details"]!["lines.0.debit"].Should().NotBeNull();
        var bothSides = await Put(admin, $"/api/v1/ledger/le-gl/entries/{Id(draft)}", new
        {
            entryDate = "2026-03-05", description = "Capital injection", lines = new[] { Line(acc["1000"], debit: "1", credit: "1"), Line(acc["3000"], credit: "1") }
        });
        bothSides.Json["error"]!["details"]!["lines.0.debit"].Should().NotBeNull();

        var fixedDraft = await Put(admin, $"/api/v1/ledger/le-gl/entries/{Id(draft)}", new
        {
            entryDate = "2026-03-05", description = "Capital injection", reference = "BANK-001",
            lines = new[] { Line(acc["1000"], debit: "100,000.00"), Line(acc["3000"], credit: "100000") }
        });
        fixedDraft.Status.Should().Be(HttpStatusCode.OK, fixedDraft.Body?.ToJsonString());
        fixedDraft.Json["totals"]!["balanced"]!.GetValue<bool>().Should().BeTrue();

        var posted = await Post(admin, $"/api/v1/ledger/le-gl/entries/{Id(draft)}/post");
        posted.Status.Should().Be(HttpStatusCode.OK, posted.Body?.ToJsonString());
        posted.Json["status"]!.GetValue<string>().Should().Be("posted");
        posted.Json["number"]!.GetValue<long>().Should().Be(1);
        posted.Json["periodLabel"]!.GetValue<string>().Should().Be("2026-03");
        (await Post(admin, $"/api/v1/ledger/le-gl/entries/{Id(draft)}/post")).Status.Should().Be(HttpStatusCode.Conflict);

        // Posted entries can't be edited or deleted.
        (await Put(admin, $"/api/v1/ledger/le-gl/entries/{Id(draft)}", new { entryDate = "2026-03-05", description = "Changed", lines = Array.Empty<object>() }))
            .Status.Should().Be(HttpStatusCode.Conflict);
        (await Delete(admin, $"/api/v1/ledger/le-gl/entries/{Id(draft)}")).Status.Should().Be(HttpStatusCode.Conflict);

        // Foreign currency: the original amount, the rate and its source are kept; the functional amount is computed here.
        var noRate = await Post(admin, "/api/v1/ledger/le-gl/entries", new
        {
            entryDate = "2026-03-06", description = "USD revenue", lines = new[] { Line(acc["1010"], debit: "1000", currency: "USD"), Line(acc["4000"], credit: "3672.50") }
        });
        noRate.Json["error"]!["details"]!["lines.0.exchangeRate"].Should().NotBeNull();
        var wrongCurrency = await Post(admin, "/api/v1/ledger/le-gl/entries", new
        {
            entryDate = "2026-03-06", description = "Wrong", lines = new[] { Line(acc["1010"], debit: "10"), Line(acc["4000"], credit: "10") }
        });
        wrongCurrency.Status.Should().Be(HttpStatusCode.BadRequest, "account 1010 only takes USD and the line defaults to it, without a rate");
        var fx = await Draft(admin, "le-gl", "2026-03-06", "USD revenue",
            Line(acc["1010"], debit: "1000", currency: "USD", rate: "3.6725", source: "CBUAE"), Line(acc["4000"], credit: "3672.50"));
        var fxLine = fx["lines"]![0]!;
        fxLine["debit"]!.GetValue<string>().Should().Be("1000.00");
        fxLine["currency"]!.GetValue<string>().Should().Be("USD");
        fxLine["exchangeRate"]!.GetValue<string>().Should().Be("3.6725");
        fxLine["functionalDebit"]!.GetValue<string>().Should().Be("3672.50");
        (await Post(admin, $"/api/v1/ledger/le-gl/entries/{Id(fx)}/post")).Json["number"]!.GetValue<long>().Should().Be(2);

        // Reversal: a new posted entry with the sides swapped; an entry is reversed once, and a reversal isn't reversed.
        var reversal = await Post(admin, $"/api/v1/ledger/le-gl/entries/{Id(fx)}/reverse", new { entryDate = "2026-03-07" });
        reversal.Status.Should().Be(HttpStatusCode.Created, reversal.Body?.ToJsonString());
        reversal.Json["number"]!.GetValue<long>().Should().Be(3);
        reversal.Json["reversalOfNumber"]!.GetValue<long>().Should().Be(2);
        reversal.Json["sourceType"]!.GetValue<string>().Should().Be("reversal");
        reversal.Json["lines"]![0]!["credit"]!.GetValue<string>().Should().Be("1000.00");
        reversal.Json["lines"]![0]!["exchangeRate"]!.GetValue<string>().Should().Be("3.6725", "the reversal keeps the original rate");
        (await Post(admin, $"/api/v1/ledger/le-gl/entries/{Id(fx)}/reverse", new { })).ErrorCode.Should().Be("ENTRY_REVERSED");
        (await Post(admin, $"/api/v1/ledger/le-gl/entries/{Id(reversal.Json)}/reverse", new { })).ErrorCode.Should().Be("ENTRY_IS_REVERSAL");
        (await Get(admin, $"/api/v1/ledger/le-gl/entries/{Id(fx)}")).Json["reversedByNumber"]!.GetValue<long>().Should().Be(3);

        // Reports come from posted lines only.
        await Draft(admin, "le-gl", "2026-03-20", "Rent (draft)", Line(acc["6100"], debit: "5000"), Line(acc["1000"], credit: "5000"));
        var tb = (await Get(admin, "/api/v1/ledger/le-gl/trial-balance?to=2026-03-31")).Json;
        tb["balanced"]!.GetValue<bool>().Should().BeTrue();
        tb["entryCount"]!.GetValue<int>().Should().Be(3);
        tb["totalDebit"]!.GetValue<string>().Should().Be(tb["totalCredit"]!.GetValue<string>());
        var cash = tb["rows"]!.AsArray().Single(r => r!["code"]!.GetValue<string>() == "1000")!;
        cash["balance"]!.GetValue<string>().Should().Be("100000.00", "the draft rent isn't posted");
        var usdRow = tb["rows"]!.AsArray().Single(r => r!["code"]!.GetValue<string>() == "1010")!;
        usdRow["debit"]!.GetValue<string>().Should().Be("3672.50");
        usdRow["balance"]!.GetValue<string>().Should().Be("0.00", "the USD revenue and its reversal net to zero");

        var statement = (await Get(admin, $"/api/v1/ledger/le-gl/accounts/{acc["1010"]}/statement")).Json;
        statement["lines"]!.AsArray().Should().HaveCount(2);
        statement["lines"]![0]!["originalAmount"]!.GetValue<string>().Should().Contain("1000.00");
        statement["closing"]!.GetValue<string>().Should().Be("0.00");

        var list = (await Get(admin, "/api/v1/ledger/le-gl/entries?status=posted")).Json;
        list["total"]!.GetValue<int>().Should().Be(3);

        // Currency and fiscal year of the entity are fixed once it has entries.
        (await Send(admin, HttpMethod.Patch, "/api/v1/legal-entities/le-gl", new { functionalCurrency = "EUR" })).Status.Should().Be(HttpStatusCode.BadRequest);

        var trail = (await Get(admin, "/api/v1/cms/audit?pageSize=200")).Json["items"]!.AsArray().Select(i => i!["action"]!.GetValue<string>()).ToList();
        trail.Should().Contain(new[] { "ledger.account.create", "ledger.entry.create", "ledger.entry.update", "ledger.entry.post", "ledger.entry.reverse" });
    }

    [Fact]
    public async Task Periods_close_without_drafts_lock_for_good_and_refuse_new_entries()
    {
        var admin = await As("superadmin@diraco.com");
        await CreateEntity(admin, "le-per");
        var acc = await StarterChart(admin, "le-per");
        var first = await Draft(admin, "le-per", "2026-04-02", "Opening cash", Line(acc["1000"], debit: "500"), Line(acc["3000"], credit: "500"));
        (await Post(admin, $"/api/v1/ledger/le-per/entries/{Id(first)}/post")).Status.Should().Be(HttpStatusCode.OK);

        var period = (await Get(admin, "/api/v1/ledger/le-per/periods")).Json.AsArray().Single(p => p!["month"]!.GetValue<int>() == 4)!;
        period["status"]!.GetValue<string>().Should().Be("open", "posting opens the period");
        var pid = Id(period);

        var pending = await Draft(admin, "le-per", "2026-04-20", "Rent", Line(acc["6100"], debit: "50"), Line(acc["1000"], credit: "50"));
        (await Post(admin, $"/api/v1/ledger/le-per/periods/{pid}/status", new { status = "closed" })).ErrorCode.Should().Be("PERIOD_HAS_DRAFTS");
        (await Delete(admin, $"/api/v1/ledger/le-per/entries/{Id(pending)}")).Status.Should().Be(HttpStatusCode.NoContent);
        (await Post(admin, $"/api/v1/ledger/le-per/periods/{pid}/status", new { status = "closed" })).Json["status"]!.GetValue<string>().Should().Be("closed");

        var late = await Post(admin, "/api/v1/ledger/le-per/entries", new
        {
            entryDate = "2026-04-21", description = "Late", lines = new[] { Line(acc["6100"], debit: "1"), Line(acc["1000"], credit: "1") }
        });
        late.Status.Should().Be(HttpStatusCode.BadRequest);
        late.Json["error"]!["details"]!["entryDate"]!.GetValue<string>().Should().Contain("closed");
        (await Post(admin, $"/api/v1/ledger/le-per/entries/{Id(first)}/reverse", new { entryDate = "2026-04-25" })).Status.Should().Be(HttpStatusCode.BadRequest,
            "a reversal can't be dated in a closed period either");
        var reversedInMay = await Post(admin, $"/api/v1/ledger/le-per/entries/{Id(first)}/reverse", new { entryDate = "2026-05-01" });
        reversedInMay.Status.Should().Be(HttpStatusCode.Created, reversedInMay.Body?.ToJsonString());

        // Reopen is possible until the period is locked; locking is final.
        (await Post(admin, $"/api/v1/ledger/le-per/periods/{pid}/status", new { status = "locked" })).Json["status"]!.GetValue<string>().Should().Be("locked");
        (await Post(admin, $"/api/v1/ledger/le-per/periods/{pid}/status", new { status = "open" })).ErrorCode.Should().Be("PERIOD_LOCKED");

        var trail = (await Get(admin, "/api/v1/cms/audit?pageSize=200")).Json["items"]!.AsArray().Select(i => i!["action"]!.GetValue<string>()).ToList();
        trail.Should().Contain(new[] { "ledger.period.close", "ledger.period.lock", "ledger.entry.delete" });
    }

    [Fact]
    public async Task A_bookkeeper_whose_posting_needs_approval_posts_through_a_second_person()
    {
        var admin = await As("superadmin@diraco.com");
        await CreateEntity(admin, "le-apr");
        var acc = await StarterChart(admin, "le-apr");
        await CreateEntity(admin, "le-apr-other");

        var role = await Post(admin, "/api/v1/cms/roles", new
        {
            name = "Bookkeeper le-apr",
            permissions = new
            {
                rules = new object[]
                {
                    new { resource = "ledger:le-apr", actions = new[] { "read", "create", "update", "publish" }, requireApproval = new[] { "publish" } }
                }
            }
        });
        role.Status.Should().Be(HttpStatusCode.Created, role.Body?.ToJsonString());
        var editorId = await UserId(admin, "editor@diraco.com");
        (await Put(admin, $"/api/v1/cms/access/users/{editorId}", new { roles = new[] { role.Json["key"]!.GetValue<string>() } })).Status.Should().Be(HttpStatusCode.OK);
        try
        {
            var editor = await As("editor@diraco.com");
            var entities = (await Get(editor, "/api/v1/ledger/entities")).Json.AsArray().Select(e => e!["key"]!.GetValue<string>()).ToList();
            entities.Should().Equal("le-apr");
            (await Get(editor, "/api/v1/ledger/le-apr-other/entries")).Status.Should().Be(HttpStatusCode.NotFound);
            (await Post(editor, "/api/v1/ledger/le-apr/accounts/starter")).Status.Should().Be(HttpStatusCode.Forbidden, "the chart of accounts needs manage");
            (await Post(editor, "/api/v1/ledger/le-apr/accounts", new { code = "1300", name = "Petty cash", type = "asset" })).Status.Should().Be(HttpStatusCode.Forbidden);

            var draft = await Draft(editor, "le-apr", "2026-06-10", "Consulting invoice", Line(acc["1100"], debit: "1200"), Line(acc["4000"], credit: "1200"));
            draft["access"]!["canPost"]!.GetValue<bool>().Should().BeFalse();
            draft["access"]!["needsApproval"]!.AsArray().Select(a => a!.GetValue<string>()).Should().Contain("publish");
            (await Post(editor, $"/api/v1/ledger/le-apr/entries/{Id(draft)}/post")).ErrorCode.Should().Be("APPROVAL_REQUIRED");

            (await Post(editor, "/api/v1/cms/approvals", new { operation = "ledger.post", input = new { entity = "le-apr-other", entry = Id(draft) }, reason = "x" }))
                .Status.Should().Be(HttpStatusCode.NotFound);
            var request = await Post(editor, "/api/v1/cms/approvals", new { operation = "ledger.post", input = new { entity = "le-apr", entry = Id(draft) }, reason = "Month end" });
            request.Status.Should().Be(HttpStatusCode.Created, request.Body?.ToJsonString());
            (await Post(editor, $"/api/v1/cms/approvals/{request.Json["id"]}/approve", new { note = "self" })).Status.Should().Be(HttpStatusCode.Forbidden);
            var approved = await Post(admin, $"/api/v1/cms/approvals/{request.Json["id"]}/approve", new { note = "Checked the invoice" });
            approved.Json["status"]!.GetValue<string>().Should().Be("executed", approved.Json["error"]?.ToJsonString());

            var entry = (await Get(editor, $"/api/v1/ledger/le-apr/entries/{Id(draft)}")).Json;
            entry["status"]!.GetValue<string>().Should().Be("posted");
            var trail = (await Get(admin, $"/api/v1/cms/audit?approvalId={request.Json["id"]}&pageSize=50")).Json["items"]!.AsArray();
            trail.Single(i => i!["action"]!.GetValue<string>() == "ledger.entry.post")!["userId"]!.GetValue<string>().Should().Be(editorId);

            // A reversal goes the same way.
            (await Post(editor, $"/api/v1/ledger/le-apr/entries/{Id(draft)}/reverse", new { })).ErrorCode.Should().Be("APPROVAL_REQUIRED");
            var reverse = await Post(editor, "/api/v1/cms/approvals", new
            {
                operation = "ledger.reverse", input = new { entity = "le-apr", entry = Id(draft), entryDate = "2026-06-11", description = "Invoice cancelled" }, reason = "Cancelled"
            });
            reverse.Status.Should().Be(HttpStatusCode.Created, reverse.Body?.ToJsonString());
            (await Post(admin, $"/api/v1/cms/approvals/{reverse.Json["id"]}/approve", new { note = "ok" })).Json["status"]!.GetValue<string>().Should().Be("executed");
            (await Get(editor, $"/api/v1/ledger/le-apr/entries/{Id(draft)}")).Json["reversedByNumber"]!.GetValue<long>().Should().Be(2);
        }
        finally
        {
            (await Put(admin, $"/api/v1/cms/access/users/{editorId}", new { roles = Array.Empty<string>() })).Status.Should().Be(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task On_postgresql_the_database_refuses_changes_to_posted_entries_and_locked_periods()
    {
        var admin = await As("superadmin@diraco.com");
        await CreateEntity(admin, "le-db");
        var acc = await StarterChart(admin, "le-db");
        var entry = await Draft(admin, "le-db", "2026-07-01", "Guarded", Line(acc["1000"], debit: "10"), Line(acc["3000"], credit: "10"));
        (await Post(admin, $"/api/v1/ledger/le-db/entries/{Id(entry)}/post")).Status.Should().Be(HttpStatusCode.OK);

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
        if (!db.Database.IsNpgsql()) return; // The guard triggers exist only on PostgreSQL.

        var id = Guid.Parse(Id(entry));
        async Task Refused(string sql, string reason)
        {
            var act = () => db.Database.ExecuteSqlRawAsync(sql, id);
            (await act.Should().ThrowAsync<Exception>()).Which.ToString().Should().ContainEquivalentOf(reason, sql);
        }
        await Refused("UPDATE \"LedgerJournalEntries\" SET \"Description\" = 'changed' WHERE \"Id\" = {0}", "posted");
        await Refused("DELETE FROM \"LedgerJournalEntries\" WHERE \"Id\" = {0}", "posted");
        await Refused("UPDATE \"LedgerJournalLines\" SET \"DebitMinor\" = 99 WHERE \"EntryId\" = {0}", "posted");
        await Refused("DELETE FROM \"LedgerJournalLines\" WHERE \"EntryId\" = {0}", "posted");
        await Refused("TRUNCATE \"LedgerJournalEntries\" CASCADE", "append-only");

        var stored = await db.LedgerJournalEntries.AsNoTracking().Include(e => e.Lines).SingleAsync(e => e.Id == id);
        stored.Description.Should().Be("Guarded");
        stored.Lines.Sum(l => l.FunctionalDebitMinor).Should().Be(1000);
    }
}
