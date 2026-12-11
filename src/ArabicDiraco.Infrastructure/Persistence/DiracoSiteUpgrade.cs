using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Infrastructure.Persistence;

/// <summary>
/// Brings a DIRACO site created with the earlier starting content up to date. That content wrongly
/// presented DIRACO as a group with an insurance business. DIRACO is an international investment
/// company and holding group, so on startup:
/// <list type="bullet">
/// <item>starting content that editors have not changed (recognised by its title and blocks) is replaced by the current starting content;</item>
/// <item>the Insurance page, the "DIRACO Insurance" business and links to them are taken offline (unpublished, not deleted);</item>
/// <item>the new Our Group and Corporate Strategy pages and the business activities are added.</item>
/// </list>
/// Content that editors changed is kept; <see cref="FindOutdatedWording"/> lists any insurance wording that remains,
/// so it can be corrected in the CMS. Runs only while the site still shows the old identity, so it happens once.
/// </summary>
public static class DiracoSiteUpgrade
{
    private static readonly string[] LegacyNavigation = { "About", "Our Businesses", "Investments", "Insurance", "Corporate", "News", "Contact" };
    private static readonly string[] LegacyFooterLinks = { "Governance", "Group structure", "Legal information", "Corporate responsibility", "Contact" };

    private const string LegacyTagline = "International holding and investment group";
    private const string LegacyFooterText = "DIRACO is an international holding and investment group with interests in corporate ownership, investments and insurance.";
    private const string LegacyLegalNotice = "Insurance products and services are provided only by group companies that hold the required authorisation in the jurisdictions where they operate. DIRACO as the holding company does not itself provide insurance products.";
    private const string LegacySeoTitle = "DIRACO | International holding and investment group";

    /// <summary>The image of the earlier home page header (a family photo), which no longer fits DIRACO.</summary>
    public const string LegacyHeroImage = "/images/home-hero.jpg";

    /// <summary>Earlier starting pages: their titles over time and their block types.</summary>
    private static readonly Dictionary<string, (string[] Titles, string Blocks)> LegacyPages = new()
    {
        ["home"] = (new[] { "Your World. Your Protection.", "A long-term group for ownership, investment and protection" }, "hero,collection,text,split,text,collection,collection,collection,collection,cta"),
        ["about"] = (new[] { "About DIRACO" }, "text,text,cards,collection,cards,collection"),
        ["businesses"] = (new[] { "Our Businesses" }, "collection,notice"),
        ["investments"] = (new[] { "Investments" }, "text,collection,text,text,cta"),
        ["insurance"] = (new[] { "Insurance" }, "notice,text,collection,text,text"),
        ["corporate"] = (new[] { "Corporate" }, "cards"),
        ["corporate/governance"] = (new[] { "Governance" }, "text,collection,text"),
        ["corporate/group-structure"] = (new[] { "Group structure" }, "collection,collection"),
        ["corporate/legal"] = (new[] { "Legal information" }, "contactDetails,notice,text"),
        ["corporate/responsibility"] = (new[] { "Corporate responsibility" }, "text,cards"),
        ["news"] = (new[] { "News and announcements" }, "collection"),
        ["contact"] = (new[] { "Contact" }, "contacts,contactDetails"),
    };

    /// <summary>Pages of the old structure. Their content now lives on Our Investments and Our Group.</summary>
    private static readonly HashSet<string> RetiredPages = new() { "businesses", "insurance", "corporate/group-structure" };

    /// <summary>Pages of the new structure that older sites do not have yet.</summary>
    private static readonly HashSet<string> NewPages = new() { "group", "strategy" };

    /// <summary>Old addresses and where their content is now.</summary>
    private static readonly Dictionary<string, string> MovedLinks = new()
    {
        ["/businesses"] = "/group",
        ["/corporate/group-structure"] = "/group",
    };

    private const string InsuranceLink = "/insurance";

    public static async Task CorrectIdentityAsync(ArabicDiracoDbContext db, CancellationToken ct = default)
    {
        var site = await db.Sites.FirstOrDefaultAsync(s => s.Key == DiracoSiteSeeder.SiteKey, ct);
        if (site is null) return;

        var pages = await db.SitePages.Where(p => p.SiteId == site.Id).ToListAsync(ct);
        var divisions = await db.SiteEntries.Where(e => e.SiteId == site.Id && e.Collection == "divisions").ToListAsync(ct);
        if (!ShowsOldIdentity(site, pages, divisions)) return;

        CorrectSite(site);
        CorrectPages(db, site, pages);
        CorrectActivities(db, site, divisions);

        await db.SaveChangesAsync(ct);
    }

    private static bool ShowsOldIdentity(Site site, List<SitePage> pages, List<SiteEntry> divisions) =>
        DiracoSiteSeeder.Labels(site.NavigationJson) == string.Join("|", LegacyNavigation)
        || Hrefs(site.NavigationJson).Contains(InsuranceLink)
        || pages.Any(p => p.Slug == "insurance" && p.IsPublished)
        || divisions.Any(e => e.Slug == "insurance" && e.IsPublished);

    // ------------------------------------------------------------------ Site settings

    private static void CorrectSite(Site site)
    {
        var translations = ParseObject(site.TranslationsJson);
        var arabic = translations["ar"] as JsonObject;
        var newArabic = DiracoSiteSeeder.Arabic()["site"]!.AsObject();

        void Replace(string field, string? current, string? legacy, string replacement, Action<string> set)
        {
            if (current != legacy) return;
            set(replacement);
            if (arabic is not null) arabic[field] = newArabic[field]?.DeepClone();
        }

        Replace("tagline", site.Tagline, LegacyTagline, DiracoSiteSeeder.Tagline, v => site.Tagline = v);
        Replace("footerText", site.FooterText, LegacyFooterText, DiracoSiteSeeder.FooterText, v => site.FooterText = v);
        Replace("legalNotice", site.LegalNotice, LegacyLegalNotice, DiracoSiteSeeder.LegalNotice, v => site.LegalNotice = v);
        Replace("defaultSeoTitle", site.DefaultSeoTitle, LegacySeoTitle, DiracoSiteSeeder.DefaultSeoTitle, v => site.DefaultSeoTitle = v);
        Replace("defaultSeoDescription", site.DefaultSeoDescription, LegacyFooterText, DiracoSiteSeeder.DefaultSeoDescription, v => site.DefaultSeoDescription = v);

        site.NavigationJson = CorrectMenu(site.NavigationJson, LegacyNavigation, DiracoSiteSeeder.Navigation(), arabic, newArabic, "navigation");
        site.FooterLinksJson = CorrectMenu(site.FooterLinksJson, LegacyFooterLinks, DiracoSiteSeeder.FooterLinks(), arabic, newArabic, "footerLinks");

        if (arabic is not null) site.TranslationsJson = translations.ToJsonString(Readable);
    }

    /// <summary>
    /// The starting menu is replaced by the new one. A menu an editor changed keeps its items, without
    /// the Insurance link, and with links to moved pages pointing to their new address.
    /// Arabic labels follow the English items by position, so they are removed and replaced alongside.
    /// </summary>
    private static string CorrectMenu(string json, string[] legacyLabels, object[] replacement, JsonObject? arabic, JsonObject newArabic, string key)
    {
        if (DiracoSiteSeeder.Labels(json) == string.Join("|", legacyLabels))
        {
            if (arabic is not null) arabic[key] = newArabic[key]?.DeepClone();
            return DiracoSiteSeeder.Serialize(replacement);
        }

        var links = ParseArray(json);
        var arabicLinks = arabic?[key] as JsonArray;
        for (var i = links.Count - 1; i >= 0; i--)
        {
            if (links[i] is not JsonObject link) continue;
            var href = link["href"]?.GetValue<string>();
            if (href == InsuranceLink)
            {
                links.RemoveAt(i);
                if (arabicLinks is not null && i < arabicLinks.Count) arabicLinks.RemoveAt(i);
            }
            else if (href is not null && MovedLinks.TryGetValue(href, out var moved))
            {
                link["href"] = moved;
            }
        }
        return links.ToJsonString();
    }

    // ------------------------------------------------------------------ Pages

    private static void CorrectPages(ArabicDiracoDbContext db, Site site, List<SitePage> pages)
    {
        var seeded = DiracoSiteSeeder.Pages().ToDictionary(p => p.Slug);

        foreach (var page in pages)
        {
            var untouched = IsUntouched(page);
            if (RetiredPages.Contains(page.Slug))
            {
                // The Insurance page goes offline even when edited: DIRACO has no insurance business.
                if (untouched || page.Slug == "insurance") page.IsPublished = false;
                continue;
            }

            if (untouched && seeded.TryGetValue(page.Slug, out var current))
            {
                page.Title = current.Title;
                page.Kicker = current.Kicker;
                page.Summary = current.Summary;
                page.BackHref = current.BackHref;
                page.BackLabel = current.BackLabel;
                page.SeoTitle = current.SeoTitle;
                page.SeoDescription = current.SeoDescription;
                page.SectionsJson = current.SectionsJson;
                page.TranslationsJson = DiracoSiteSeeder.PageTranslation(page.Slug);
            }

            page.SectionsJson = CorrectBlocks(page.SectionsJson);
        }

        var slugs = pages.Select(p => p.Slug).ToHashSet();
        foreach (var page in seeded.Values.Where(p => NewPages.Contains(p.Slug) && !slugs.Contains(p.Slug)))
        {
            page.SiteId = site.Id;
            page.TranslationsJson = DiracoSiteSeeder.PageTranslation(page.Slug);
            db.SitePages.Add(page);
        }
    }

    private static bool IsUntouched(SitePage page) =>
        LegacyPages.TryGetValue(page.Slug, out var legacy)
        && legacy.Titles.Contains(page.Title)
        && DiracoSiteSeeder.BlockTypes(page.SectionsJson) == legacy.Blocks;

    /// <summary>In pages an editor changed: drop the old header photo and point links at the new pages.</summary>
    private static string CorrectBlocks(string sectionsJson)
    {
        var blocks = ParseArray(sectionsJson);
        var changed = false;
        foreach (var block in blocks.OfType<JsonObject>())
        {
            if (block["imageUrl"]?.GetValue<string>() == LegacyHeroImage)
            {
                block.Remove("imageUrl");
                changed = true;
            }
            foreach (var key in new[] { "linkHref", "buttonHref" })
            {
                var href = block[key]?.GetValue<string>();
                if (href == InsuranceLink) { block[key] = "/investments"; changed = true; }
                else if (href is not null && MovedLinks.TryGetValue(href, out var moved)) { block[key] = moved; changed = true; }
            }
            foreach (var item in (block["items"] as JsonArray ?? new JsonArray()).OfType<JsonObject>())
            {
                var href = item["href"]?.GetValue<string>();
                if (href is not null && MovedLinks.TryGetValue(href, out var moved)) { item["href"] = moved; changed = true; }
            }
        }
        return changed ? blocks.ToJsonString() : sectionsJson;
    }

    // ------------------------------------------------------------------ Business activities

    private static void CorrectActivities(ArabicDiracoDbContext db, Site site, List<SiteEntry> divisions)
    {
        var seeded = DiracoSiteSeeder.Activities().ToDictionary(e => e.Slug);

        foreach (var entry in divisions)
        {
            if (entry.Slug == "insurance" || (entry.Slug == "investments" && entry.Title == "DIRACO Investments"))
            {
                // Replaced by the activities below; unpublished, not deleted, so nothing is lost.
                entry.IsPublished = false;
                entry.IsFeatured = false;
            }
            else if (entry.Slug == "holdings" && entry.Title == "DIRACO Holdings" && seeded.TryGetValue("holdings", out var holdings))
            {
                entry.Title = holdings.Title;
                entry.Kicker = holdings.Kicker;
                entry.Summary = holdings.Summary;
                entry.Body = holdings.Body;
                entry.Link = null;
                entry.SeoDescription = holdings.SeoDescription;
                entry.SortOrder = holdings.SortOrder;
                entry.TranslationsJson = DiracoSiteSeeder.EntryTranslation(entry);
            }
        }

        var slugs = divisions.Select(e => e.Slug).ToHashSet();
        foreach (var entry in seeded.Values.Where(e => !slugs.Contains(e.Slug)))
        {
            entry.SiteId = site.Id;
            entry.TranslationsJson = DiracoSiteSeeder.EntryTranslation(entry);
            db.SiteEntries.Add(entry);
        }
    }

    // ------------------------------------------------------------------ Audit

    /// <summary>
    /// Published DIRACO content (settings, pages, entries, English or Arabic) that still mentions insurance,
    /// for example text an editor wrote. Logged at startup so it can be corrected in the CMS.
    /// </summary>
    public static async Task<IReadOnlyList<string>> FindOutdatedWording(ArabicDiracoDbContext db, CancellationToken ct = default)
    {
        var found = new List<string>();
        var site = await db.Sites.AsNoTracking().FirstOrDefaultAsync(s => s.Key == DiracoSiteSeeder.SiteKey, ct);
        if (site is null) return found;

        if (Mentions(site.Name, site.Tagline, site.FooterText, site.LegalNotice, site.DefaultSeoTitle, site.DefaultSeoDescription,
                site.NavigationJson, site.FooterLinksJson, site.TranslationsJson))
            found.Add("global settings");

        foreach (var page in await db.SitePages.AsNoTracking().Where(p => p.SiteId == site.Id && p.IsPublished).ToListAsync(ct))
        {
            if (Mentions(page.Slug, page.Title, page.Kicker, page.Summary, page.SeoTitle, page.SeoDescription, page.SectionsJson, page.TranslationsJson))
                found.Add($"page /{page.Slug}");
        }

        foreach (var entry in await db.SiteEntries.AsNoTracking().Where(e => e.SiteId == site.Id && e.IsPublished).ToListAsync(ct))
        {
            if (Mentions(entry.Slug, entry.Title, entry.Kicker, entry.Summary, entry.Body, entry.Link, entry.FieldsJson, entry.SeoTitle, entry.SeoDescription, entry.TranslationsJson))
                found.Add($"{entry.Collection} entry '{entry.Slug}'");
        }

        return found;
    }

    private static bool Mentions(params string?[] texts) =>
        texts.Any(t => t is not null
            && (t.Contains("insur", StringComparison.OrdinalIgnoreCase) || t.Contains("تأمين", StringComparison.Ordinal)));

    // ------------------------------------------------------------------ Helpers

    private static readonly JsonSerializerOptions Readable = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static IEnumerable<string?> Hrefs(string linksJson) => ParseArray(linksJson).Select(l => l?["href"]?.GetValue<string>());

    private static JsonArray ParseArray(string? json)
    {
        try { return JsonNode.Parse(json ?? "[]") as JsonArray ?? new JsonArray(); }
        catch (JsonException) { return new JsonArray(); }
    }

    private static JsonObject ParseObject(string? json)
    {
        try { return JsonNode.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json) as JsonObject ?? new JsonObject(); }
        catch (JsonException) { return new JsonObject(); }
    }
}
