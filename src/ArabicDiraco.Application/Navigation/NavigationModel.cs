using System.Text.RegularExpressions;

namespace ArabicDiraco.Application.Navigation;

/// <summary>Permission resource of the shared menu bar and footer. Only administrators have it by default.</summary>
public static class NavigationResources
{
    public const string Shared = "site.navigation";
}

/// <summary>The sites a link can be shown on: the main website, and each product by its key.</summary>
public static class NavigationSites
{
    /// <summary>The main DIRACO website (<c>apps/web</c>).</summary>
    public const string Main = "main";
}

/// <summary>
/// The menu bar and footer shared by every DIRACO website. Stored as one JSON document; the same shape is read and
/// written by the admin.
/// </summary>
public sealed class NavigationDocument
{
    /// <summary>
    /// Address of the main website, such as <c>https://diraco.com</c>. Links to pages of the main website (paths not
    /// marked <see cref="NavigationLink.Local"/>) point here when they are shown on a product's site.
    /// </summary>
    public string? MainSiteUrl { get; set; }
    /// <summary>Links of the menu bar, in order.</summary>
    public List<NavigationLink> Header { get; set; } = new();
    /// <summary>Footer groups, in order. The main website shows the first group as the footer's top row.</summary>
    public List<NavigationGroup> Footer { get; set; } = new();
}

public sealed class NavigationLink
{
    /// <summary>Stable id within the document, for the admin's lists.</summary>
    public string Id { get; set; } = string.Empty;
    /// <summary>The label in English.</summary>
    public string Label { get; set; } = string.Empty;
    /// <summary>The label in other languages, by two-letter code, e.g. <c>{ "ar": "…" }</c>. Missing ones fall back to English.</summary>
    public Dictionary<string, string>? Labels { get; set; }
    /// <summary>A path (<c>/news</c>), a full address (<c>https://…</c>), <c>mailto:</c> or <c>tel:</c>.</summary>
    public string Href { get; set; } = string.Empty;
    /// <summary>
    /// For a path: it is a page of whichever site the visitor is on (such as <c>/</c>), not of the main website.
    /// </summary>
    public bool Local { get; set; }
    /// <summary>Sites the link is not shown on: <see cref="NavigationSites.Main"/> or product keys. Empty: shown everywhere.</summary>
    public List<string> HiddenOn { get; set; } = new();
}

public sealed class NavigationGroup
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public Dictionary<string, string>? Titles { get; set; }
    public List<NavigationLink> Links { get; set; } = new();
    /// <summary>Sites the whole group is not shown on.</summary>
    public List<string> HiddenOn { get; set; } = new();
}

public sealed record NavigationUpdateInput(NavigationDocument? Document, int Revision);

/// <summary>A site a link can be shown on, for the admin's switches.</summary>
public sealed record NavigationSiteDto(string Key, string Name, string Kind, string? Status, string? Host);

public sealed record NavigationAdminDto(
    NavigationDocument Document,
    int Revision,
    bool IsDefault,
    NavigationDocument DefaultDocument,
    IReadOnlyList<NavigationSiteDto> Sites,
    DateTime? UpdatedAtUtc,
    string? UpdatedBy,
    bool CanEdit);

public sealed record PublicNavigationLinkDto(string Label, string Href, bool External);
public sealed record PublicNavigationGroupDto(string Title, IReadOnlyList<PublicNavigationLinkDto> Links);
/// <summary>What one website shows; <paramref name="MainSiteUrl"/> is the main website's address, when set.</summary>
public sealed record PublicNavigationDto(string Site, IReadOnlyList<PublicNavigationLinkDto> Header, IReadOnlyList<PublicNavigationGroupDto> Footer, string? MainSiteUrl = null);

/// <summary>Checks and tidies a navigation document, and works out what one site shows.</summary>
public static class NavigationRules
{
    public const int MaxHeaderLinks = 20, MaxGroups = 6, MaxGroupLinks = 20, MaxLabel = 60, MaxHref = 500;

    private static readonly Regex LangCode = new("^[a-z]{2}$", RegexOptions.Compiled);
    private static readonly Regex IdPattern = new("^[A-Za-z0-9_-]{1,40}$", RegexOptions.Compiled);

    /// <summary>
    /// The links the main website had before the navigation was shared, so nothing changes until an administrator
    /// saves something else.
    /// </summary>
    public static NavigationDocument Default() => new()
    {
        MainSiteUrl = null,
        Header = new()
        {
            L("about", "About", "/about"),
            L("investments", "Our Investments", "/investments"),
            L("group", "Our Group", "/group"),
            L("strategy", "Corporate Strategy", "/strategy"),
            L("news", "News", "/news"),
            L("markets", "Markets", "/markets"),
            L("meetings", "Meetings", "/meetings"),
            L("contact", "Contact", "/contact"),
        },
        Footer = new()
        {
            new NavigationGroup
            {
                Id = "media", Title = "Media",
                Links = new() { L("f-news", "News", "/news"), L("f-podcasts", "Podcasts", "/podcasts"), L("f-radio", "Live Radio", "/radio"),
                    L("f-tv", "TV", "/tv"), L("f-books", "Books", "/books"), L("f-audio", "Audio", "/audio") }
            },
            new NavigationGroup
            {
                Id = "explore", Title = "Explore",
                Links = new() { L("f-discover", "Discover", "/discover"), L("f-creators", "Creators", "/creators"),
                    L("f-search", "Search", "/search"), L("f-saved", "My library", "/saved") }
            },
            new NavigationGroup
            {
                Id = "diraco", Title = "DIRACO",
                Links = new() { L("f-about", "About", "/about"), L("f-investments", "Our Investments", "/investments"),
                    L("f-group", "Our Group", "/group"), L("f-strategy", "Corporate Strategy", "/strategy"), L("f-contact", "Contact", "/contact") }
            },
        }
    };

    private static NavigationLink L(string id, string label, string href) => new() { Id = id, Label = label, Href = href };

    /// <summary>
    /// Returns a tidied copy and the problems found, keyed by field path (<c>header[2].href</c>). Hidden-on lists keep
    /// only the given sites; ids are filled in where missing or repeated.
    /// </summary>
    public static (NavigationDocument Document, Dictionary<string, string> Errors) Normalize(NavigationDocument input, IReadOnlyCollection<string> sites)
    {
        var errors = new Dictionary<string, string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var known = new HashSet<string>(sites, StringComparer.Ordinal);
        var doc = new NavigationDocument();

        var url = input.MainSiteUrl?.Trim();
        if (!string.IsNullOrEmpty(url))
        {
            var main = MainSiteOrigin(url);
            if (main is null) errors["mainSiteUrl"] = "Enter the address as https://name.tld, without a path.";
            else doc.MainSiteUrl = main;
        }

        var header = input.Header ?? new();
        if (header.Count > MaxHeaderLinks) errors["header"] = $"The menu bar can have at most {MaxHeaderLinks} links.";
        for (var i = 0; i < Math.Min(header.Count, MaxHeaderLinks); i++)
            doc.Header.Add(Link(header[i], $"header[{i}]", errors, ids, known));

        var footer = input.Footer ?? new();
        if (footer.Count > MaxGroups) errors["footer"] = $"The footer can have at most {MaxGroups} groups.";
        for (var g = 0; g < Math.Min(footer.Count, MaxGroups); g++)
        {
            var src = footer[g] ?? new NavigationGroup();
            var path = $"footer[{g}]";
            var group = new NavigationGroup
            {
                Id = UniqueId(src.Id, ids),
                Title = (src.Title ?? string.Empty).Trim(),
                Titles = Translations(src.Titles, $"{path}.titles", errors),
                HiddenOn = Sites(src.HiddenOn, known)
            };
            if (group.Title.Length == 0) errors[$"{path}.title"] = "Enter a title.";
            else if (group.Title.Length > MaxLabel) errors[$"{path}.title"] = $"At most {MaxLabel} characters.";
            var links = src.Links ?? new();
            if (links.Count > MaxGroupLinks) errors[$"{path}.links"] = $"A group can have at most {MaxGroupLinks} links.";
            for (var i = 0; i < Math.Min(links.Count, MaxGroupLinks); i++)
                group.Links.Add(Link(links[i], $"{path}.links[{i}]", errors, ids, known));
            doc.Footer.Add(group);
        }

        return (doc, errors);
    }

    private static NavigationLink Link(NavigationLink? src, string path, Dictionary<string, string> errors, HashSet<string> ids, HashSet<string> known)
    {
        src ??= new NavigationLink();
        var link = new NavigationLink
        {
            Id = UniqueId(src.Id, ids),
            Label = (src.Label ?? string.Empty).Trim(),
            Labels = Translations(src.Labels, $"{path}.labels", errors),
            Href = (src.Href ?? string.Empty).Trim(),
            HiddenOn = Sites(src.HiddenOn, known)
        };
        if (link.Label.Length == 0) errors[$"{path}.label"] = "Enter a label.";
        else if (link.Label.Length > MaxLabel) errors[$"{path}.label"] = $"At most {MaxLabel} characters.";

        var kind = HrefKind(link.Href);
        if (link.Href.Length == 0) errors[$"{path}.href"] = "Enter an address.";
        else if (link.Href.Length > MaxHref) errors[$"{path}.href"] = $"At most {MaxHref} characters.";
        else if (kind == HrefType.Invalid)
            errors[$"{path}.href"] = "Use a path such as /news, a full address starting with https://, mailto: or tel:.";
        link.Local = src.Local && kind == HrefType.Path;
        return link;
    }

    private static string UniqueId(string? id, HashSet<string> ids)
    {
        var value = id?.Trim();
        if (string.IsNullOrEmpty(value) || !IdPattern.IsMatch(value) || ids.Contains(value))
            do value = Guid.NewGuid().ToString("N")[..10]; while (ids.Contains(value));
        ids.Add(value);
        return value;
    }

    private static List<string> Sites(List<string>? hiddenOn, HashSet<string> known) =>
        (hiddenOn ?? new()).Select(s => s?.Trim() ?? string.Empty).Where(known.Contains).Distinct(StringComparer.Ordinal)
            .OrderBy(s => s == NavigationSites.Main ? "" : s, StringComparer.Ordinal).ToList();

    private static Dictionary<string, string>? Translations(Dictionary<string, string>? values, string path, Dictionary<string, string> errors)
    {
        if (values is null) return null;
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (lang, text) in values)
        {
            var key = lang?.Trim().ToLowerInvariant() ?? string.Empty;
            var value = text?.Trim() ?? string.Empty;
            if (value.Length == 0 || key == "en") continue;
            if (!LangCode.IsMatch(key)) { errors[path] = "Use two-letter language codes, such as ar."; continue; }
            if (value.Length > MaxLabel) { errors[$"{path}.{key}"] = $"At most {MaxLabel} characters."; continue; }
            result[key] = value;
        }
        return result.Count == 0 ? null : result;
    }

    private enum HrefType { Invalid, Path, Absolute, Mail, Phone }

    private static HrefType HrefKind(string href)
    {
        if (href.Length == 0 || href.Any(c => char.IsControl(c) || char.IsWhiteSpace(c))) return HrefType.Invalid;
        if (href.StartsWith('/')) return href.StartsWith("//") || href.Contains('\\') ? HrefType.Invalid : HrefType.Path;
        if (href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) return href.Length > 7 && href.Contains('@') ? HrefType.Mail : HrefType.Invalid;
        if (href.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
            return href.Length > 4 && href[4..].All(c => char.IsDigit(c) || c is '+' or '-' or '(' or ')' or '.') ? HrefType.Phone : HrefType.Invalid;
        return Uri.TryCreate(href, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http" && !string.IsNullOrEmpty(uri.Host)
            ? HrefType.Absolute
            : HrefType.Invalid;
    }

    /// <summary><c>https://host[:port]</c> of a main-website address, or null when it is not a bare https (or local http) origin.</summary>
    public static string? MainSiteOrigin(string value)
    {
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host)) return null;
        var local = uri.Host is "localhost" || uri.Host.EndsWith(".localhost", StringComparison.Ordinal) || uri.Host == "127.0.0.1";
        if (uri.Scheme != "https" && !(local && uri.Scheme == "http")) return null;
        if (uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) || !string.IsNullOrEmpty(uri.UserInfo)) return null;
        return uri.GetLeftPart(UriPartial.Authority);
    }

    public static bool IsShownOn(IReadOnlyCollection<string>? hiddenOn, string site) => hiddenOn is null || !hiddenOn.Contains(site);

    /// <summary>
    /// What <paramref name="site"/> shows: links hidden there are left out, as are empty groups. Paths to the main website
    /// get its address on other sites; full addresses outside DIRACO are marked external.
    /// </summary>
    public static PublicNavigationDto ForSite(NavigationDocument doc, string site, string? lang, IReadOnlyCollection<string> internalHosts)
    {
        var language = lang?.Trim().ToLowerInvariant();
        PublicNavigationLinkDto? Resolve(NavigationLink link)
        {
            if (!IsShownOn(link.HiddenOn, site)) return null;
            var kind = HrefKind(link.Href);
            if (kind == HrefType.Invalid) return null;
            var href = link.Href;
            var external = false;
            if (kind == HrefType.Path && !link.Local && site != NavigationSites.Main)
            {
                // A page of the main website: on a product site it needs the main website's address, or it would
                // point at a page the product site doesn't have.
                if (doc.MainSiteUrl is null) return null;
                href = doc.MainSiteUrl + link.Href;
            }
            else if (kind == HrefType.Absolute && Uri.TryCreate(link.Href, UriKind.Absolute, out var uri))
                external = !internalHosts.Contains(uri.Host.ToLowerInvariant());
            return new PublicNavigationLinkDto(Text(link.Label, link.Labels, language), href, external);
        }

        var header = doc.Header.Select(Resolve).OfType<PublicNavigationLinkDto>().ToList();
        var footer = doc.Footer
            .Where(g => IsShownOn(g.HiddenOn, site))
            .Select(g => new PublicNavigationGroupDto(Text(g.Title, g.Titles, language), g.Links.Select(Resolve).OfType<PublicNavigationLinkDto>().ToList()))
            .Where(g => g.Links.Count > 0)
            .ToList();
        return new PublicNavigationDto(site, header, footer, doc.MainSiteUrl);
    }

    private static string Text(string english, Dictionary<string, string>? translations, string? lang) =>
        lang is not null && lang != "en" && translations is not null && translations.TryGetValue(lang, out var t) && t.Length > 0 ? t : english;
}
