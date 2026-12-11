using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Infrastructure.Persistence;
using Xunit;

namespace ArabicDiraco.UnitTests;

/// <summary>
/// DIRACO is an international investment company and holding group, not an insurance company.
/// The starting content must say so, and sites created with the earlier (insurance) content are corrected.
/// </summary>
public class DiracoIdentityTests
{
    private static ArabicDiracoDbContext NewDb() =>
        new(new DbContextOptionsBuilder<ArabicDiracoDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static string AllContent(ArabicDiracoDbContext db) => string.Join("\n",
        db.Sites.ToList().Select(s => string.Join("|", s.Tagline, s.FooterText, s.LegalNotice, s.DefaultSeoTitle, s.DefaultSeoDescription, s.NavigationJson, s.FooterLinksJson, s.TranslationsJson))
            .Concat(db.SitePages.ToList().Select(p => string.Join("|", p.Slug, p.Title, p.Kicker, p.Summary, p.SeoTitle, p.SeoDescription, p.SectionsJson, p.TranslationsJson)))
            .Concat(db.SiteEntries.ToList().Select(e => string.Join("|", e.Slug, e.Title, e.Kicker, e.Summary, e.Body, e.Link, e.TranslationsJson))));

    [Fact]
    public async Task Starting_content_presents_an_investment_company_without_insurance_wording()
    {
        using var db = NewDb();
        await DiracoSiteSeeder.SeedAsync(db);

        var content = AllContent(db);
        content.Should().NotContainEquivalentOf("insur");
        content.Should().NotContain("تأمين");
        content.Should().NotContain("/images/home-hero.jpg", "the family photo was insurance imagery");
        (await DiracoSiteUpgrade.FindOutdatedWording(db)).Should().BeEmpty();

        var site = db.Sites.Single();
        site.Tagline.Should().Be("International investment company and holding group");
        DiracoSiteSeeder.Labels(site.NavigationJson).Should().Be("About|Our Investments|Our Group|Corporate Strategy|News|Contact");

        var home = db.SitePages.Single(p => p.Slug == "home");
        home.Title.Should().Be("Building Value Through Strategic Investments");
        home.Summary.Should().Be("DIRACO is an international investment company focused on business ownership, strategic investments and long-term corporate growth.");
        var hero = JsonNode.Parse(home.SectionsJson)![0]!;
        hero["type"]!.GetValue<string>().Should().Be("hero");
        hero["buttonLabel"]!.GetValue<string>().Should().Be("Explore Our Investments");
        hero["buttonHref"]!.GetValue<string>().Should().Be("/investments");
        hero["linkLabel"]!.GetValue<string>().Should().Be("About DIRACO");
        hero["linkHref"]!.GetValue<string>().Should().Be("/about");

        db.SiteEntries.Select(e => e.Title).Should().BeEquivalentTo(new[]
        {
            "Corporate Holdings", "Strategic Investments", "Private Investments",
            "Business Acquisitions", "Corporate Development", "Asset & Investment Management",
        });
    }

    [Fact]
    public async Task Starting_content_claims_no_regulated_services_or_invented_figures()
    {
        using var db = NewDb();
        await DiracoSiteSeeder.SeedAsync(db);

        var content = AllContent(db);
        content.Should().NotContainEquivalentOf("licensed");
        content.Should().NotContainEquivalentOf("regulated by");
        content.Should().NotMatchRegex(@"\d+\s*(%|million|billion|bn)", "no financial figures or performance claims are invented");
        db.SiteEntries.Should().OnlyContain(e => e.Collection == "divisions", "no portfolio companies, subsidiaries or people are invented");
    }

    [Fact]
    public async Task Old_insurance_site_is_corrected_once_and_editor_changes_are_kept()
    {
        using var db = NewDb();
        var site = LegacySite(db);
        Page(db, site, "home", "Your World. Your Protection.", "hero,collection,text,split,text,collection,collection,collection,collection,cta", heroImage: true);
        Page(db, site, "about", "About us (edited)", "text,text,cards,collection,cards,collection");
        Page(db, site, "businesses", "Our Businesses", "collection,notice");
        Page(db, site, "investments", "Investments", "text,collection,text,text,cta");
        Page(db, site, "insurance", "Insurance (edited)", "notice,text");
        Page(db, site, "corporate/group-structure", "Group structure", "collection,collection");
        Page(db, site, "contact", "Contact", "contacts,contactDetails");
        Entry(db, site, "divisions", "holdings", "DIRACO Holdings");
        Entry(db, site, "divisions", "investments", "DIRACO Investments");
        Entry(db, site, "divisions", "insurance", "DIRACO Insurance");
        Entry(db, site, "subsidiaries", "acme", "Acme Insurance Ltd");
        await db.SaveChangesAsync();

        await DiracoSiteSeeder.SeedAsync(db);

        var corrected = db.Sites.Single();
        corrected.FooterText.Should().Be(DiracoSiteSeeder.FooterText);
        corrected.LegalNotice.Should().NotContainEquivalentOf("insurance");
        DiracoSiteSeeder.Labels(corrected.NavigationJson).Should().Be("About|Our Investments|Our Group|Corporate Strategy|News|Contact");
        corrected.TranslationsJson.Should().Contain("استثماراتنا").And.NotContain("التأمين");

        var home = db.SitePages.Single(p => p.Slug == "home");
        home.Title.Should().Be("Building Value Through Strategic Investments");
        home.SectionsJson.Should().NotContain(DiracoSiteUpgrade.LegacyHeroImage);
        home.TranslationsJson.Should().Contain("نبني القيمة");
        db.SitePages.Single(p => p.Slug == "investments").Title.Should().Be("Our Investments");
        db.SitePages.Single(p => p.Slug == "about").Title.Should().Be("About us (edited)", "edited pages are left to the editor");

        db.SitePages.Single(p => p.Slug == "insurance").IsPublished.Should().BeFalse("the Insurance page goes offline even when edited");
        db.SitePages.Single(p => p.Slug == "businesses").IsPublished.Should().BeFalse();
        db.SitePages.Single(p => p.Slug == "corporate/group-structure").IsPublished.Should().BeFalse();
        db.SitePages.Where(p => p.IsPublished).Select(p => p.Slug).Should().Contain(new[] { "group", "strategy" });

        var divisions = db.SiteEntries.Where(e => e.Collection == "divisions").ToList();
        divisions.Single(e => e.Slug == "holdings").Title.Should().Be("Corporate Holdings");
        divisions.Single(e => e.Slug == "insurance").IsPublished.Should().BeFalse();
        divisions.Single(e => e.Slug == "investments").IsPublished.Should().BeFalse();
        divisions.Where(e => e.IsPublished).Should().HaveCount(6);

        (await DiracoSiteUpgrade.FindOutdatedWording(db)).Should().BeEquivalentTo(new[] { "subsidiaries entry 'acme'" },
            "content written by editors is reported, not changed");

        // A second start changes nothing.
        var pages = db.SitePages.Count();
        var entries = db.SiteEntries.Count();
        await DiracoSiteSeeder.SeedAsync(db);
        db.SitePages.Count().Should().Be(pages);
        db.SiteEntries.Count().Should().Be(entries);
    }

    [Fact]
    public async Task Edited_menu_keeps_its_items_without_the_insurance_link()
    {
        using var db = NewDb();
        var site = LegacySite(db);
        site.NavigationJson = """[{"label":"Home","href":"/"},{"label":"Insurance","href":"/insurance"},{"label":"Businesses","href":"/businesses"}]""";
        site.TranslationsJson = """{"ar":{"name":"درعكو","navigation":[{"label":"الرئيسية"},{"label":"التأمين"},{"label":"أعمالنا"}]}}""";
        Page(db, site, "insurance", "Insurance", "notice,text,collection,text,text");
        await db.SaveChangesAsync();

        await DiracoSiteSeeder.SeedAsync(db);

        var corrected = db.Sites.Single();
        var links = JsonNode.Parse(corrected.NavigationJson)!.AsArray();
        links.Select(l => l!["href"]!.GetValue<string>()).Should().Equal("/", "/group");
        var arabic = JsonNode.Parse(corrected.TranslationsJson)!["ar"]!["navigation"]!.AsArray();
        arabic.Select(l => l!["label"]!.GetValue<string>()).Should().Equal("الرئيسية", "أعمالنا");
    }

    // ------------------------------------------------------------------ The earlier starting content

    private static Site LegacySite(ArabicDiracoDbContext db)
    {
        var site = new Site
        {
            Key = "diraco",
            Name = "DIRACO",
            Tagline = "International holding and investment group",
            FooterText = "DIRACO is an international holding and investment group with interests in corporate ownership, investments and insurance.",
            LegalNotice = "Insurance products and services are provided only by group companies that hold the required authorisation in the jurisdictions where they operate. DIRACO as the holding company does not itself provide insurance products.",
            DefaultSeoTitle = "DIRACO | International holding and investment group",
            DefaultSeoDescription = "DIRACO is an international holding and investment group with interests in corporate ownership, investments and insurance.",
            NavigationJson = Links("About", "Our Businesses", "Investments", "Insurance", "Corporate", "News", "Contact"),
            FooterLinksJson = Links("Governance", "Group structure", "Legal information", "Corporate responsibility", "Contact"),
            TranslationsJson = """{"ar":{"name":"درعكو","footerText":"… والتأمين.","navigation":[{"label":"من نحن"},{"label":"أعمالنا"},{"label":"الاستثمارات"},{"label":"التأمين"},{"label":"الشركة"},{"label":"الأخبار"},{"label":"اتصل بنا"}]}}""",
        };
        db.Sites.Add(site);
        return site;
    }

    private static string Links(params string[] labels) =>
        new JsonArray(labels.Select(l => (JsonNode)new JsonObject { ["label"] = l, ["href"] = "/" + l.ToLowerInvariant().Replace(' ', '-') }).ToArray()).ToJsonString();

    private static void Page(ArabicDiracoDbContext db, Site site, string slug, string title, string blockTypes, bool heroImage = false)
    {
        var blocks = new JsonArray(blockTypes.Split(',').Select((t, i) =>
        {
            var block = new JsonObject { ["type"] = t };
            if (heroImage && i == 0) block["imageUrl"] = DiracoSiteUpgrade.LegacyHeroImage;
            return (JsonNode)block;
        }).ToArray());
        db.SitePages.Add(new SitePage { SiteId = site.Id, Slug = slug, Title = title, SectionsJson = blocks.ToJsonString(), IsPublished = true });
    }

    private static void Entry(ArabicDiracoDbContext db, Site site, string collection, string slug, string title) =>
        db.SiteEntries.Add(new SiteEntry { SiteId = site.Id, Collection = collection, Slug = slug, Title = title, IsPublished = true });
}
