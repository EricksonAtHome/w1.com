using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Infrastructure.Persistence;

/// <summary>
/// Creates the starting content of the DIRACO corporate website the first time the API starts
/// against a database without it. Everything here is editable in the CMS afterwards.
/// The starting content only describes what DIRACO is: an international investment company and
/// holding group that invests its own capital, owns subsidiaries and develops businesses.
/// It deliberately contains no portfolio companies, subsidiaries, people, licences, locations or
/// financial figures (editors add those in the CMS), and it claims no regulated financial services.
/// </summary>
public static class DiracoSiteSeeder
{
    public const string SiteKey = "diraco";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    // Site-wide texts, also used to bring older sites up to date (see DiracoSiteUpgrade).
    internal const string Tagline = "International investment company and holding group";
    public const string FooterText = "DIRACO is an international investment company and holding group. It invests its own capital in businesses, owns subsidiaries and develops long-term investment opportunities.";
    internal const string LegalNotice = "DIRACO invests its own capital. It does not manage third-party funds, operate investment funds, provide investment advice or offer regulated financial services. Nothing on this website is an offer or solicitation to buy or sell any investment.";
    internal const string DefaultSeoTitle = "DIRACO | International Investment Company & Holding Group";
    internal const string DefaultSeoDescription = "DIRACO is an international investment company focused on business ownership, strategic investments and long-term corporate growth.";

    public static async Task SeedAsync(ArabicDiracoDbContext db, CancellationToken ct = default)
    {
        if (await db.Sites.IgnoreQueryFilters().AnyAsync(s => s.Key == SiteKey, ct))
        {
            await DiracoSiteUpgrade.CorrectIdentityAsync(db, ct);
            await AddArabicAsync(db, ct);
            return;
        }

        var site = new Site
        {
            Key = SiteKey,
            Name = "DIRACO",
            Tagline = Tagline,
            FooterText = FooterText,
            LegalNotice = LegalNotice,
            NavigationJson = Serialize(Navigation()),
            FooterLinksJson = Serialize(FooterLinks()),
            SocialLinksJson = "[]",
            DefaultSeoTitle = DefaultSeoTitle,
            DefaultSeoDescription = DefaultSeoDescription,
        };
        var arabic = Arabic();
        site.TranslationsJson = Translation(arabic["site"]);
        db.Sites.Add(site);

        foreach (var page in Pages())
        {
            page.SiteId = site.Id;
            page.TranslationsJson = PageTranslation(page.Slug);
            db.SitePages.Add(page);
        }

        foreach (var entry in Activities())
        {
            entry.SiteId = site.Id;
            entry.TranslationsJson = EntryTranslation(entry);
            db.SiteEntries.Add(entry);
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Adds the Arabic translation to a DIRACO site created before translations existed. Only content that has no
    /// translation yet and still matches the starting content (same title and, for pages, the same blocks) gets it:
    /// anything an editor changed is left for the editor to translate in the CMS.
    /// </summary>
    public static async Task AddArabicAsync(ArabicDiracoDbContext db, CancellationToken ct = default)
    {
        var site = await db.Sites.FirstOrDefaultAsync(s => s.Key == SiteKey, ct);
        if (site is null) return;

        var arabic = Arabic();
        var changed = false;

        if (IsEmpty(site.TranslationsJson) && site.Name == "DIRACO"
            && Labels(site.NavigationJson) == Labels(Serialize(Navigation()))
            && Labels(site.FooterLinksJson) == Labels(Serialize(FooterLinks())))
        {
            site.TranslationsJson = Translation(arabic["site"]);
            changed = true;
        }

        var seededPages = Pages().ToDictionary(p => p.Slug);
        foreach (var page in await db.SitePages.Where(p => p.SiteId == site.Id).ToListAsync(ct))
        {
            if (!IsEmpty(page.TranslationsJson) || !seededPages.TryGetValue(page.Slug, out var seeded)) continue;
            if (page.Title != seeded.Title || BlockTypes(page.SectionsJson) != BlockTypes(seeded.SectionsJson)) continue;
            page.TranslationsJson = PageTranslation(page.Slug);
            changed = true;
        }

        var seededEntries = Activities().ToDictionary(e => $"{e.Collection}/{e.Slug}");
        foreach (var entry in await db.SiteEntries.Where(e => e.SiteId == site.Id).ToListAsync(ct))
        {
            if (!IsEmpty(entry.TranslationsJson) || !seededEntries.TryGetValue($"{entry.Collection}/{entry.Slug}", out var seeded)) continue;
            if (entry.Title != seeded.Title) continue;
            entry.TranslationsJson = EntryTranslation(entry);
            changed = true;
        }

        if (changed) await db.SaveChangesAsync(ct);
    }

    internal static JsonObject Arabic() => (JsonNode.Parse(DiracoSiteArabic.Json) as JsonObject)!;

    internal static string Translation(JsonNode? arabic) =>
        arabic is null ? "{}" : new JsonObject { ["ar"] = arabic.DeepClone() }.ToJsonString(Readable);

    internal static string PageTranslation(string slug) => Translation(Arabic()["pages"]?[slug]);

    internal static string EntryTranslation(SiteEntry entry) => Translation(Arabic()["entries"]?[$"{entry.Collection}/{entry.Slug}"]);

    /// <summary>Stores Arabic as readable text instead of \u escapes.</summary>
    private static readonly JsonSerializerOptions Readable = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    internal static bool IsEmpty(string? json) => string.IsNullOrWhiteSpace(json) || json.Trim() == "{}";

    internal static string BlockTypes(string sectionsJson)
    {
        try
        {
            return string.Join(",", (JsonNode.Parse(sectionsJson) as JsonArray ?? new JsonArray()).Select(b => b?["type"]?.GetValue<string>()));
        }
        catch (JsonException)
        {
            return "";
        }
    }

    /// <summary>The link texts in order, to see whether a menu is still the starting one (labels follow by position).</summary>
    public static string Labels(string linksJson)
    {
        try
        {
            return string.Join("|", (JsonNode.Parse(linksJson) as JsonArray ?? new JsonArray()).Select(l => l?["label"]?.GetValue<string>()));
        }
        catch (JsonException)
        {
            return "";
        }
    }

    internal static object[] Navigation() => new[]
    {
        Link("About", "/about"),
        Link("Our Investments", "/investments"),
        Link("Our Group", "/group"),
        Link("Corporate Strategy", "/strategy"),
        Link("News", "/news"),
        Link("Contact", "/contact"),
    };

    internal static object[] FooterLinks() => new[]
    {
        Link("Corporate information", "/corporate"),
        Link("Governance", "/corporate/governance"),
        Link("Legal information", "/corporate/legal"),
        Link("Corporate responsibility", "/corporate/responsibility"),
        Link("Contact", "/contact"),
    };

    // ------------------------------------------------------------------ Pages

    internal static IEnumerable<SitePage> Pages()
    {
        var order = 0;

        yield return Page("home", "Building Value Through Strategic Investments", order++,
            kicker: "International investment company & holding group",
            summary: "DIRACO is an international investment company focused on business ownership, strategic investments and long-term corporate growth.",
            seoTitle: DefaultSeoTitle,
            sections: new object[]
            {
                Block("hero", buttonLabel: "Explore Our Investments", buttonHref: "/investments",
                    linkLabel: "About DIRACO", linkHref: "/about"),
                Block("text", heading: "DIRACO at a glance",
                    body: "DIRACO is an international investment company and holding group. It invests its own capital in businesses, acquires stakes in and ownership of companies, and develops them over the long term.\n\nAs the parent company of the group, DIRACO sets strategy, allocates capital and oversees how its subsidiaries and business interests are governed."),
                Block("collection", heading: "What we do", collection: "divisions", layout: "showcase",
                    intro: "Six activities through which DIRACO invests in, owns and builds businesses.",
                    linkLabel: "Our investments", linkHref: "/investments"),
                Block("split", heading: "Investment philosophy",
                    body: "DIRACO invests with patience. We look for businesses and opportunities that can grow over many years, and we judge each one on its fundamentals, its management and its fit with the group.\n\nCapital is allocated with discipline, risks are weighed carefully, and we prefer lasting ownership to short-term returns.",
                    linkLabel: "Our corporate strategy", linkHref: "/strategy"),
                Block("cards", heading: "How we create value", items: new[]
                {
                    Item("Disciplined capital allocation", "Our own capital goes where it can create lasting value for the group.", icon: "chart"),
                    Item("Active ownership", "We stay involved in the companies we own and help them grow.", icon: "layers"),
                    Item("Long-term horizon", "We make decisions for the years ahead, not the next quarter.", icon: "clock"),
                }),
                Block("collection", heading: "Featured portfolio companies", collection: "portfolio", layout: "cards", featuredOnly: true, limit: 6,
                    linkLabel: "All investments", linkHref: "/investments"),
                Block("collection", heading: "Global presence", collection: "offices", layout: "list"),
                Block("collection", heading: "Strategic partnerships", collection: "partners", layout: "cards",
                    linkLabel: "Partner with DIRACO", linkHref: "/contact"),
                Block("collection", heading: "Latest corporate updates", collection: "news", layout: "news", limit: 3,
                    linkLabel: "All news", linkHref: "/news"),
                Block("cta", heading: "Investment and partnership enquiries",
                    body: "Companies, founders and co-investors looking for a long-term owner or partner are welcome to contact DIRACO.",
                    buttonLabel: "Contact DIRACO", buttonHref: "/contact"),
            });

        yield return Page("about", "About DIRACO", order++,
            kicker: "Who we are",
            summary: "An international investment company and holding group that invests its own capital and builds businesses for the long term.",
            sections: new object[]
            {
                Block("text", heading: "Our identity",
                    body: "DIRACO is an international investment company and holding group. We invest in businesses, acquire stakes in and ownership of companies, and build a group of subsidiaries and business interests that we develop over the long term.\n\nDIRACO invests its own capital, on its own account. It does not manage funds for third parties and does not offer financial services to the public."),
                Block("split", heading: "Investment philosophy",
                    body: "We invest for the long term. Every opportunity is judged on its fundamentals, the quality of its management, its risks and its fit with the group.\n\nWe prefer clear, well-governed businesses, and we support the companies we own with capital, governance and access to the group's network.",
                    linkLabel: "Our corporate strategy", linkHref: "/strategy"),
                Block("cards", heading: "Mission and vision", items: new[]
                {
                    Item("Our mission", "To invest in, own and develop businesses responsibly, allocating our capital with discipline and governing every company to a high standard.", icon: "compass"),
                    Item("Our vision", "A diversified international group that creates lasting value through business ownership and long-term investment.", icon: "globe"),
                }),
                Block("text", heading: "Corporate structure",
                    body: "DIRACO is the parent company of the group. It holds the group's subsidiaries and business interests, sets the group's strategy and capital allocation, and provides the governance framework under which every company in the group operates.",
                    linkLabel: "Our Group", linkHref: "/group"),
                Block("collection", heading: "Leadership and governance", collection: "leadership", layout: "people",
                    intro: "DIRACO is led by a management team overseen by its board. Governance arrangements are described on the governance page.",
                    emptyText: "Leadership profiles will be published here.",
                    linkLabel: "Governance", linkHref: "/corporate/governance"),
                Block("cards", heading: "Corporate values", items: new[]
                {
                    Item("Long-term thinking", "We invest and decide for the years ahead, not the next quarter.", icon: "clock"),
                    Item("Integrity", "We act honestly and transparently with partners, authorities and each other.", icon: "check"),
                    Item("Discipline", "We weigh every investment carefully and protect the value of our capital.", icon: "scale"),
                    Item("Partnership", "We build relationships that last and create value for both sides.", icon: "handshake"),
                    Item("Accountability", "We take responsibility for our decisions and their consequences.", icon: "document"),
                }),
            });

        yield return Page("investments", "Our Investments", order++,
            kicker: "Investments",
            summary: "DIRACO invests its own capital in businesses and opportunities with long-term potential, as owner, shareholder and partner.",
            sections: new object[]
            {
                Block("text", heading: "How DIRACO invests",
                    body: "DIRACO invests with its own capital, on its own account. We take stakes in businesses, acquire companies and build new business interests, and we stay involved as an active, long-term owner.\n\nEvery opportunity is assessed on its fundamentals, the quality of its management, its risks and its fit with the group."),
                Block("collection", heading: "Investment areas", collection: "divisions", layout: "cards",
                    intro: "The activities through which DIRACO invests in and owns businesses."),
                Block("collection", heading: "Portfolio companies", collection: "portfolio", layout: "cards",
                    emptyText: "Portfolio companies will be presented here once they are announced."),
                Block("collection", heading: "Subsidiaries and business interests", collection: "subsidiaries", layout: "rows",
                    emptyText: "The group's subsidiaries and business interests will be listed here."),
                Block("text", heading: "What we look for",
                    body: "We look for:\n- Businesses with sound fundamentals and capable management\n- Opportunities where long-term ownership creates value\n- Companies that complement the group's existing interests\n- Partners who share our standards of governance and integrity"),
                Block("cta", heading: "Investment opportunities",
                    body: "Companies, founders and co-investors looking for a long-term owner or partner are welcome to contact DIRACO.",
                    buttonLabel: "Make an investment enquiry", buttonHref: "/contact"),
            });

        yield return Page("group", "Our Group", order++,
            kicker: "The DIRACO group",
            summary: "DIRACO is the parent company of a group of subsidiaries and affiliated businesses.",
            sections: new object[]
            {
                Block("text", heading: "The parent company",
                    body: "DIRACO is the parent company of the group. It owns the group's subsidiaries and business interests, sets group strategy, allocates capital and provides oversight and governance to every company it owns.\n\nEach company in the group keeps its own management and remains responsible for its own operations."),
                Block("collection", heading: "Our activities", collection: "divisions", layout: "rows",
                    intro: "What DIRACO does as an investment company and holding group."),
                Block("collection", heading: "Subsidiaries", collection: "subsidiaries", layout: "rows",
                    emptyText: "The group's subsidiaries will be listed here."),
                Block("collection", heading: "Affiliated businesses and partners", collection: "partners", layout: "cards",
                    emptyText: "Affiliated businesses and strategic partners will be listed here."),
                Block("text", heading: "Group governance",
                    body: "Every company in the group operates under the governance framework set by DIRACO. Each company complies with the laws and requirements that apply to its own activities.",
                    linkLabel: "Governance", linkHref: "/corporate/governance"),
            });

        yield return Page("strategy", "Corporate Strategy", order++,
            kicker: "Strategy",
            summary: "How DIRACO allocates capital, develops its businesses and builds sustainable, long-term growth.",
            sections: new object[]
            {
                Block("cards", heading: "Strategic priorities", items: new[]
                {
                    Item("Capital allocation", "Investing our own capital with discipline, where it creates lasting value.", icon: "chart"),
                    Item("Business development", "Helping the companies we own to grow and improve.", icon: "trend"),
                    Item("Acquisitions", "Acquiring stakes in and ownership of companies that fit the group.", icon: "key"),
                    Item("Sustainable growth", "Building value steadily, over many years.", icon: "leaf"),
                }),
                Block("text", heading: "Capital allocation",
                    body: "DIRACO allocates its own capital with discipline. Capital goes where it can create lasting value: to strengthen existing companies, to build new business interests and to acquire businesses that fit the group.\n\nEach allocation is weighed against its risks, its expected contribution to the group and the alternatives available."),
                Block("text", heading: "Business development",
                    body: "As an active owner, DIRACO helps its companies grow: by setting clear goals, strengthening management and governance, and opening access to the group's network and capital."),
                Block("text", heading: "Acquisitions",
                    body: "DIRACO acquires stakes in and ownership of companies that fit its long-term strategy. Every acquisition is assessed carefully, and acquired companies are brought into the group's governance framework."),
                Block("text", heading: "Sustainable growth",
                    body: "We prefer steady, lasting growth to short-term gains. Sound governance, responsible conduct and patient ownership are the basis of the value we aim to build over many years."),
                Block("cta", heading: "Discuss an opportunity",
                    body: "To discuss an investment, an acquisition or a partnership with DIRACO, contact our corporate office.",
                    buttonLabel: "Contact DIRACO", buttonHref: "/contact"),
            });

        yield return Page("corporate", "Corporate information", order++,
            kicker: "Corporate",
            summary: "Governance, group structure, legal information, corporate responsibility and announcements.",
            sections: new object[]
            {
                Block("cards", items: new[]
                {
                    Item("Governance", "How DIRACO is directed and controlled.", href: "/corporate/governance", icon: "scale"),
                    Item("Our Group", "The parent company, its subsidiaries and affiliated businesses.", href: "/group", icon: "building"),
                    Item("Legal information", "Legal notice and company information.", href: "/corporate/legal", icon: "document"),
                    Item("Corporate responsibility", "Our commitments as a responsible owner.", href: "/corporate/responsibility", icon: "leaf"),
                    Item("News and announcements", "Corporate updates from DIRACO.", href: "/news", icon: "news"),
                }),
            });

        yield return Page("corporate/governance", "Governance", order++,
            kicker: "Corporate", backHref: "/corporate", backLabel: "Back to Corporate information",
            summary: "How DIRACO is directed, controlled and held accountable.",
            sections: new object[]
            {
                Block("text", heading: "Governance principles",
                    body: "DIRACO is governed by clear principles: a clear division of responsibilities, independent oversight, careful risk management and transparent reporting.\n\nThe parent company sets the governance framework for the group. Each company applies it in a way that suits its activities and the requirements that apply to it."),
                Block("collection", heading: "Leadership", collection: "leadership", layout: "people",
                    emptyText: "Leadership profiles will be published here."),
                Block("text", heading: "Risk management and control",
                    body: "Investment and business risks are identified, assessed and monitored across the group. Every company maintains the controls required by the laws and authorities that apply to it."),
            });

        yield return Page("corporate/legal", "Legal information", order++,
            kicker: "Corporate", backHref: "/corporate", backLabel: "Back to Corporate information",
            summary: "Legal notice and company information for DIRACO.",
            sections: new object[]
            {
                Block("contactDetails", heading: "Company details",
                    emptyText: "Company details will be published here."),
                Block("notice", heading: "Nature of our activities",
                    body: "DIRACO is an investment company and holding group that invests its own capital. It does not manage third-party funds, operate investment funds, provide investment advice or offer regulated financial services."),
                Block("text", heading: "Use of this website",
                    body: "The information on this website is provided for general information about DIRACO and its group. It is not an offer or solicitation to buy or sell any investment, and it is not investment advice."),
            });

        yield return Page("corporate/responsibility", "Corporate responsibility", order++,
            kicker: "Corporate", backHref: "/corporate", backLabel: "Back to Corporate information",
            summary: "Our commitments as a responsible, long-term owner.",
            sections: new object[]
            {
                Block("text", heading: "Our approach",
                    body: "As a long-term owner, DIRACO considers the effect of its decisions on employees, customers, partners and society. We expect the companies in the group to act responsibly and to comply with the laws and standards that apply to them."),
                Block("cards", heading: "Commitments", items: new[]
                {
                    Item("Responsible ownership", "Governing the companies we own with care and integrity.", icon: "building"),
                    Item("Fair business conduct", "Honest dealings with customers, partners and authorities.", icon: "handshake"),
                    Item("Long-term value", "Decisions that hold up over years, not months.", icon: "clock"),
                }),
            });

        yield return Page("news", "News and announcements", order++,
            kicker: "Corporate",
            summary: "Corporate updates and announcements from DIRACO.",
            sections: new object[]
            {
                Block("collection", collection: "news", layout: "news",
                    emptyText: "There are no announcements yet."),
            });

        yield return Page("contact", "Contact", order++,
            kicker: "Get in touch",
            summary: "Contact DIRACO for corporate, investment and partnership enquiries.",
            sections: new object[]
            {
                Block("contacts", heading: "Enquiries", items: new[]
                {
                    Item("Corporate enquiries", "Questions about DIRACO, its group or its governance.", icon: "building"),
                    Item("Investment enquiries", "Investment proposals, acquisitions and business opportunities.", icon: "chart"),
                    Item("Partnership enquiries", "Strategic partnerships and business development.", icon: "handshake"),
                }),
                Block("contactDetails", heading: "General contact information",
                    emptyText: "Contact details will be published here."),
            });
    }

    // ------------------------------------------------------------------ Business activities (collection "divisions")

    internal static IEnumerable<SiteEntry> Activities()
    {
        yield return Entry("holdings", "Corporate Holdings", 0,
            kicker: "Business ownership",
            summary: "Ownership of subsidiaries and business interests, held and governed by DIRACO as parent company.",
            body: "DIRACO is the parent company of its group. It holds the group's subsidiaries and business interests and provides the governance and oversight under which every company operates.\n\nActivities\n- Ownership of subsidiaries and business interests\n- Corporate structure of the group\n- Governance, oversight and reporting");

        yield return Entry("strategic-investments", "Strategic Investments", 1,
            kicker: "Investments",
            summary: "Investments in selected businesses and opportunities that strengthen the group.",
            body: "DIRACO makes strategic investments where a business strengthens the group as a whole: by adding capabilities, opening markets or complementing existing activities.\n\nActivities\n- Investments in selected businesses\n- Minority and majority stakes\n- Long-term strategic opportunities");

        yield return Entry("private-investments", "Private Investments", 2,
            kicker: "Own capital",
            summary: "Investments made with DIRACO's own capital, on its own account.",
            body: "DIRACO invests its own capital, on its own account. It does not raise or manage capital from third parties.\n\nActivities\n- Direct investments in private companies\n- Co-investments alongside partners\n- New business interests");

        yield return Entry("acquisitions", "Business Acquisitions", 3,
            kicker: "Ownership",
            summary: "Acquiring stakes in and ownership of companies that fit the group's strategy.",
            body: "DIRACO acquires stakes in and ownership of companies that fit its long-term strategy. Every acquisition is assessed carefully and brought into the group's governance framework.\n\nActivities\n- Acquisition of stakes in companies\n- Full ownership of businesses\n- Integration into the group");

        yield return Entry("corporate-development", "Corporate Development", 4,
            kicker: "Growth",
            summary: "Developing and expanding the companies in the DIRACO portfolio.",
            body: "As an active owner, DIRACO helps the companies it owns to grow: through clear goals, strong management and governance, and access to the group's network and capital.\n\nActivities\n- Growth and expansion of portfolio companies\n- Management and governance support\n- New markets and business lines");

        yield return Entry("asset-management", "Asset & Investment Management", 5,
            kicker: "Own portfolio",
            summary: "Managing DIRACO's own corporate investment portfolio.",
            body: "DIRACO manages its own corporate investment portfolio. It manages only its own assets and investments, not assets of third parties.\n\nActivities\n- Monitoring of the group's investments\n- Portfolio balance and capital allocation\n- Risk oversight and reporting");
    }

    // ------------------------------------------------------------------ Helpers

    private static SitePage Page(string slug, string title, int order, string? kicker = null, string? summary = null,
        string? backHref = null, string? backLabel = null, string? seoTitle = null, object[]? sections = null) => new()
    {
        Slug = slug,
        Title = title,
        Kicker = kicker,
        Summary = summary,
        BackHref = backHref,
        BackLabel = backLabel,
        SeoTitle = seoTitle,
        SeoDescription = summary,
        SectionsJson = Serialize(sections ?? Array.Empty<object>()),
        IsPublished = true,
        SortOrder = order,
    };

    private static SiteEntry Entry(string slug, string title, int order, string kicker, string summary, string body, string? link = null) => new()
    {
        Collection = "divisions",
        Slug = slug,
        Title = title,
        Kicker = kicker,
        Summary = summary,
        Body = body,
        Link = link,
        SeoDescription = summary,
        IsPublished = true,
        IsFeatured = true,
        SortOrder = order,
        PublishedAtUtc = DateTime.UtcNow,
    };

    private static object Link(string label, string href) => new { label, href };

    private static object Item(string title, string text, string? href = null, string? icon = null) =>
        new { title, text, href, icon };

    private static Dictionary<string, object?> Block(
        string type,
        string? heading = null,
        string? intro = null,
        string? body = null,
        string? collection = null,
        string? layout = null,
        string? filter = null,
        bool featuredOnly = false,
        int limit = 0,
        string? emptyText = null,
        string? buttonLabel = null,
        string? buttonHref = null,
        string? linkLabel = null,
        string? linkHref = null,
        object[]? items = null,
        string? imageUrl = null)
    {
        var block = new Dictionary<string, object?> { ["type"] = type };
        void Set(string key, object? value)
        {
            if (value is null) return;
            if (value is string s && s.Length == 0) return;
            block[key] = value;
        }
        Set("heading", heading);
        Set("intro", intro);
        Set("imageUrl", imageUrl);
        Set("body", body);
        Set("collection", collection);
        Set("layout", layout);
        Set("filter", filter);
        if (featuredOnly) block["featuredOnly"] = true;
        if (limit > 0) block["limit"] = limit;
        Set("emptyText", emptyText);
        Set("buttonLabel", buttonLabel);
        Set("buttonHref", buttonHref);
        Set("linkLabel", linkLabel);
        Set("linkHref", linkHref);
        Set("items", items);
        return block;
    }

    internal static string Serialize(object value) => JsonSerializer.Serialize(value, Json);
}
