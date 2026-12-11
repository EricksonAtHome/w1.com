using ArabicDiraco.Domain.Common;

namespace ArabicDiraco.Domain.Entities;

/// <summary>
/// A DIRACO product, such as DIRACO Insurance or DIRACO Car Finance: its own domains, settings and business modules on
/// the shared platform. Products are registered in the admin; nothing in the code names a product or a domain.
/// </summary>
public class Product : BaseEntity
{
    /// <summary>Lowercase identifier used in APIs and data, for example <c>insure</c>. Never changes once created.</summary>
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    /// <summary>draft, active, maintenance or retired.</summary>
    public string Status { get; set; } = "draft";
    /// <summary>Shown to visitors while the product is in maintenance.</summary>
    public string? MaintenanceMessage { get; set; }
    /// <summary>Enabled product modules with their settings: <c>[{"key":"content","settings":{…}}]</c>.</summary>
    public string ModulesJson { get; set; } = "[]";
    /// <summary>Product settings (SEO defaults, analytics, support contacts, languages), validated by the field engine.</summary>
    public string SettingsJson { get; set; } = "{}";
    public DateTime? LaunchedAtUtc { get; set; }
    /// <summary>The legal entity that operates the product. Required before the product can go live.</summary>
    public Guid? LegalEntityId { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public ICollection<ProductDomain> Domains { get; set; } = new List<ProductDomain>();
}

/// <summary>A host name that serves a product. Each host belongs to exactly one product.</summary>
public class ProductDomain : BaseEntity
{
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    /// <summary>Normalised host: lower case, no port, no trailing dot, international names in punycode.</summary>
    public string Host { get; set; } = string.Empty;
    public bool IsPrimary { get; set; }
    /// <summary>Visitors on this host are sent to the primary host.</summary>
    public bool RedirectToPrimary { get; set; }
    /// <summary>platform (a subdomain of the platform's own domain) or custom.</summary>
    public string Kind { get; set; } = "custom";
    /// <summary>active or disabled. Disabled hosts don't resolve.</summary>
    public string Status { get; set; } = "active";

    /// <summary>pending, connected, not_connected or wrong_product: whether the host reaches the portal for this product.</summary>
    public string CheckStatus { get; set; } = "pending";
    public DateTime? CheckedAtUtc { get; set; }
    public string? CheckError { get; set; }
    /// <summary>First time the host was seen serving this product.</summary>
    public DateTime? ConnectedAtUtc { get; set; }

    /// <summary>unknown, valid, expiring, invalid or none (served without TLS).</summary>
    public string SslStatus { get; set; } = "unknown";
    public DateTime? SslExpiresAtUtc { get; set; }
    public string? SslIssuer { get; set; }
}
