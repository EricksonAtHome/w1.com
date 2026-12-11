using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Application.Products;

public static class ProductStatuses
{
    public const string Draft = "draft", Active = "active", Maintenance = "maintenance", Retired = "retired";
    public static readonly string[] All = { Draft, Active, Maintenance, Retired };
    /// <summary>Statuses in which the product's domains answer visitors.</summary>
    public static bool IsLive(string status) => status is Active or Maintenance;
}

public static class ProductDomainKinds
{
    public const string Platform = "platform", Custom = "custom";
}

public static class ProductDomainStatuses
{
    public const string Active = "active", Disabled = "disabled";
}

public static class ProductCheckStatuses
{
    public const string Pending = "pending", Connected = "connected", NotConnected = "not_connected", WrongProduct = "wrong_product";
}

public static class ProductSslStatuses
{
    public const string Unknown = "unknown", Valid = "valid", Expiring = "expiring", Invalid = "invalid", None = "none";
    /// <summary>A certificate that ends within this many days is reported as expiring.</summary>
    public const int ExpiringDays = 21;
}

/// <summary>Permission resources of the product registry.</summary>
public static class ProductResources
{
    /// <summary>Creating new products.</summary>
    public const string Products = "products";
    /// <summary>Everything about one product: <c>product:insure</c>. A rule on <c>product:*</c> covers every product.</summary>
    public static string Product(string key) => $"product:{key}";
    public const string AllProducts = "product:*";
}

/// <summary>Configuration of the product registry (section <c>Products</c>).</summary>
public sealed class ProductOptions
{
    /// <summary>The platform's own domains. A host under one of them is a platform subdomain; anything else is a custom domain.</summary>
    public List<string> PlatformDomains { get; set; } = new();
    /// <summary>Hosts that can never belong to a product (the API, the auth service, the admin).</summary>
    public List<string> ReservedHosts { get; set; } = new();
    /// <summary>The host name product domains should point to (shown in the admin as the DNS target).</summary>
    public string? PortalTarget { get; set; }
    /// <summary>Allows <c>*.localhost</c> hosts and private addresses, for local development only.</summary>
    public bool AllowLocalHosts { get; set; }
    /// <summary>Scheme used to check a domain (https; http only for local development).</summary>
    public string CheckScheme { get; set; } = "https";
    /// <summary>Port used to check a domain, when not the default of the scheme (local development).</summary>
    public int? CheckPort { get; set; }
    /// <summary>How often the background check visits each active domain.</summary>
    public int CheckIntervalHours { get; set; } = 6;
    /// <summary>Most domains one product may have.</summary>
    public int MaxDomainsPerProduct { get; set; } = 20;
}

/// <summary>Host names: normalising, validating and classifying.</summary>
public static partial class ProductHost
{
    [GeneratedRegex("^[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?$")]
    private static partial Regex Label();

    private static readonly IdnMapping Idn = new() { AllowUnassigned = false, UseStd3AsciiRules = true };

    /// <summary>
    /// The normalised host of <paramref name="input"/>: lower case, no scheme, path, port or trailing dot, and
    /// international names in punycode. Returns null with a reason when it is not a valid host name.
    /// </summary>
    public static string? Normalize(string? input, out string? error)
    {
        error = null;
        var value = (input ?? string.Empty).Trim();
        if (value.Length == 0) { error = "Enter a host name, such as insure.diraco.com."; return null; }

        // People paste addresses: accept https://host/path and host:port, keep only the host.
        var schemeEnd = value.IndexOf("://", StringComparison.Ordinal);
        if (schemeEnd >= 0) value = value[(schemeEnd + 3)..];
        var cut = value.IndexOfAny(new[] { '/', '?', '#' });
        if (cut >= 0) value = value[..cut];
        if (value.Contains('@')) { error = "Enter only the host name."; return null; }
        if (value.StartsWith('[')) { error = "Use a host name, not an IP address."; return null; }
        var colon = value.LastIndexOf(':');
        if (colon >= 0)
        {
            if (!int.TryParse(value[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out _)) { error = "Enter a valid host name."; return null; }
            value = value[..colon];
        }
        value = value.TrimEnd('.').ToLowerInvariant();
        if (value.Length == 0) { error = "Enter a valid host name."; return null; }
        if (IPAddress.TryParse(value, out _)) { error = "Use a host name, not an IP address."; return null; }

        // International names become punycode; plain ASCII names are checked as they are, for clearer messages.
        var ascii = value;
        if (value.Any(c => c > 127))
        {
            try { ascii = Idn.GetAscii(value); }
            catch (ArgumentException) { error = "Enter a valid host name."; return null; }
        }

        if (ascii.Length > 253) { error = "A host name has at most 253 characters."; return null; }
        var labels = ascii.Split('.');
        if (labels.Length < 2) { error = "Enter a full host name, such as insure.diraco.com."; return null; }
        if (labels.Any(l => !Label().IsMatch(l))) { error = "Use letters, digits and dashes between the dots."; return null; }
        if (labels[^1].All(char.IsAsciiDigit)) { error = "Use a host name, not an IP address."; return null; }
        return ascii;
    }

    /// <summary>The host as people read it (international names decoded).</summary>
    public static string Display(string host)
    {
        try { return Idn.GetUnicode(host); } catch (ArgumentException) { return host; }
    }

    public static bool IsLocal(string host) => host == "localhost" || host.EndsWith(".localhost", StringComparison.Ordinal);

    public static string KindOf(string host, IEnumerable<string> platformDomains) =>
        platformDomains.Select(d => d.Trim().TrimEnd('.').ToLowerInvariant()).Any(d => d.Length > 0 &&
            (host == d || host.EndsWith("." + d, StringComparison.Ordinal)))
            ? ProductDomainKinds.Platform
            : ProductDomainKinds.Custom;
}

/// <summary>Product settings, validated by the field engine. Public: they are shown on the product's website.</summary>
public static class ProductSettingsSchema
{
    public static readonly IReadOnlyList<CmsField> Fields = new List<CmsField>
    {
        new()
        {
            Name = "defaultLanguage", Label = "Language", Type = CmsFieldTypes.Select, Required = true, DefaultValue = JsonValue.Create("en"),
            Options = new() { new() { Label = "English", Value = "en" }, new() { Label = "Arabic", Value = "ar" } },
            Description = "Language and reading direction of the product's website.", Width = "half"
        },
        new() { Name = "seoTitle", Label = "Search title", Type = CmsFieldTypes.Text, MaxLength = 70, Width = "half", Description = "Shown in search results and browser tabs. Empty: the product name." },
        new() { Name = "seoDescription", Label = "Search description", Type = CmsFieldTypes.Textarea, MaxLength = 300, Description = "One or two sentences for search results and shared links." },
        new() { Name = "ogImageUrl", Label = "Sharing image", Type = CmsFieldTypes.Url, Description = "Image shown when a page is shared. An https address." },
        new() { Name = "supportEmail", Label = "Support e-mail", Type = CmsFieldTypes.Email, Width = "half" },
        new() { Name = "supportPhone", Label = "Support phone", Type = CmsFieldTypes.Text, MaxLength = 40, Pattern = @"^\+?[0-9 ()\-]{5,40}$", PatternMessage = "Use digits, spaces, dashes and an optional +.", Width = "half" },
        new()
        {
            Name = "analyticsProvider", Label = "Analytics", Type = CmsFieldTypes.Select, Width = "half",
            Options = new() { new() { Label = "Plausible", Value = "plausible" }, new() { Label = "Google Analytics", Value = "google" } },
            Description = "Empty: no analytics script on the product's website."
        },
        new()
        {
            Name = "analyticsId", Label = "Analytics site or measurement id", Type = CmsFieldTypes.Text, MaxLength = 64, Width = "half",
            Pattern = @"^[A-Za-z0-9._\-]{2,64}$", PatternMessage = "Use letters, digits, dots and dashes.",
            Condition = new CmsFieldCondition { Field = "analyticsProvider", NotEmpty = true },
            Description = "Plausible: the site domain. Google: the measurement id, such as G-XXXXXXX."
        },
    };

    /// <summary>Checks that go beyond single fields.</summary>
    public static void CheckTogether(JsonObject settings, CmsValidationErrors errors)
    {
        var provider = CmsJson.AsString(settings["analyticsProvider"]);
        if (!string.IsNullOrEmpty(provider) && string.IsNullOrEmpty(CmsJson.AsString(settings["analyticsId"])))
            errors.AddOnce("settings.analyticsId", "Enter the id for this analytics service.");
        var image = CmsJson.AsString(settings["ogImageUrl"]);
        if (!string.IsNullOrEmpty(image) && !image.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            errors.AddOnce("settings.ogImageUrl", "Use an https address.");
    }
}

// ---------------------------------------------------------------- Product modules

public sealed class ProductModuleDefinition
{
    public string Key { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    /// <summary>
    /// The module offers a regulated service (insurance, lending, investment, payments). A product with a regulated
    /// module can only go live with an approved legal review in its regulatory register.
    /// </summary>
    public bool Regulated { get; init; }
}

/// <summary>
/// A capability a product can switch on, such as pages and navigation, or (later) insurance or car finance. Modules
/// are compiled into the application and registered with <c>services.AddSingleton&lt;IProductModule, …&gt;()</c>;
/// a product stores only which modules it uses and their settings.
/// </summary>
public interface IProductModule
{
    ProductModuleDefinition Definition { get; }
    /// <summary>The module's settings fields, with choices filled in from current data.</summary>
    Task<IReadOnlyList<CmsField>> SettingsFieldsAsync(IApplicationDbContext db, CancellationToken ct);
    /// <summary>Settings the product's website may read (the resolve endpoint is public).</summary>
    JsonObject PublicSettings(JsonObject settings) => (JsonObject)settings.DeepClone();
}

/// <summary>Pages, navigation and footer of the product's website, from a site of the website content (Sites).</summary>
public sealed class ContentProductModule : IProductModule
{
    public const string ModuleKey = "content";

    public ProductModuleDefinition Definition { get; } = new()
    {
        Key = ModuleKey,
        Name = "Pages and navigation",
        Description = "The product's pages, menu and footer come from one of the sites under Websites."
    };

    public async Task<IReadOnlyList<CmsField>> SettingsFieldsAsync(IApplicationDbContext db, CancellationToken ct)
    {
        var sites = await db.Sites.AsNoTracking().OrderBy(s => s.Name).Select(s => new { s.Key, s.Name }).ToListAsync(ct);
        return new List<CmsField>
        {
            new()
            {
                Name = "siteKey", Label = "Site", Type = CmsFieldTypes.Select, Required = true,
                Options = sites.Select(s => new CmsFieldOption { Label = s.Name, Value = s.Key }).ToList(),
                Description = "Edit its pages and menu under Websites."
            }
        };
    }
}
