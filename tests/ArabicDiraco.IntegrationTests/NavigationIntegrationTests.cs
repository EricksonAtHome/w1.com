using System.Net;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Infrastructure.Persistence;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

/// <summary>
/// The menu bar and footer shared by every DIRACO website: only administrators change it, each site sees only the links
/// shown on it, and links to the main website get its address on product sites.
/// </summary>
public class NavigationIntegrationTests : PlatformApiTestBase
{
    public NavigationIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    private static List<string> Labels(JsonNode? list) => list!.AsArray().Select(l => l!["label"]!.GetValue<string>()).ToList();
    private static string Href(JsonNode nav, string label) =>
        nav["header"]!.AsArray().First(l => l!["label"]!.GetValue<string>() == label)!["href"]!.GetValue<string>();

    private static object Link(string label, string href, bool local = false, string[]? hiddenOn = null, object? labels = null) =>
        new { label, href, local, hiddenOn = hiddenOn ?? Array.Empty<string>(), labels };

    [Fact]
    public async Task Until_saved_sites_get_the_main_sites_links_then_only_administrators_change_it_and_each_site_shows_its_own_links()
    {
        // Before an administrator saves anything, every site gets the links the main website always had.
        var visitor = Factory.CreateClient();
        var before = await Get(visitor, "/api/v1/navigation/public?site=main");
        before.Status.Should().Be(HttpStatusCode.OK, before.Body?.ToJsonString());
        Labels(before.Json["header"]).Should().Equal("About", "Our Investments", "Our Group", "Corporate Strategy", "News", "Markets", "Meetings", "Contact");
        before.Json["footer"]!.AsArray().Select(g => g!["title"]!.GetValue<string>()).Should().Equal("Media", "Explore", "DIRACO");
        Href(before.Json, "News").Should().Be("/news");

        (await Get(visitor, "/api/v1/navigation/public")).Json["site"]!.GetValue<string>().Should().Be("main", "the main website is the default");
        (await Get(visitor, "/api/v1/navigation/public?site=no-such-site")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Get(visitor, "/api/v1/navigation")).Status.Should().Be(HttpStatusCode.Unauthorized);

        var admin = await As("admin@diraco.com");
        var product = await Post(admin, "/api/v1/products", new { key = "nav-shop", name = "DIRACO Shop", description = "Test", host = "nav-shop.diraco.com" });
        product.Status.Should().Be(HttpStatusCode.Created, product.Body?.ToJsonString());

        var editor = await As("editor@diraco.com");
        (await Get(editor, "/api/v1/navigation")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Put(editor, "/api/v1/navigation", new { revision = 0, document = new { header = new[] { Link("Hack", "/x") } } }))
            .Status.Should().Be(HttpStatusCode.Forbidden);

        var current = await Get(admin, "/api/v1/navigation");
        current.Status.Should().Be(HttpStatusCode.OK, current.Body?.ToJsonString());
        current.Json["revision"]!.GetValue<int>().Should().Be(0);
        current.Json["isDefault"]!.GetValue<bool>().Should().BeTrue();
        current.Json["canEdit"]!.GetValue<bool>().Should().BeTrue();
        current.Json["sites"]!.AsArray().Select(s => s!["key"]!.GetValue<string>()).Should().Contain(new[] { "main", "nav-shop" });

        var saved = await Put(admin, "/api/v1/navigation", new
        {
            revision = 0,
            document = new
            {
                mainSiteUrl = "https://Diraco.com/",
                header = new[]
                {
                    Link("About", "/about", labels: new Dictionary<string, string> { ["ar"] = "من نحن", ["en"] = "ignored" }),
                    Link("Shop", "/shop", local: true, hiddenOn: new[] { "main" }),
                    Link("Partner", "https://partner.example.org/offers"),
                    Link("Insurance", "https://nav-shop.diraco.com/"),
                    Link("News", "/news", hiddenOn: new[] { "nav-shop", "unknown-site", "nav-shop" }),
                },
                footer = new[]
                {
                    new { title = "DIRACO", hiddenOn = Array.Empty<string>(), links = new[] { Link("Contact", "/contact"), Link("Mail us", "mailto:info@diraco.com") } },
                    new { title = "Only main", hiddenOn = new[] { "nav-shop" }, links = new[] { Link("Podcasts", "/podcasts") } },
                    new { title = "Empty on main", hiddenOn = Array.Empty<string>(), links = new[] { Link("Shop help", "/help", local: true, hiddenOn: new[] { "main" }) } },
                }
            }
        });
        saved.Status.Should().Be(HttpStatusCode.OK, saved.Body?.ToJsonString());
        saved.Json["revision"]!.GetValue<int>().Should().Be(1);
        saved.Json["isDefault"]!.GetValue<bool>().Should().BeFalse();
        saved.Json["updatedBy"]!.GetValue<string>().Should().Be("admin@diraco.com");
        var doc = saved.Json["document"]!;
        doc["mainSiteUrl"]!.GetValue<string>().Should().Be("https://diraco.com");
        doc["header"]![4]!["hiddenOn"]!.AsArray().Select(s => s!.GetValue<string>()).Should().Equal(new[] { "nav-shop" }, "unknown sites and repeats are dropped");
        doc["header"]![0]!["labels"]!.AsObject().Select(p => p.Key).Should().Equal(new[] { "ar" }, "English is the label itself");
        doc["header"]!.AsArray().Select(l => l!["id"]!.GetValue<string>()).Should().OnlyHaveUniqueItems().And.NotContain("");

        var anonymous = Factory.CreateClient();
        var main = (await Get(anonymous, "/api/v1/navigation/public?site=main")).Json;
        Labels(main["header"]).Should().Equal("About", "Partner", "Insurance", "News");
        Href(main, "About").Should().Be("/about");
        main["header"]![1]!["external"]!.GetValue<bool>().Should().BeTrue("partner.example.org is not a DIRACO site");
        main["header"]![2]!["external"]!.GetValue<bool>().Should().BeFalse("a product's domain is part of DIRACO");
        main["footer"]!.AsArray().Select(g => g!["title"]!.GetValue<string>()).Should().Equal(new[] { "DIRACO", "Only main" }, "a group with nothing to show is left out");

        var shop = (await Get(anonymous, "/api/v1/navigation/public?site=NAV-SHOP")).Json;
        Labels(shop["header"]).Should().Equal("About", "Shop", "Partner", "Insurance");
        Href(shop, "About").Should().Be("https://diraco.com/about", "pages of the main website get its address on a product's site");
        Href(shop, "Shop").Should().Be("/shop", "a local link stays on the product's own domain");
        shop["footer"]!.AsArray().Select(g => g!["title"]!.GetValue<string>()).Should().Equal("DIRACO", "Empty on main");
        shop["footer"]![0]!["links"]![1]!["href"]!.GetValue<string>().Should().Be("mailto:info@diraco.com");
        shop["mainSiteUrl"]!.GetValue<string>().Should().Be("https://diraco.com", "product sites link \"Part of DIRACO\" to the main website");

        var arabic = (await Get(anonymous, "/api/v1/navigation/public?site=main&lang=ar")).Json;
        Labels(arabic["header"]).Should().Equal("من نحن", "Partner", "Insurance", "News");

        // A save based on an older revision is refused, so two administrators don't overwrite each other.
        var stale = await Put(admin, "/api/v1/navigation", new { revision = 0, document = new { header = new[] { Link("Old", "/old") } } });
        stale.Status.Should().Be(HttpStatusCode.Conflict);
        stale.ErrorCode.Should().Be("REVISION_CHANGED");

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
        var audit = await db.AuditLogs.AsNoTracking().Where(a => a.Action == "navigation.update").ToListAsync();
        audit.Should().ContainSingle();
        audit[0].UserEmail.Should().Be("admin@diraco.com");
        audit[0].BeforeJson.Should().Contain("Our Investments", "the default links are what was replaced");
        audit[0].AfterJson.Should().Contain("Partner");
    }

    [Fact]
    public async Task Unsafe_or_incomplete_links_are_refused()
    {
        var admin = await As("superadmin@diraco.com");
        var revision = (await Get(admin, "/api/v1/navigation")).Json["revision"]!.GetValue<int>();
        var bad = await Put(admin, "/api/v1/navigation", new
        {
            revision,
            document = new
            {
                mainSiteUrl = "https://diraco.com/en",
                header = new[]
                {
                    Link("Script", "javascript:alert(1)"),
                    Link("", "/empty-label"),
                    Link("Elsewhere", "//evil.example.org"),
                    Link("Spaces", "/a b"),
                    Link("Ftp", "ftp://files.example.org"),
                },
                footer = new[] { new { title = "", hiddenOn = Array.Empty<string>(), links = Array.Empty<object>() } }
            }
        });
        bad.Status.Should().Be(HttpStatusCode.BadRequest, bad.Body?.ToJsonString());
        var details = bad.Json["error"]!["details"]!.AsObject().Select(p => p.Key).ToList();
        details.Should().Contain(new[]
        {
            "mainSiteUrl", "header[0].href", "header[1].label", "header[2].href", "header[3].href", "header[4].href", "footer[0].title"
        });
        (await Get(admin, "/api/v1/navigation")).Json["revision"]!.GetValue<int>().Should().Be(revision, "nothing was saved");
    }
}
