using ArabicDiraco.Domain.Common;

namespace ArabicDiraco.Domain.Entities;

/// <summary>
/// A website managed by the ArabicDiraco CMS (for example the DIRACO corporate site).
/// Holds the global settings: identity, contact details, navigation, footer and default SEO.
/// </summary>
public class Site : BaseEntity
{
    /// <summary>Stable key used by the front-end, e.g. "diraco".</summary>
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Tagline { get; set; }
    public string? LogoUrl { get; set; }

    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? Address { get; set; }

    public string? FooterText { get; set; }
    public string? LegalNotice { get; set; }

    /// <summary>JSON array of { label, href }.</summary>
    public string NavigationJson { get; set; } = "[]";
    /// <summary>JSON array of { label, href }.</summary>
    public string FooterLinksJson { get; set; } = "[]";
    /// <summary>JSON array of { label, href }.</summary>
    public string SocialLinksJson { get; set; } = "[]";

    public string? DefaultSeoTitle { get; set; }
    public string? DefaultSeoDescription { get; set; }
    public string? DefaultOgImageUrl { get; set; }

    /// <summary>
    /// Translated texts per language, e.g. { "ar": { "title": "…" } }. Same shape as the content, texts only;
    /// anything not translated falls back to English. See SiteTranslations.
    /// </summary>
    public string TranslationsJson { get; set; } = "{}";
}

/// <summary>
/// A CMS page of a site. The page body is an ordered list of content blocks stored as JSON.
/// </summary>
public class SitePage : BaseEntity
{
    public Guid SiteId { get; set; }
    public Site Site { get; set; } = null!;

    /// <summary>URL path without leading slash, e.g. "about" or "corporate/governance". "home" is the homepage.</summary>
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Kicker { get; set; }
    public string? Summary { get; set; }
    public string? HeroImageUrl { get; set; }

    /// <summary>"Back to …" link shown in the title band (optional).</summary>
    public string? BackHref { get; set; }
    public string? BackLabel { get; set; }

    /// <summary>JSON array of content blocks: { type, heading, body, items, collection, ... }.</summary>
    public string SectionsJson { get; set; } = "[]";

    public string? SeoTitle { get; set; }
    public string? SeoDescription { get; set; }
    public string? OgImageUrl { get; set; }

    /// <summary>
    /// Translated texts per language, e.g. { "ar": { "title": "…" } }. Same shape as the content, texts only;
    /// anything not translated falls back to English. See SiteTranslations.
    /// </summary>
    public string TranslationsJson { get; set; } = "{}";

    public bool IsPublished { get; set; } = true;
    public int SortOrder { get; set; }
}

/// <summary>
/// An item in a site collection: business divisions, portfolio companies, subsidiaries,
/// leadership profiles, news and announcements, partners or offices.
/// </summary>
public class SiteEntry : BaseEntity
{
    public Guid SiteId { get; set; }
    public Site Site { get; set; } = null!;

    /// <summary>Collection key, e.g. "divisions", "portfolio", "subsidiaries", "leadership", "news", "partners", "offices".</summary>
    public string Collection { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Kicker { get; set; }
    public string? Summary { get; set; }
    /// <summary>Body text. Blank lines separate paragraphs; lines starting with "- " form a list.</summary>
    public string? Body { get; set; }
    public string? ImageUrl { get; set; }
    public string? Link { get; set; }

    /// <summary>JSON array of extra labelled fields: { label, value }.</summary>
    public string FieldsJson { get; set; } = "[]";

    public string? SeoTitle { get; set; }
    public string? SeoDescription { get; set; }

    public bool IsPublished { get; set; } = true;
    public bool IsFeatured { get; set; }
    public int SortOrder { get; set; }
    public DateTime? PublishedAtUtc { get; set; }

    /// <summary>
    /// Translated texts per language, e.g. { "ar": { "title": "…" } }. Same shape as the content, texts only;
    /// anything not translated falls back to English. See SiteTranslations.
    /// </summary>
    public string TranslationsJson { get; set; } = "{}";
}
