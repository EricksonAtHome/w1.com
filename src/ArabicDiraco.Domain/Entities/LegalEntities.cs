using ArabicDiraco.Domain.Common;

namespace ArabicDiraco.Domain.Entities;

/// <summary>
/// A company in the DIRACO group that operates products, for example DIRACO UAE or DIRACO Netherlands. Each one has its
/// own country, currency, fiscal year and ledger; nothing of one entity's configuration applies to another.
/// </summary>
public class LegalEntity : BaseEntity
{
    /// <summary>Lowercase identifier used in APIs and permissions (<c>ledger:{key}</c>), for example <c>diraco-ae</c>. Never changes.</summary>
    public string Key { get; set; } = string.Empty;
    /// <summary>Short name shown in the admin.</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>The registered company name.</summary>
    public string LegalName { get; set; } = string.Empty;
    /// <summary>ISO 3166-1 alpha-2 country of registration, upper case.</summary>
    public string CountryCode { get; set; } = string.Empty;
    public string? RegistrationNumber { get; set; }
    public string? TaxNumber { get; set; }
    public string? Address { get; set; }
    /// <summary>ISO 4217 currency the entity keeps its books in. Can't change once the ledger has posted entries.</summary>
    public string FunctionalCurrency { get; set; } = string.Empty;
    /// <summary>Month the fiscal year starts (1–12).</summary>
    public int FiscalYearStartMonth { get; set; } = 1;
    /// <summary>IANA time zone, for example Asia/Dubai.</summary>
    public string TimeZone { get; set; } = "UTC";
    /// <summary>active or inactive. Products can't go live under an inactive entity.</summary>
    public string Status { get; set; } = "active";
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}

/// <summary>
/// One item in a product's regulatory register for one jurisdiction: a licence, a legal review, a registration or a
/// policy that must be in place. Launch-blocking items must be approved, or marked not applicable, by someone other
/// than the person who recorded or last changed them, before the product can go live.
/// </summary>
public class RegulatoryRequirement : BaseEntity
{
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    /// <summary>ISO 3166-1 alpha-2, optionally with a subdivision: AE, AE-DU, NL.</summary>
    public string Jurisdiction { get; set; } = string.Empty;
    /// <summary>licence, legal_review, registration, policy or other.</summary>
    public string Category { get; set; } = "other";
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    /// <summary>The authority, for example the UAE Central Bank or De Nederlandsche Bank.</summary>
    public string? Regulator { get; set; }
    /// <summary>Licence number, regulation article or file number.</summary>
    public string? Reference { get; set; }
    /// <summary>Where the evidence is kept (document id, file location); never the document itself.</summary>
    public string? EvidenceReference { get; set; }
    public bool IsRequiredForLaunch { get; set; } = true;
    /// <summary>open, in_review, approved, rejected or not_applicable.</summary>
    public string Status { get; set; } = "open";
    /// <summary>An approval stops counting after this moment (licence or opinion expiry).</summary>
    public DateTime? ValidUntilUtc { get; set; }
    public Guid? ReviewedById { get; set; }
    public string? ReviewedByEmail { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? ReviewNote { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
