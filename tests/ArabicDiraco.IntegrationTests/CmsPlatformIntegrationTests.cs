using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.DTOs;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

/// <summary>
/// The website operating system over HTTP: collections designed in the admin, records with drafts, versions, locks,
/// permissions enforced by the API, modules and the public API.
/// </summary>
public class CmsPlatformIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string SeedPassword = "ArabicDiracoPlatform2025!";
    private readonly CustomWebApplicationFactory _factory;

    public CmsPlatformIntegrationTests(CustomWebApplicationFactory factory) => _factory = factory;

    // ------------------------------------------------------------------ Helpers

    private sealed record Reply(HttpStatusCode Status, JsonNode? Body)
    {
        public JsonNode Json => Body ?? throw new InvalidOperationException("Empty response body.");
        public string? ErrorCode => Body?["error"]?["code"]?.GetValue<string>();
    }

    private async Task<HttpClient> As(string? email)
    {
        var client = _factory.CreateClient();
        if (email is null) return client;
        var res = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, SeedPassword));
        res.StatusCode.Should().Be(HttpStatusCode.OK, $"{email} should be able to sign in");
        var auth = await res.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    private static async Task<Reply> Send(HttpClient client, HttpMethod method, string url, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (body is not null)
        {
            var json = body is JsonNode node ? node.ToJsonString() : System.Text.Json.JsonSerializer.Serialize(body, CmsJson.Options);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }
        var res = await client.SendAsync(request);
        var text = await res.Content.ReadAsStringAsync();
        return new Reply(res.StatusCode, string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text));
    }

    private static Task<Reply> Get(HttpClient c, string url) => Send(c, HttpMethod.Get, url);
    private static Task<Reply> Post(HttpClient c, string url, object? body = null) => Send(c, HttpMethod.Post, url, body ?? new { });
    private static Task<Reply> Put(HttpClient c, string url, object body) => Send(c, HttpMethod.Put, url, body);
    private static Task<Reply> Patch(HttpClient c, string url, object body) => Send(c, HttpMethod.Patch, url, body);
    private static Task<Reply> Delete(HttpClient c, string url) => Send(c, HttpMethod.Delete, url);

    private static string Filter(object filter) => Uri.EscapeDataString(System.Text.Json.JsonSerializer.Serialize(filter, CmsJson.Options));

    /// <summary>The example from the brief: companies, and insurance plans that belong to a company.</summary>
    private static async Task<(string Companies, string Plans)> CreateInsuranceCollections(HttpClient admin, string suffix)
    {
        var companies = $"companies-{suffix}";
        var plans = $"insurance-plans-{suffix}";
        var c = await Post(admin, "/api/v1/cms/collections", new
        {
            slug = companies,
            name = "Company",
            pluralName = "Companies",
            fields = new object[]
            {
                new { name = "name", label = "Name", type = "text", required = true, unique = true },
                new { name = "slug", label = "Slug", type = "slug", from = "name" }
            },
            settings = new { titleField = "name", publicRead = true }
        });
        c.Status.Should().Be(HttpStatusCode.Created, c.Body?.ToJsonString());

        var p = await Post(admin, "/api/v1/cms/collections", new
        {
            slug = plans,
            name = "Insurance plan",
            pluralName = "Insurance plans",
            fields = new object[]
            {
                new { name = "planName", label = "Plan name", type = "text", required = true },
                new { name = "slug", label = "Slug", type = "slug", from = "planName", unique = true },
                new { name = "description", label = "Description", type = "textarea" },
                new { name = "monthlyPrice", label = "Monthly price", type = "number", required = true, min = 0 },
                new { name = "annualPrice", label = "Annual price", type = "number", min = 0 },
                new { name = "coverage", label = "Coverage", type = "select", options = new[] { new { value = "basic", label = "Basic" }, new { value = "full", label = "Full" } } },
                new { name = "benefits", label = "Benefits", type = "array", fields = new object[] { new { name = "title", label = "Benefit", type = "text", required = true } } },
                new { name = "image", label = "Image", type = "image" },
                new { name = "categories", label = "Categories", type = "select", hasMany = true, options = new[] { new { value = "health", label = "Health" }, new { value = "travel", label = "Travel" } } },
                new { name = "available", label = "Available", type = "boolean", defaultValue = true },
                new { name = "company", label = "Company", type = "relationship", relationTo = companies }
            },
            settings = new { titleField = "planName", publicRead = true }
        });
        p.Status.Should().Be(HttpStatusCode.Created, p.Body?.ToJsonString());
        return (companies, plans);
    }

    private static async Task<JsonNode> CreatePlan(HttpClient client, string plans, string name, double monthly, Guid? company = null, bool publish = false, string[]? categories = null, bool available = true)
    {
        var data = new JsonObject
        {
            ["planName"] = name,
            ["monthlyPrice"] = monthly,
            ["annualPrice"] = monthly * 11,
            ["coverage"] = "full",
            ["available"] = available,
            ["benefits"] = new JsonArray(new JsonObject { ["title"] = "24/7 support" }),
            ["categories"] = new JsonArray((categories ?? new[] { "health" }).Select(c => (JsonNode)JsonValue.Create(c)!).ToArray())
        };
        if (company is { } id) data["company"] = id.ToString();
        var r = await Post(client, $"/api/v1/cms/collections/{plans}/records", new JsonObject { ["data"] = data, ["publish"] = publish });
        r.Status.Should().Be(HttpStatusCode.Created, r.Body?.ToJsonString());
        return r.Json;
    }

    // ------------------------------------------------------------------ Data engine

    [Fact]
    public async Task A_collection_designed_in_the_admin_gets_validation_relationships_search_filters_and_a_public_api()
    {
        var admin = await As("superadmin@diraco.com");
        var (companies, plans) = await CreateInsuranceCollections(admin, "a");

        var company = await Post(admin, $"/api/v1/cms/collections/{companies}/records", new { data = new { name = "Gulf Mutual" }, publish = true });
        company.Status.Should().Be(HttpStatusCode.Created);
        company.Json["slug"]!.GetValue<string>().Should().Be("gulf-mutual");
        var companyId = Guid.Parse(company.Json["id"]!.GetValue<string>());

        var basic = await CreatePlan(admin, plans, "Basic Health", 25, companyId, publish: true);
        basic["title"]!.GetValue<string>().Should().Be("Basic Health");
        basic["slug"]!.GetValue<string>().Should().Be("basic-health");
        basic["status"]!.GetValue<string>().Should().Be("published");
        basic["data"]!["benefits"]![0]!["id"]!.GetValue<string>().Should().MatchRegex("^[a-f0-9]{12}$");
        basic["relations"]![companyId.ToString()]!["title"]!.GetValue<string>().Should().Be("Gulf Mutual");
        await CreatePlan(admin, plans, "Premium Travel", 80, companyId, publish: true, categories: new[] { "travel", "health" });
        await CreatePlan(admin, plans, "Draft Family", 40);

        // Validation happens on the server.
        var invalid = await Post(admin, $"/api/v1/cms/collections/{plans}/records", new
        {
            data = new { monthlyPrice = -5, coverage = "gold", company = Guid.NewGuid().ToString(), image = "javascript:alert(1)" }
        });
        invalid.Status.Should().Be(HttpStatusCode.BadRequest);
        invalid.ErrorCode.Should().Be("VALIDATION_ERROR");
        var details = invalid.Json["error"]!["details"]!.AsObject();
        details.Select(d => d.Key).Should().Contain(new[] { "planName", "monthlyPrice", "coverage", "image" });

        var missingCompany = await Post(admin, $"/api/v1/cms/collections/{plans}/records", new
        {
            data = new { planName = "Ghost", monthlyPrice = 1, company = Guid.NewGuid().ToString() }
        });
        missingCompany.Status.Should().Be(HttpStatusCode.BadRequest);
        missingCompany.Json["error"]!["details"]!["company"].Should().NotBeNull();

        var duplicateSlug = await Post(admin, $"/api/v1/cms/collections/{plans}/records", new { data = new { planName = "Basic Health", monthlyPrice = 3 } });
        duplicateSlug.Status.Should().Be(HttpStatusCode.BadRequest);
        duplicateSlug.Json["error"]!["details"]!["slug"].Should().NotBeNull();

        // Filtering, sorting and search.
        var cheap = await Get(admin, $"/api/v1/cms/collections/{plans}/records?filter={Filter(new { field = "monthlyPrice", op = "lte", value = 50 })}&sort=monthlyPrice");
        cheap.Status.Should().Be(HttpStatusCode.OK, cheap.Body?.ToJsonString());
        cheap.Json["items"]!.AsArray().Select(i => i!["title"]!.GetValue<string>()).Should().Equal("Basic Health", "Draft Family");

        var travel = await Get(admin, $"/api/v1/cms/collections/{plans}/records?filter={Filter(new { field = "categories", op = "equals", value = "travel" })}");
        travel.Json["total"]!.GetValue<int>().Should().Be(1);

        var either = await Get(admin, $"/api/v1/cms/collections/{plans}/records?filter={Filter(new { or = new object[] { new { field = "monthlyPrice", op = "gt", value = 70 }, new { field = "status", op = "equals", value = "draft" } } })}&sort=-monthlyPrice");
        either.Json["items"]!.AsArray().Select(i => i!["title"]!.GetValue<string>()).Should().Equal("Premium Travel", "Draft Family");

        var search = await Get(admin, $"/api/v1/cms/collections/{plans}/records?q=premium");
        search.Json["total"]!.GetValue<int>().Should().Be(1);

        var badFilter = await Get(admin, $"/api/v1/cms/collections/{plans}/records?filter={Filter(new { field = "nope", op = "equals", value = 1 })}");
        badFilter.Status.Should().Be(HttpStatusCode.BadRequest);

        var paged = await Get(admin, $"/api/v1/cms/collections/{plans}/records?sort=planName&page=2&pageSize=2");
        paged.Json["total"]!.GetValue<int>().Should().Be(3);
        paged.Json["items"]!.AsArray().Select(i => i!["title"]!.GetValue<string>()).Should().Equal("Premium Travel");

        // Public API: published records only, without signing in.
        var visitor = await As(null);
        var publicList = await Get(visitor, $"/api/v1/cms/public/{plans}?sort=monthlyPrice");
        publicList.Status.Should().Be(HttpStatusCode.OK, publicList.Body?.ToJsonString());
        publicList.Json["items"]!.AsArray().Select(i => i!["title"]!.GetValue<string>()).Should().Equal("Basic Health", "Premium Travel");
        var bySlug = await Get(visitor, $"/api/v1/cms/public/{plans}/basic-health");
        bySlug.Status.Should().Be(HttpStatusCode.OK);
        bySlug.Json["record"]!["data"]!["monthlyPrice"]!.GetValue<double>().Should().Be(25);
        (await Get(visitor, $"/api/v1/cms/public/{plans}/draft-family")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Get(visitor, $"/api/v1/cms/public/{plans}?filter={Filter(new { field = "status", op = "equals", value = "draft" })}")).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Get(visitor, $"/api/v1/cms/collections/{plans}/records")).Status.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Schema_changes_are_versioned_and_renames_move_stored_values()
    {
        var admin = await As("superadmin@diraco.com");
        var (_, plans) = await CreateInsuranceCollections(admin, "schema");
        var plan = await CreatePlan(admin, plans, "Rename Me", 12, publish: true);
        var id = plan["id"]!.GetValue<string>();

        var collection = (await Get(admin, $"/api/v1/cms/collections/{plans}")).Json;
        var version = collection["schemaVersion"]!.GetValue<int>();
        var fields = collection["fields"]!.AsArray();
        foreach (var f in fields)
            if (f!["name"]!.GetValue<string>() == "monthlyPrice") f["name"] = "pricePerMonth";

        var update = await Put(admin, $"/api/v1/cms/collections/{plans}", new JsonObject
        {
            ["name"] = "Insurance plan",
            ["pluralName"] = "Insurance plans",
            ["fields"] = fields.DeepClone(),
            ["settings"] = collection["settings"]!.DeepClone(),
            ["renames"] = new JsonObject { ["monthlyPrice"] = "pricePerMonth" },
            ["expectedSchemaVersion"] = version,
            ["note"] = "Clearer name"
        });
        update.Status.Should().Be(HttpStatusCode.OK, update.Body?.ToJsonString());
        update.Json["changes"]!["renamed"]![0]!["to"]!.GetValue<string>().Should().Be("pricePerMonth");

        var record = (await Get(admin, $"/api/v1/cms/collections/{plans}/records/{id}")).Json;
        record["data"]!["pricePerMonth"]!.GetValue<double>().Should().Be(12);
        record["data"]!["monthlyPrice"].Should().BeNull();
        record["publishedData"]!["pricePerMonth"]!.GetValue<double>().Should().Be(12);

        // A change based on an old schema version is refused.
        var stale = await Put(admin, $"/api/v1/cms/collections/{plans}", new JsonObject
        {
            ["name"] = "Insurance plan", ["fields"] = fields.DeepClone(), ["expectedSchemaVersion"] = version
        });
        stale.Status.Should().Be(HttpStatusCode.Conflict);
        stale.ErrorCode.Should().Be("SCHEMA_CHANGED");

        // Turning a number that has values into text would lose meaning, so it is blocked.
        var typed = fields.DeepClone().AsArray();
        foreach (var f in typed)
            if (f!["name"]!.GetValue<string>() == "pricePerMonth") { f["type"] = "text"; f.AsObject().Remove("min"); }
        var typeChange = await Put(admin, $"/api/v1/cms/collections/{plans}", new JsonObject { ["name"] = "Insurance plan", ["fields"] = typed });
        typeChange.Status.Should().Be(HttpStatusCode.Conflict);
        typeChange.ErrorCode.Should().Be("TYPE_CHANGE_BLOCKED");

        var versions = await Get(admin, $"/api/v1/cms/collections/{plans}/versions");
        versions.Json.AsArray().Should().HaveCount(2);

        // Deleting needs the slug repeated.
        (await Delete(admin, $"/api/v1/cms/collections/{plans}")).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Delete(admin, $"/api/v1/cms/collections/{plans}?confirm={plans}")).Status.Should().Be(HttpStatusCode.NoContent);
        (await Get(admin, $"/api/v1/cms/collections/{plans}")).Status.Should().Be(HttpStatusCode.NotFound);
    }

    // ------------------------------------------------------------------ Content operations

    [Fact]
    public async Task Drafts_versions_compare_restore_and_revision_conflicts()
    {
        var admin = await As("superadmin@diraco.com");
        var (_, plans) = await CreateInsuranceCollections(admin, "versions");
        var plan = await CreatePlan(admin, plans, "Versioned", 10, publish: true);
        var id = plan["id"]!.GetValue<string>();
        var url = $"/api/v1/cms/collections/{plans}/records/{id}";

        var edit = await Put(admin, url, new { data = new { monthlyPrice = 15 }, baseRevision = plan["revision"]!.GetValue<int>() });
        edit.Status.Should().Be(HttpStatusCode.OK, edit.Body?.ToJsonString());
        edit.Json["status"]!.GetValue<string>().Should().Be("changed");
        edit.Json["data"]!["monthlyPrice"]!.GetValue<double>().Should().Be(15);
        edit.Json["publishedData"]!["monthlyPrice"]!.GetValue<double>().Should().Be(10, "the live version stays until the draft is published");

        // The public API still shows the published price.
        var visitor = await As(null);
        (await Get(visitor, $"/api/v1/cms/public/{plans}/{id}")).Json["record"]!["data"]!["monthlyPrice"]!.GetValue<double>().Should().Be(10);

        var conflict = await Put(admin, url, new { data = new { monthlyPrice = 99 }, baseRevision = plan["revision"]!.GetValue<int>() });
        conflict.Status.Should().Be(HttpStatusCode.Conflict);
        conflict.ErrorCode.Should().Be("REVISION_CONFLICT");

        var compare = await Get(admin, $"{url}/compare?from=published&to=current");
        compare.Status.Should().Be(HttpStatusCode.OK, compare.Body?.ToJsonString());
        compare.Json["changes"]!.AsArray().Should().ContainSingle(c => c!["path"]!.GetValue<string>() == "monthlyPrice");

        var published = await Post(admin, $"{url}/publish", new { note = "New price" });
        published.Json["status"]!.GetValue<string>().Should().Be("published");
        (await Get(visitor, $"/api/v1/cms/public/{plans}/{id}")).Json["record"]!["data"]!["monthlyPrice"]!.GetValue<double>().Should().Be(15);

        var versions = (await Get(admin, $"{url}/versions")).Json.AsArray();
        versions.Select(v => v!["kind"]!.GetValue<string>()).Should().Contain(new[] { "publish", "save" });
        var first = versions.Select(v => v!["number"]!.GetValue<int>()).Min();

        var restored = await Post(admin, $"{url}/versions/{first}/restore");
        restored.Status.Should().Be(HttpStatusCode.OK, restored.Body?.ToJsonString());
        restored.Json["data"]!["monthlyPrice"]!.GetValue<double>().Should().Be(10);
        restored.Json["status"]!.GetValue<string>().Should().Be("changed");

        var activity = (await Get(admin, $"{url}/activity")).Json.AsArray();
        activity.Select(a => a!["action"]!.GetValue<string>()).Should().Contain(new[] { "cms.record.create_publish", "cms.record.save", "cms.record.publish", "cms.record.restore" });
        activity.Should().OnlyContain(a => a!["userEmail"]!.GetValue<string>() == "superadmin@diraco.com");

        // Archive takes it off the website; duplicate makes a draft copy with a free slug.
        var archived = await Post(admin, $"{url}/archive");
        archived.Json["status"]!.GetValue<string>().Should().Be("archived");
        (await Get(visitor, $"/api/v1/cms/public/{plans}/{id}")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Put(admin, url, new { data = new { monthlyPrice = 1 } })).Status.Should().Be(HttpStatusCode.Conflict);
        (await Post(admin, $"{url}/unarchive")).Json["status"]!.GetValue<string>().Should().Be("draft");

        var copy = await Post(admin, $"{url}/duplicate");
        copy.Status.Should().Be(HttpStatusCode.Created);
        copy.Json["slug"]!.GetValue<string>().Should().Be("versioned-copy");
        copy.Json["status"]!.GetValue<string>().Should().Be("draft");
    }

    [Fact]
    public async Task Editing_locks_keep_two_people_from_overwriting_each_other()
    {
        var admin = await As("superadmin@diraco.com");
        var editor = await As("editor@diraco.com");
        var (_, plans) = await CreateInsuranceCollections(admin, "locks");
        var id = (await CreatePlan(admin, plans, "Locked", 5))["id"]!.GetValue<string>();
        var url = $"/api/v1/cms/collections/{plans}/records/{id}";

        var locked = await Post(admin, $"{url}/lock");
        locked.Status.Should().Be(HttpStatusCode.OK, locked.Body?.ToJsonString());
        locked.Json["isMine"]!.GetValue<bool>().Should().BeTrue();

        var blocked = await Put(editor, url, new { data = new { monthlyPrice = 6 } });
        blocked.Status.Should().Be(HttpStatusCode.Conflict);
        blocked.ErrorCode.Should().Be("LOCKED");
        (await Get(editor, url)).Json["lock"]!["userEmail"]!.GetValue<string>().Should().Be("superadmin@diraco.com");

        (await Delete(admin, $"{url}/lock")).Status.Should().Be(HttpStatusCode.NoContent);
        (await Put(editor, url, new { data = new { monthlyPrice = 6 } })).Status.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Bulk_actions_report_each_record_and_scheduled_records_are_published_when_due()
    {
        var admin = await As("superadmin@diraco.com");
        var (_, plans) = await CreateInsuranceCollections(admin, "bulk");
        var ids = new List<string>();
        for (var i = 1; i <= 3; i++) ids.Add((await CreatePlan(admin, plans, $"Bulk {i}", i))["id"]!.GetValue<string>());

        var bulk = await Post(admin, $"/api/v1/cms/collections/{plans}/records/bulk", new { ids = ids.Concat(new[] { Guid.NewGuid().ToString() }), action = "publish" });
        bulk.Status.Should().Be(HttpStatusCode.OK, bulk.Body?.ToJsonString());
        bulk.Json["succeeded"]!.GetValue<int>().Should().Be(3);
        bulk.Json["failed"]!.GetValue<int>().Should().Be(1);

        var set = await Post(admin, $"/api/v1/cms/collections/{plans}/records/bulk", new { ids, action = "set", field = "coverage", value = "basic" });
        set.Json["succeeded"]!.GetValue<int>().Should().Be(3);
        var basic = await Get(admin, $"/api/v1/cms/collections/{plans}/records?filter={Filter(new { field = "coverage", op = "equals", value = "basic" })}");
        basic.Json["total"]!.GetValue<int>().Should().Be(3);

        var scheduledId = (await CreatePlan(admin, plans, "Later", 9))["id"]!.GetValue<string>();
        var at = DateTime.UtcNow.AddHours(2);
        var meta = await Patch(admin, $"/api/v1/cms/collections/{plans}/records/{scheduledId}/meta", new { scheduledPublishAt = at });
        meta.Status.Should().Be(HttpStatusCode.OK, meta.Body?.ToJsonString());
        (await Get(admin, $"/api/v1/cms/collections/{plans}/records?status=scheduled")).Json["total"]!.GetValue<int>().Should().Be(1);
        (await Patch(admin, $"/api/v1/cms/collections/{plans}/records/{scheduledId}/meta", new { scheduledPublishAt = DateTime.UtcNow.AddHours(-1) }))
            .Status.Should().Be(HttpStatusCode.BadRequest);

        using (var scope = _factory.Services.CreateScope())
        {
            var records = scope.ServiceProvider.GetRequiredService<CmsRecordService>();
            (await records.PublishDueAsync(DateTime.UtcNow, CancellationToken.None)).Should().Be(0);
            (await records.PublishDueAsync(at.AddMinutes(1), CancellationToken.None)).Should().BeGreaterThanOrEqualTo(1);
        }
        var after = await Get(admin, $"/api/v1/cms/collections/{plans}/records/{scheduledId}");
        after.Json["status"]!.GetValue<string>().Should().Be("published");
        after.Json["scheduledPublishAtUtc"].Should().BeNull();
    }

    // ------------------------------------------------------------------ Permissions

    [Fact]
    public async Task Permissions_are_enforced_by_the_api_per_role_collection_field_and_record()
    {
        var admin = await As("superadmin@diraco.com");
        var (_, plans) = await CreateInsuranceCollections(admin, "perm");
        await CreatePlan(admin, plans, "Open Plan", 20, available: true);
        await CreatePlan(admin, plans, "Hidden Plan", 30, available: false);

        // The default editor role works with content but can't design collections or manage roles.
        var editor = await As("editor@diraco.com");
        (await Post(editor, "/api/v1/cms/collections", new { name = "Sneaky", fields = new[] { new { name = "x", type = "text" } } }))
            .Status.Should().Be(HttpStatusCode.Forbidden);
        (await Get(editor, "/api/v1/cms/roles")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Get(editor, $"/api/v1/cms/collections/{plans}/records")).Json["total"]!.GetValue<int>().Should().Be(2);
        var registry = (await Get(editor, "/api/v1/cms/registry")).Json;
        registry["roles"]!.AsArray().Select(r => r!.GetValue<string>()).Should().Equal("editor");
        registry["navigation"]!.AsArray().Select(n => n!["path"]!.GetValue<string>()).Should().Contain("/data").And.NotContain("/security/roles");

        // A listener has no access until a role is assigned.
        var listener = await As("listener@diraco.com");
        (await Get(listener, $"/api/v1/cms/collections/{plans}/records")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Get(listener, "/api/v1/cms/collections")).Json.AsArray().Should().BeEmpty();

        // A custom role: read this collection only, available plans only, without the annual price.
        var role = await Post(admin, "/api/v1/cms/roles", new
        {
            name = $"Plan reader {plans}",
            permissions = new
            {
                rules = new object[]
                {
                    new
                    {
                        resource = $"collection:{plans}",
                        actions = new[] { "read" },
                        conditions = new[] { new { field = "available", op = "equals", value = true } },
                        denyRead = new[] { "annualPrice" }
                    }
                }
            }
        });
        role.Status.Should().Be(HttpStatusCode.Created, role.Body?.ToJsonString());
        var roleKey = role.Json["key"]!.GetValue<string>();

        var users = (await Get(admin, "/api/v1/cms/access/users?q=listener@diraco.com")).Json.AsArray();
        var listenerId = users.Single()!["userId"]!.GetValue<string>();
        var assigned = await Put(admin, $"/api/v1/cms/access/users/{listenerId}", new { roles = new[] { roleKey } });
        assigned.Status.Should().Be(HttpStatusCode.OK, assigned.Body?.ToJsonString());

        var listenerNow = await As("listener@diraco.com");
        var visible = await Get(listenerNow, $"/api/v1/cms/collections/{plans}/records");
        visible.Status.Should().Be(HttpStatusCode.OK, visible.Body?.ToJsonString());
        visible.Json["items"]!.AsArray().Select(i => i!["title"]!.GetValue<string>()).Should().Equal("Open Plan");
        visible.Json["items"]![0]!["data"]!["annualPrice"].Should().BeNull();
        visible.Json["items"]![0]!["data"]!["monthlyPrice"]!.GetValue<double>().Should().Be(20);

        var openId = visible.Json["items"]![0]!["id"]!.GetValue<string>();
        (await Put(listenerNow, $"/api/v1/cms/collections/{plans}/records/{openId}", new { data = new { monthlyPrice = 1 } }))
            .Status.Should().Be(HttpStatusCode.Forbidden);
        (await Post(listenerNow, $"/api/v1/cms/collections/{plans}/records", new { data = new { planName = "Mine", monthlyPrice = 1 } }))
            .Status.Should().Be(HttpStatusCode.Forbidden);

        // Filtering on a hidden field can't be used to guess its values.
        (await Get(listenerNow, $"/api/v1/cms/collections/{plans}/records?filter={Filter(new { field = "annualPrice", op = "gt", value = 0 })}"))
            .Status.Should().Be(HttpStatusCode.BadRequest);

        // Only super administrators can hand out administrator roles.
        var admin2 = await As("admin@diraco.com");
        (await Put(admin2, $"/api/v1/cms/access/users/{listenerId}", new { roles = new[] { "administrator" } })).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Post(admin2, "/api/v1/cms/roles", new { name = "Everything", permissions = new { all = true } })).Status.Should().Be(HttpStatusCode.BadRequest);

        // Built-in roles stay; custom roles can be removed.
        var roles = (await Get(admin, "/api/v1/cms/roles")).Json.AsArray();
        var superRole = roles.Single(r => r!["key"]!.GetValue<string>() == "super-admin")!;
        (await Delete(admin, $"/api/v1/cms/roles/{superRole["id"]}")).Status.Should().Be(HttpStatusCode.Conflict);
        (await Delete(admin, $"/api/v1/cms/roles/{role.Json["id"]}")).Status.Should().Be(HttpStatusCode.NoContent);
        (await Get(await As("listener@diraco.com"), $"/api/v1/cms/collections/{plans}/records")).Status.Should().Be(HttpStatusCode.Forbidden);
    }

    // ------------------------------------------------------------------ Modules and migrations

    [Fact]
    public async Task Search_across_collections_finds_only_records_the_user_may_read()
    {
        var admin = await As("superadmin@diraco.com");
        var (_, plans) = await CreateInsuranceCollections(admin, "search");
        await CreatePlan(admin, plans, "Zephyr Open", 20, available: true);
        await CreatePlan(admin, plans, "Zephyr Closed", 30, available: false);

        var all = (await Get(admin, "/api/v1/cms/search?q=zephyr")).Json.AsArray();
        all.Where(h => h!["collection"]!.GetValue<string>() == plans).Select(h => h!["title"]!.GetValue<string>())
            .Should().BeEquivalentTo("Zephyr Open", "Zephyr Closed");
        all.First()!["collectionName"]!.GetValue<string>().Should().Be("Insurance plans");
        (await Get(admin, "/api/v1/cms/search?q=z")).Json.AsArray().Should().BeEmpty("one letter is too short to search");

        // Without a role nothing matches; the call itself is allowed for any signed-in user.
        var listener = await As("listener@diraco.com");
        var none = await Get(listener, "/api/v1/cms/search?q=zephyr");
        none.Status.Should().Be(HttpStatusCode.OK);
        none.Json.AsArray().Should().BeEmpty();
        (await Get(_factory.CreateClient(), "/api/v1/cms/search?q=zephyr")).Status.Should().Be(HttpStatusCode.Unauthorized);

        // A role that may read available plans only finds just those.
        var role = await Post(admin, "/api/v1/cms/roles", new
        {
            name = $"Open plans {plans}",
            permissions = new
            {
                rules = new object[]
                {
                    new { resource = $"collection:{plans}", actions = new[] { "read" }, conditions = new[] { new { field = "available", op = "equals", value = true } } }
                }
            }
        });
        role.Status.Should().Be(HttpStatusCode.Created, role.Body?.ToJsonString());
        var listenerId = (await Get(admin, "/api/v1/cms/access/users?q=listener@diraco.com")).Json.AsArray().Single()!["userId"]!.GetValue<string>();
        (await Put(admin, $"/api/v1/cms/access/users/{listenerId}", new { roles = new[] { role.Json["key"]!.GetValue<string>() } }))
            .Status.Should().Be(HttpStatusCode.OK);

        var found = (await Get(listener, "/api/v1/cms/search?q=zephyr")).Json.AsArray();
        found.Select(h => h!["title"]!.GetValue<string>()).Should().Equal("Zephyr Open");

        (await Put(admin, $"/api/v1/cms/access/users/{listenerId}", new { roles = Array.Empty<string>() })).Status.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Modules_can_be_configured_and_disabled_but_required_modules_stay_on()
    {
        var admin = await As("superadmin@diraco.com");
        var modules = (await Get(admin, "/api/v1/cms/modules")).Json.AsArray();
        modules.Select(m => m!["key"]!.GetValue<string>()).Should().Contain(new[] { "core", "security", "data" });

        (await Patch(admin, "/api/v1/cms/modules/core", new { enabled = false })).Status.Should().Be(HttpStatusCode.Conflict);
        (await Patch(admin, "/api/v1/cms/modules/data", new { config = new { lockMinutes = 999 } })).Status.Should().Be(HttpStatusCode.BadRequest);
        var configured = await Patch(admin, "/api/v1/cms/modules/data", new { config = new { lockMinutes = 5 } });
        configured.Status.Should().Be(HttpStatusCode.OK, configured.Body?.ToJsonString());
        configured.Json["config"]!["lockMinutes"]!.GetValue<double>().Should().Be(5);

        (await Patch(admin, "/api/v1/cms/modules/data", new { enabled = false })).Json["enabled"]!.GetValue<bool>().Should().BeFalse();
        var off = await Get(admin, "/api/v1/cms/collections");
        off.Status.Should().Be(HttpStatusCode.NotFound);
        off.ErrorCode.Should().Be("MODULE_DISABLED");
        (await Get(admin, "/api/v1/cms/registry")).Json["navigation"]!.AsArray().Select(n => n!["path"]!.GetValue<string>()).Should().NotContain("/data");
        (await Patch(admin, "/api/v1/cms/modules/data", new { enabled = true })).Json["enabled"]!.GetValue<bool>().Should().BeTrue();
        (await Get(admin, "/api/v1/cms/collections")).Status.Should().Be(HttpStatusCode.OK);

        var editor = await As("editor@diraco.com");
        (await Get(editor, "/api/v1/cms/modules")).Status.Should().Be(HttpStatusCode.Forbidden);

        var migrations = (await Get(admin, "/api/v1/cms/migrations")).Json.AsArray();
        migrations.Select(m => m!["id"]!.GetValue<string>()).Should().Contain("20261210_01_cms_core");
    }
}
