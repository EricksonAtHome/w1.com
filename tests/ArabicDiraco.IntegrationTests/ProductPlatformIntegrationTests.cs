using System.Collections.Concurrent;
using System.Net;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Products;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

/// <summary>A domain check that answers from a table instead of the network.</summary>
public sealed class FakeProductDomainProbe : IProductDomainProbe
{
    public ConcurrentDictionary<string, ProductDomainProbeResult> Answers { get; } = new(StringComparer.Ordinal);

    public Task<ProductDomainProbeResult> ProbeAsync(string host, CancellationToken ct) =>
        Task.FromResult(Answers.TryGetValue(host, out var r)
            ? r
            : new ProductDomainProbeResult(false, false, null, "The host has no DNS record yet.", ProductSslStatuses.Unknown, null, null));
}

/// <summary>The API with the fake domain check and the platform domains of the tests.</summary>
public sealed class ProductsWebApplicationFactory : CustomWebApplicationFactory
{
    public FakeProductDomainProbe Probe { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IProductDomainProbe>();
            services.AddSingleton<IProductDomainProbe>(Probe);
            services.RemoveAll<ProductOptions>();
            services.AddSingleton(new ProductOptions
            {
                PlatformDomains = new() { "diraco.com", "diraco.ae" },
                ReservedHosts = new() { "api.diraco.com", "auth.diraco.com" },
                PortalTarget = "portal.diraco.com",
                MaxDomainsPerProduct = 3
            });
        });
    }
}

/// <summary>
/// Products phases 1–2 over HTTP: the product registry, the domain registry, resolving hosts for the portal, domain
/// checks, and the permission engine and audit trail applied to products.
/// </summary>
public class ProductPlatformIntegrationTests : PlatformApiTestBase, IClassFixture<ProductsWebApplicationFactory>
{
    private readonly ProductsWebApplicationFactory _products;

    public ProductPlatformIntegrationTests(ProductsWebApplicationFactory factory) : base(factory) => _products = factory;

    private static async Task<JsonNode> CreateProduct(HttpClient admin, string key, string? host = null, string? name = null)
    {
        var r = await Post(admin, "/api/v1/products", new { key, name = name ?? $"DIRACO {key}", description = "Test product", host });
        r.Status.Should().Be(HttpStatusCode.Created, r.Body?.ToJsonString());
        return r.Json;
    }

    /// <summary>Going live needs the company that runs the product: create one for the product and link it.</summary>
    private static async Task GiveLegalEntity(HttpClient admin, string productKey)
    {
        var key = $"le-{productKey}";
        var entity = await Post(admin, "/api/v1/legal-entities", new
        {
            key, name = $"DIRACO {productKey} company", legalName = $"DIRACO {productKey} FZ-LLC", countryCode = "AE",
            functionalCurrency = "AED", fiscalYearStartMonth = 1, timeZone = "Asia/Dubai"
        });
        entity.Status.Should().Be(HttpStatusCode.Created, entity.Body?.ToJsonString());
        var linked = await Send(admin, HttpMethod.Patch, $"/api/v1/products/{productKey}", new { legalEntityKey = key });
        linked.Status.Should().Be(HttpStatusCode.OK, linked.Body?.ToJsonString());
    }

    private static async Task<JsonNode> AuditDetail(HttpClient admin, JsonNode item)
    {
        var r = await Get(admin, $"/api/v1/cms/audit/{item["id"]!.GetValue<string>()}");
        r.Status.Should().Be(HttpStatusCode.OK, r.Body?.ToJsonString());
        return r.Json;
    }

    private static string DomainId(JsonNode product, string host) =>
        product["domains"]!.AsArray().First(d => d!["host"]!.GetValue<string>() == host)!["id"]!.GetValue<string>();

    [Fact]
    public async Task A_product_is_created_with_a_normalised_primary_domain_and_checked_input()
    {
        var admin = await As("superadmin@diraco.com");

        var product = await CreateProduct(admin, "insure-a", "HTTPS://Insure-A.Diraco.COM:443/welcome?x=1", "DIRACO Insurance");
        product["status"]!.GetValue<string>().Should().Be("draft");
        var domain = product["domains"]!.AsArray().Single()!;
        domain["host"]!.GetValue<string>().Should().Be("insure-a.diraco.com");
        domain["isPrimary"]!.GetValue<bool>().Should().BeTrue();
        domain["kind"]!.GetValue<string>().Should().Be("platform");
        product["settings"]!["defaultLanguage"]!.GetValue<string>().Should().Be("en", "settings get their defaults");
        product["access"]!["canPublish"]!.GetValue<bool>().Should().BeTrue();

        // Identifier: format, reserved words, uniqueness.
        (await Post(admin, "/api/v1/products", new { key = "Insure A", name = "X" })).Json["error"]!["details"]!["key"].Should().NotBeNull();
        (await Post(admin, "/api/v1/products", new { key = "admin", name = "Admin" })).Json["error"]!["details"]!["key"]!.GetValue<string>().Should().Contain("reserved");
        (await Post(admin, "/api/v1/products", new { key = "insure-a", name = "Again" })).Json["error"]!["details"]!["key"]!.GetValue<string>().Should().Contain("already");

        // Hosts: platform hosts, hosts of another product, IP addresses and local names are refused.
        (await Post(admin, "/api/v1/products", new { key = "insure-b", name = "B", host = "api.diraco.com" }))
            .Json["error"]!["details"]!["host"]!.GetValue<string>().Should().Contain("platform");
        (await Post(admin, "/api/v1/products", new { key = "insure-b", name = "B", host = "insure-a.diraco.com." }))
            .Json["error"]!["details"]!["host"]!.GetValue<string>().Should().Contain("DIRACO Insurance");
        (await Post(admin, "/api/v1/products", new { key = "insure-b", name = "B", host = "10.0.0.1" }))
            .Json["error"]!["details"]!["host"]!.GetValue<string>().Should().Contain("IP address");
        (await Post(admin, "/api/v1/products", new { key = "insure-b", name = "B", host = "insure.localhost" }))
            .Json["error"]!["details"]!["host"]!.GetValue<string>().Should().Contain("development");
        (await Get(admin, "/api/v1/products/insure-b")).Status.Should().Be(HttpStatusCode.NotFound, "nothing was created by refused requests");

        // A custom domain, and the limit per product.
        var withCustom = await Post(admin, "/api/v1/products/insure-a/domains", new { host = "www.insure-example.ae", redirectToPrimary = true });
        withCustom.Status.Should().Be(HttpStatusCode.OK, withCustom.Body?.ToJsonString());
        var custom = withCustom.Json["domains"]!.AsArray().First(d => d!["host"]!.GetValue<string>() == "www.insure-example.ae")!;
        custom["kind"]!.GetValue<string>().Should().Be("custom");
        custom["isPrimary"]!.GetValue<bool>().Should().BeFalse();
        custom["redirectToPrimary"]!.GetValue<bool>().Should().BeTrue();
        (await Post(admin, "/api/v1/products/insure-a/domains", new { host = "insure-a.diraco.ae" })).Status.Should().Be(HttpStatusCode.OK);
        (await Post(admin, "/api/v1/products/insure-a/domains", new { host = "insure-a2.diraco.ae" }))
            .Json["error"]!["details"]!["host"]!.GetValue<string>().Should().Contain("at most 3");

        // Settings are validated by the field engine and checked together.
        var bad = await Send(admin, HttpMethod.Patch, "/api/v1/products/insure-a", new
        {
            settings = new { defaultLanguage = "fr", analyticsProvider = "plausible", ogImageUrl = "http://img.example.com/a.png" }
        });
        bad.Status.Should().Be(HttpStatusCode.BadRequest);
        var details = bad.Json["error"]!["details"]!.AsObject();
        details.Select(p => p.Key).Should().Contain(new[] { "settings.defaultLanguage", "settings.analyticsId", "settings.ogImageUrl" });

        var good = await Send(admin, HttpMethod.Patch, "/api/v1/products/insure-a", new
        {
            name = "DIRACO Insurance",
            settings = new { defaultLanguage = "ar", seoTitle = "تأمين ديراكو", supportEmail = "help@diraco.com" }
        });
        good.Status.Should().Be(HttpStatusCode.OK, good.Body?.ToJsonString());
        good.Json["settings"]!["defaultLanguage"]!.GetValue<string>().Should().Be("ar");
        good.Json["settings"]!["supportEmail"]!.GetValue<string>().Should().Be("help@diraco.com");

        // Every change is in the audit trail with before and after.
        var trail = await Audit(admin, "entity=product&pageSize=100");
        var actions = trail.Select(i => i!["action"]!.GetValue<string>()).ToList();
        actions.Should().Contain(new[] { "products.product.create", "products.domain.add", "products.product.update" });
        var update = await AuditDetail(admin, trail.First(i => i!["action"]!.GetValue<string>() == "products.product.update")!);
        update["before"]!.ToJsonString().Should().Contain("\"defaultLanguage\":\"en\"");
        update["after"]!.ToJsonString().Should().Contain("\"defaultLanguage\":\"ar\"");
    }

    [Fact]
    public async Task The_portal_resolves_only_active_domains_of_live_products_and_sees_status_changes_at_once()
    {
        var admin = await As("superadmin@diraco.com");
        var anonymous = Factory.CreateClient();

        (await Post(admin, "/api/v1/products/car-b/status", new { status = "active" })).Status.Should().Be(HttpStatusCode.NotFound);
        await CreateProduct(admin, "car-b", name: "DIRACO Car");
        var noDomain = await Post(admin, "/api/v1/products/car-b/status", new { status = "active" });
        noDomain.Status.Should().Be(HttpStatusCode.BadRequest);
        noDomain.Json["error"]!["message"]!.GetValue<string>().Should().Contain("Add a domain");

        var product = (await Post(admin, "/api/v1/products/car-b/domains", new { host = "car-b.diraco.com" })).Json;
        product["domains"]![0]!["isPrimary"]!.GetValue<bool>().Should().BeTrue("the first domain becomes the primary one");
        product = (await Post(admin, "/api/v1/products/car-b/domains", new { host = "car-b.diraco.ae", redirectToPrimary = true })).Json;
        await Send(admin, HttpMethod.Patch, "/api/v1/products/car-b", new
        {
            maintenanceMessage = "Back at 10:00.",
            settings = new { analyticsProvider = "plausible", analyticsId = "car-b.diraco.com" }
        });

        await GiveLegalEntity(admin, "car-b");

        // A draft is not shown to anyone.
        (await Get(anonymous, "/api/v1/products/resolve?host=car-b.diraco.com")).Status.Should().Be(HttpStatusCode.NotFound);

        var live = await Post(admin, "/api/v1/products/car-b/status", new { status = "active" });
        live.Status.Should().Be(HttpStatusCode.OK, live.Body?.ToJsonString());
        live.Json["launchedAtUtc"].Should().NotBeNull();

        // Host header forms: case, port and trailing dot.
        var resolved = await Get(anonymous, "/api/v1/products/resolve?host=CAR-B.diraco.com.:443");
        resolved.Status.Should().Be(HttpStatusCode.OK, resolved.Body?.ToJsonString());
        resolved.Json["product"]!["key"]!.GetValue<string>().Should().Be("car-b");
        resolved.Json["product"]!["name"]!.GetValue<string>().Should().Be("DIRACO Car");
        resolved.Json["primaryHost"]!.GetValue<string>().Should().Be("car-b.diraco.com");
        resolved.Json["redirect"]!.GetValue<bool>().Should().BeFalse();
        resolved.Json["product"]!["maintenanceMessage"].Should().BeNull("only shown during maintenance");
        resolved.Json["settings"]!["analyticsId"]!.GetValue<string>().Should().Be("car-b.diraco.com");
        resolved.Response.Headers.CacheControl!.NoStore.Should().BeTrue();

        var secondary = await Get(anonymous, "/api/v1/products/resolve?host=car-b.diraco.ae");
        secondary.Json["redirect"]!.GetValue<bool>().Should().BeTrue();
        secondary.Json["primaryHost"]!.GetValue<string>().Should().Be("car-b.diraco.com");

        (await Get(anonymous, "/api/v1/products/resolve?host=unknown.diraco.com")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Get(anonymous, "/api/v1/products/resolve?host=not a host")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Get(anonymous, "/api/v1/products/resolve")).Status.Should().Be(HttpStatusCode.NotFound);

        // Maintenance shows its message; a disabled domain stops resolving; retiring takes the product off every domain.
        (await Post(admin, "/api/v1/products/car-b/status", new { status = "maintenance" })).Status.Should().Be(HttpStatusCode.OK);
        (await Get(anonymous, "/api/v1/products/resolve?host=car-b.diraco.com")).Json["product"]!["maintenanceMessage"]!.GetValue<string>()
            .Should().Be("Back at 10:00.");
        (await Send(admin, HttpMethod.Patch, $"/api/v1/products/car-b/domains/{DomainId(product, "car-b.diraco.ae")}", new { status = "disabled" }))
            .Status.Should().Be(HttpStatusCode.OK);
        (await Get(anonymous, "/api/v1/products/resolve?host=car-b.diraco.ae")).Status.Should().Be(HttpStatusCode.NotFound);

        // The primary domain of a live product can't be removed or disabled; another domain can be made primary.
        (await Delete(admin, $"/api/v1/products/car-b/domains/{DomainId(product, "car-b.diraco.com")}")).ErrorCode.Should().Be("PRIMARY_DOMAIN");
        (await Send(admin, HttpMethod.Patch, $"/api/v1/products/car-b/domains/{DomainId(product, "car-b.diraco.com")}", new { status = "disabled" }))
            .Status.Should().Be(HttpStatusCode.BadRequest);
        (await Send(admin, HttpMethod.Patch, $"/api/v1/products/car-b/domains/{DomainId(product, "car-b.diraco.ae")}", new { isPrimary = true }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "a disabled domain can't become primary");
        (await Send(admin, HttpMethod.Patch, $"/api/v1/products/car-b/domains/{DomainId(product, "car-b.diraco.ae")}", new { status = "active" }))
            .Status.Should().Be(HttpStatusCode.OK);
        var switched = await Send(admin, HttpMethod.Patch, $"/api/v1/products/car-b/domains/{DomainId(product, "car-b.diraco.ae")}", new { isPrimary = true });
        switched.Json["domains"]!.AsArray().Single(d => d!["isPrimary"]!.GetValue<bool>())!["host"]!.GetValue<string>().Should().Be("car-b.diraco.ae");
        (await Get(anonymous, "/api/v1/products/resolve?host=car-b.diraco.com")).Json["primaryHost"]!.GetValue<string>().Should().Be("car-b.diraco.ae");

        // A product that went live can't be deleted, only retired; retired products are not resolved.
        (await Delete(admin, "/api/v1/products/car-b?confirm=car-b")).ErrorCode.Should().Be("PRODUCT_IN_USE");
        (await Post(admin, "/api/v1/products/car-b/status", new { status = "retired" })).Status.Should().Be(HttpStatusCode.OK);
        (await Get(anonymous, "/api/v1/products/resolve?host=car-b.diraco.ae")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Post(admin, "/api/v1/products/car-b/status", new { status = "active" })).Status.Should().Be(HttpStatusCode.BadRequest,
            "a retired product comes back as a draft first");
        (await Post(admin, "/api/v1/products/car-b/status", new { status = "draft" })).Status.Should().Be(HttpStatusCode.OK);

        var statusTrail = await Audit(admin, "action=products.product.status&q=car-b&pageSize=50");
        statusTrail.Should().HaveCount(4, "draft→active→maintenance→retired→draft, and no row for refused changes");
    }

    [Fact]
    public async Task A_draft_that_never_went_live_can_be_deleted_after_typing_its_identifier()
    {
        var admin = await As("superadmin@diraco.com");
        await CreateProduct(admin, "trial-c", "trial-c.diraco.com");

        (await Delete(admin, "/api/v1/products/trial-c")).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Delete(admin, "/api/v1/products/trial-c?confirm=trial")).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Delete(admin, "/api/v1/products/trial-c?confirm=trial-c")).Status.Should().Be(HttpStatusCode.NoContent);
        (await Get(admin, "/api/v1/products/trial-c")).Status.Should().Be(HttpStatusCode.NotFound);

        // Its host is free again, and the identifier can be used again.
        await CreateProduct(admin, "trial-c", "trial-c.diraco.com");
        (await Audit(admin, "action=products.product.delete")).Should().NotBeEmpty();
    }

    [Fact]
    public async Task Domain_checks_record_whether_the_portal_answers_for_the_product_and_the_certificate()
    {
        var admin = await As("superadmin@diraco.com");
        var product = await CreateProduct(admin, "invest-d", "invest-d.diraco.com");
        product = (await Post(admin, "/api/v1/products/invest-d/domains", new { host = "invest-d.example.com" })).Json;
        product = (await Post(admin, "/api/v1/products/invest-d/domains", new { host = "invest-d.diraco.ae" })).Json;
        var expires = DateTime.UtcNow.AddDays(60);

        _products.Probe.Answers["invest-d.diraco.com"] = new(true, true, null, null, ProductSslStatuses.Valid, expires, "R11");
        _products.Probe.Answers["invest-d.example.com"] = new(true, true, "car", null, ProductSslStatuses.Expiring, DateTime.UtcNow.AddDays(5), "R11");
        _products.Probe.Answers["invest-d.diraco.ae"] = new(true, false, null, null, ProductSslStatuses.Invalid, null, null);

        var ok = await Post(admin, $"/api/v1/products/invest-d/domains/{DomainId(product, "invest-d.diraco.com")}/check");
        ok.Status.Should().Be(HttpStatusCode.OK, ok.Body?.ToJsonString());
        ok.Json["checkStatus"]!.GetValue<string>().Should().Be("connected");
        ok.Json["sslStatus"]!.GetValue<string>().Should().Be("valid");
        ok.Json["sslIssuer"]!.GetValue<string>().Should().Be("R11");
        ok.Json["connectedAtUtc"].Should().NotBeNull();

        var wrong = await Post(admin, $"/api/v1/products/invest-d/domains/{DomainId(product, "invest-d.example.com")}/check");
        wrong.Json["checkStatus"]!.GetValue<string>().Should().Be("wrong_product");
        wrong.Json["checkError"]!.GetValue<string>().Should().Contain("car");
        wrong.Json["sslStatus"]!.GetValue<string>().Should().Be("expiring");

        var notPortal = await Post(admin, $"/api/v1/products/invest-d/domains/{DomainId(product, "invest-d.diraco.ae")}/check");
        notPortal.Json["checkStatus"]!.GetValue<string>().Should().Be("not_connected");
        notPortal.Json["checkError"]!.GetValue<string>().Should().Contain("not with the DIRACO portal");

        var list = (await Get(admin, "/api/v1/products")).Json["items"]!.AsArray().Single(p => p!["key"]!.GetValue<string>() == "invest-d")!;
        list["connectedCount"]!.GetValue<int>().Should().Be(1);
        list["problemCount"]!.GetValue<int>().Should().Be(2);

        // The background check visits domains not checked recently, as the system, and records changes only.
        using (var scope = Factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<IApplicationDbContext>();
            foreach (var d in db.ProductDomains.Where(d => d.Host.StartsWith("invest-d."))) d.CheckedAtUtc = DateTime.UtcNow.AddDays(-1);
            await db.SaveChangesAsync(CancellationToken.None);
            _products.Probe.Answers["invest-d.diraco.ae"] = new(true, true, "invest-d", null, ProductSslStatuses.Valid, expires, "R11");
            var count = await ProductService.CheckDueAsync(db, sp.GetRequiredService<ICmsRequestContext>(), _products.Probe,
                sp.GetRequiredService<ProductOptions>(), 100, CancellationToken.None);
            count.Should().BeGreaterThanOrEqualTo(3);
        }
        var after = (await Get(admin, "/api/v1/products/invest-d")).Json["domains"]!.AsArray();
        after.Single(d => d!["host"]!.GetValue<string>() == "invest-d.diraco.ae")!["checkStatus"]!.GetValue<string>().Should().Be("connected");

        var automatic = await Audit(admin, "action=products.domain.check&q=automatic&pageSize=100");
        var hosts = new List<string>();
        foreach (var item in automatic)
        {
            var detail = await AuditDetail(admin, item!);
            detail["item"]!["actorType"]!.GetValue<string>().Should().Be("system");
            hosts.Add(detail["details"]!["host"]!.GetValue<string>());
        }
        hosts.Should().Contain("invest-d.diraco.ae");
        hosts.Should().NotContain("invest-d.diraco.com", "an unchanged result is not written again");
    }

    [Fact]
    public async Task Product_roles_see_and_change_only_their_products_and_going_live_can_need_approval()
    {
        var admin = await As("superadmin@diraco.com");
        await CreateProduct(admin, "finance-e", "finance-e.diraco.com", "DIRACO Finance");
        await GiveLegalEntity(admin, "finance-e");
        await CreateProduct(admin, "business-e", "business-e.diraco.com", "DIRACO Business");

        // Staff without product rules see nothing; another product answers 404, as if it didn't exist.
        var editor = await As("editor@diraco.com");
        (await Get(editor, "/api/v1/products")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Get(editor, "/api/v1/products/finance-e")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Post(editor, "/api/v1/products", new { key = "editor-made", name = "Nope" })).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Get(editor, "/api/v1/cms/registry")).Json["navigation"]!.AsArray().Should().NotContain(n => n!["path"]!.GetValue<string>() == "/products");

        var role = await Post(admin, "/api/v1/cms/roles", new
        {
            name = "Finance product manager",
            permissions = new
            {
                rules = new object[]
                {
                    new { resource = "product:finance-e", actions = new[] { "read", "update", "publish" }, requireApproval = new[] { "publish" } }
                }
            }
        });
        role.Status.Should().Be(HttpStatusCode.Created, role.Body?.ToJsonString());
        var editorId = await UserId(admin, "editor@diraco.com");
        (await Put(admin, $"/api/v1/cms/access/users/{editorId}", new { roles = new[] { role.Json["key"]!.GetValue<string>() } }))
            .Status.Should().Be(HttpStatusCode.OK);

        editor = await As("editor@diraco.com");
        var list = await Get(editor, "/api/v1/products");
        list.Status.Should().Be(HttpStatusCode.OK, list.Body?.ToJsonString());
        list.Json["items"]!.AsArray().Select(p => p!["key"]!.GetValue<string>()).Should().Equal("finance-e");
        list.Json["canCreate"]!.GetValue<bool>().Should().BeFalse();
        (await Get(editor, "/api/v1/products/business-e")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Send(editor, HttpMethod.Patch, "/api/v1/products/business-e", new { name = "Taken over" })).Status.Should().Be(HttpStatusCode.NotFound);

        var registry = (await Get(editor, "/api/v1/cms/registry")).Json;
        registry["navigation"]!.AsArray().Should().Contain(n => n!["path"]!.GetValue<string>() == "/products");
        registry["resources"]!.AsArray().Select(r => r!["key"]!.GetValue<string>()).Should().Contain("product:finance-e").And.NotContain("product:business-e");

        var own = await Get(editor, "/api/v1/products/finance-e");
        own.Json["access"]!["canUpdate"]!.GetValue<bool>().Should().BeTrue();
        own.Json["access"]!["canPublish"]!.GetValue<bool>().Should().BeFalse();
        own.Json["access"]!["canRetire"]!.GetValue<bool>().Should().BeFalse();
        own.Json["access"]!["needsApproval"]!.AsArray().Select(a => a!.GetValue<string>()).Should().Contain("publish");
        (await Send(editor, HttpMethod.Patch, "/api/v1/products/finance-e", new { description = "Loans and repayments." })).Status.Should().Be(HttpStatusCode.OK);
        (await Post(editor, "/api/v1/products/finance-e/status", new { status = "retired" })).Status.Should().Be(HttpStatusCode.Forbidden);

        var direct = await Post(editor, "/api/v1/products/finance-e/status", new { status = "active" });
        direct.Status.Should().Be(HttpStatusCode.Forbidden);
        direct.ErrorCode.Should().Be("APPROVAL_REQUIRED");

        // Asking for something not allowed at all is refused before it reaches anyone.
        (await Post(editor, "/api/v1/cms/approvals", new { operation = "products.delete", input = new { product = "finance-e" }, reason = "x" }))
            .Status.Should().Be(HttpStatusCode.Forbidden);
        (await Post(editor, "/api/v1/cms/approvals", new { operation = "products.status", input = new { product = "business-e", status = "active" }, reason = "x" }))
            .Status.Should().Be(HttpStatusCode.NotFound);

        var request = await Post(editor, "/api/v1/cms/approvals",
            new { operation = "products.status", input = new { product = "finance-e", status = "active" }, reason = "Launch day" });
        request.Status.Should().Be(HttpStatusCode.Created, request.Body?.ToJsonString());
        request.Json["title"]!.GetValue<string>().Should().Contain("DIRACO Finance");
        var approved = await Post(admin, $"/api/v1/cms/approvals/{request.Json["id"]}/approve", new { note = "Go" });
        approved.Json["status"]!.GetValue<string>().Should().Be("executed", approved.Json["error"]?.ToJsonString());

        (await Get(editor, "/api/v1/products/finance-e")).Json["status"]!.GetValue<string>().Should().Be("active");
        var trail = await Audit(admin, $"approvalId={request.Json["id"]}&pageSize=50");
        var statusRow = trail.First(i => i!["action"]!.GetValue<string>() == "products.product.status")!;
        statusRow["userId"]!.GetValue<string>().Should().Be(editorId, "the change runs as the person who asked for it");

        // Clean up the role for other tests in this class.
        (await Put(admin, $"/api/v1/cms/access/users/{editorId}", new { roles = Array.Empty<string>() })).Status.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Products_use_the_content_module_with_a_website_from_the_sites_registry_and_the_module_can_be_switched_off()
    {
        var admin = await As("superadmin@diraco.com");
        var anonymous = Factory.CreateClient();
        await CreateProduct(admin, "home-f", "home-f.diraco.com", "DIRACO Home");
        await GiveLegalEntity(admin, "home-f");

        var catalog = await Get(admin, "/api/v1/products/catalog");
        catalog.Status.Should().Be(HttpStatusCode.OK, catalog.Body?.ToJsonString());
        var content = catalog.Json["modules"]!.AsArray().Single(m => m!["key"]!.GetValue<string>() == "content")!;
        var siteOptions = content["settingsFields"]!.AsArray().Single(f => f!["name"]!.GetValue<string>() == "siteKey")!["options"]!.AsArray()
            .Select(o => o!["value"]!.GetValue<string>()).ToList();
        siteOptions.Should().NotBeEmpty("the website content has at least the DIRACO site");
        catalog.Json["portalTarget"]!.GetValue<string>().Should().Be("portal.diraco.com");

        (await Send(admin, HttpMethod.Patch, "/api/v1/products/home-f", new { modules = new object[] { new { key = "content", settings = new { siteKey = "no-such-site" } } } }))
            .Status.Should().Be(HttpStatusCode.BadRequest);
        (await Send(admin, HttpMethod.Patch, "/api/v1/products/home-f", new { modules = new object[] { new { key = "insurance" } } }))
            .Json["error"]!["details"]!["modules.0.key"].Should().NotBeNull();
        var saved = await Send(admin, HttpMethod.Patch, "/api/v1/products/home-f", new { modules = new object[] { new { key = "content", settings = new { siteKey = siteOptions[0] } } } });
        saved.Status.Should().Be(HttpStatusCode.OK, saved.Body?.ToJsonString());
        saved.Json["modules"]!.AsArray().Single()!["settings"]!["siteKey"]!.GetValue<string>().Should().Be(siteOptions[0]);

        (await Post(admin, "/api/v1/products/home-f/status", new { status = "active" })).Status.Should().Be(HttpStatusCode.OK);
        var resolved = await Get(anonymous, "/api/v1/products/resolve?host=home-f.diraco.com");
        resolved.Json["modules"]!.AsArray().Single()!["key"]!.GetValue<string>().Should().Be("content");
        resolved.Json["modules"]![0]!["settings"]!["siteKey"]!.GetValue<string>().Should().Be(siteOptions[0]);

        // Switching the platform module off stops the registry and the resolver (after the short resolve cache).
        (await Send(admin, HttpMethod.Patch, "/api/v1/cms/modules/products", new { enabled = false })).Status.Should().Be(HttpStatusCode.OK);
        try
        {
            Factory.Services.GetRequiredService<ProductResolveCache>().Clear();
            (await Get(admin, "/api/v1/products")).ErrorCode.Should().Be("MODULE_DISABLED");
            (await Get(anonymous, "/api/v1/products/resolve?host=home-f.diraco.com")).Status.Should().Be(HttpStatusCode.NotFound);
            (await Get(admin, "/api/v1/cms/registry")).Json["navigation"]!.AsArray().Should().NotContain(n => n!["path"]!.GetValue<string>() == "/products");
        }
        finally
        {
            (await Send(admin, HttpMethod.Patch, "/api/v1/cms/modules/products", new { enabled = true })).Status.Should().Be(HttpStatusCode.OK);
        }
        (await Get(admin, "/api/v1/products")).Status.Should().Be(HttpStatusCode.OK);
    }
}
