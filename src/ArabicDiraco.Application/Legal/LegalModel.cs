using System.Text.RegularExpressions;
using ArabicDiraco.Application.Cms;

namespace ArabicDiraco.Application.Legal;

public static class LegalEntityStatuses
{
    public const string Active = "active", Inactive = "inactive";
    public static readonly string[] All = { Active, Inactive };
}

public static class RegulatoryStatuses
{
    public const string Open = "open", InReview = "in_review", Approved = "approved", Rejected = "rejected", NotApplicable = "not_applicable";
    public static readonly string[] All = { Open, InReview, Approved, Rejected, NotApplicable };
    /// <summary>Outcomes a reviewer can record.</summary>
    public static readonly string[] Decisions = { Approved, Rejected, NotApplicable };
    public static bool IsDecided(string status) => status is Approved or Rejected or NotApplicable;
}

public static class RegulatoryCategories
{
    public const string Licence = "licence", LegalReview = "legal_review", Registration = "registration", Policy = "policy", Other = "other";
    public static readonly string[] All = { Licence, LegalReview, Registration, Policy, Other };
}

/// <summary>Permission resources of the legal context.</summary>
public static class LegalResources
{
    public const string Entities = "legal-entities";
    public static string Regulatory(string productKey) => $"regulatory:{productKey}";
    public const string AllRegulatory = "regulatory:*";
}

/// <summary>Country, jurisdiction, currency and time-zone rules, the same on every server whatever its locale data.</summary>
public static partial class LegalCodes
{
    /// <summary>ISO 3166-1 alpha-2 officially assigned codes.</summary>
    public static readonly HashSet<string> Countries = new(
        ("AD AE AF AG AI AL AM AO AQ AR AS AT AU AW AX AZ BA BB BD BE BF BG BH BI BJ BL BM BN BO BQ BR BS BT BV BW BY BZ " +
         "CA CC CD CF CG CH CI CK CL CM CN CO CR CU CV CW CX CY CZ DE DJ DK DM DO DZ EC EE EG EH ER ES ET FI FJ FK FM FO FR " +
         "GA GB GD GE GF GG GH GI GL GM GN GP GQ GR GS GT GU GW GY HK HM HN HR HT HU ID IE IL IM IN IO IQ IR IS IT JE JM JO " +
         "JP KE KG KH KI KM KN KP KR KW KY KZ LA LB LC LI LK LR LS LT LU LV LY MA MC MD ME MF MG MH MK ML MM MN MO MP MQ MR " +
         "MS MT MU MV MW MX MY MZ NA NC NE NF NG NI NL NO NP NR NU NZ OM PA PE PF PG PH PK PL PM PN PR PS PT PW PY QA RE RO " +
         "RS RU RW SA SB SC SD SE SG SH SI SJ SK SL SM SN SO SR SS ST SV SX SY SZ TC TD TF TG TH TJ TK TL TM TN TO TR TT TV " +
         "TW TZ UA UG UM US UY UZ VA VC VE VG VI VN VU WF WS YE YT ZA ZM ZW").Split(' '), StringComparer.Ordinal);

    /// <summary>Jurisdictions that aren't countries but have their own rules.</summary>
    public static readonly HashSet<string> Supranational = new(StringComparer.Ordinal) { "EU" };

    [GeneratedRegex("^(?<country>[A-Z]{2})(-(?<sub>[A-Z0-9]{1,3}))?$")]
    private static partial Regex JurisdictionPattern();

    [GeneratedRegex("^[a-z][a-z0-9-]{1,30}[a-z0-9]$")]
    private static partial Regex KeyPattern();

    [GeneratedRegex("^(UTC|[A-Za-z]+(/[A-Za-z0-9_+\\-]+){1,2})$")]
    private static partial Regex TimeZonePattern();

    public static bool IsKey(string key) => KeyPattern().IsMatch(key);

    public static string? Country(string? input, CmsValidationErrors errors, string field)
    {
        var code = (input ?? string.Empty).Trim().ToUpperInvariant();
        if (!Countries.Contains(code)) { errors.AddOnce(field, "Use an ISO 3166-1 country code, such as AE or NL."); return null; }
        return code;
    }

    /// <summary>A country (AE), a subdivision (AE-DU) or EU.</summary>
    public static string? Jurisdiction(string? input, CmsValidationErrors errors, string field)
    {
        var code = (input ?? string.Empty).Trim().ToUpperInvariant();
        var match = JurisdictionPattern().Match(code);
        var country = match.Success ? match.Groups["country"].Value : null;
        if (country is null || !(Countries.Contains(country) || (Supranational.Contains(country) && !match.Groups["sub"].Success)))
        {
            errors.AddOnce(field, "Use a country code (AE), a region within it (AE-DU) or EU.");
            return null;
        }
        return code;
    }

    public static string? TimeZone(string? input, CmsValidationErrors errors, string field)
    {
        var zone = (input ?? string.Empty).Trim();
        if (!TimeZonePattern().IsMatch(zone)) { errors.AddOnce(field, "Use an IANA time zone, such as Asia/Dubai or Europe/Amsterdam."); return null; }
        if (zone == "UTC") return zone;
        // Servers without time-zone data (some containers) can't check the name; the pattern above still applies.
        if (TimeZoneInfo.TryFindSystemTimeZoneById(zone, out _) || !HasTimeZoneData.Value) return zone;
        errors.AddOnce(field, "This time zone doesn't exist. Use a name such as Asia/Dubai.");
        return null;
    }

    private static readonly Lazy<bool> HasTimeZoneData = new(() =>
        TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Amsterdam", out _) || TimeZoneInfo.TryFindSystemTimeZoneById("Asia/Dubai", out _));

    public static string? Text(string? input, int min, int max, CmsValidationErrors errors, string field, bool required)
    {
        var value = (input ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            if (required) errors.AddOnce(field, "Fill this in.");
            return null;
        }
        if (value.Length < min || value.Length > max)
        {
            errors.AddOnce(field, min > 1 ? $"Use {min} to {max} characters." : $"Use at most {max} characters.");
            return null;
        }
        return value;
    }
}

// ---------------------------------------------------------------- Requests and results

public sealed class LegalEntityInput
{
    public string? Key { get; set; }
    public string? Name { get; set; }
    public string? LegalName { get; set; }
    public string? CountryCode { get; set; }
    public string? RegistrationNumber { get; set; }
    public string? TaxNumber { get; set; }
    public string? Address { get; set; }
    public string? FunctionalCurrency { get; set; }
    public int? FiscalYearStartMonth { get; set; }
    public string? TimeZone { get; set; }
    public string? Status { get; set; }
}

public sealed record LegalEntityAccessDto(bool CanUpdate, bool CanReadLedger);

public sealed record LegalEntityDto(
    Guid Id, string Key, string Name, string LegalName, string CountryCode, string? RegistrationNumber, string? TaxNumber,
    string? Address, string FunctionalCurrency, int FiscalYearStartMonth, string TimeZone, string Status,
    bool CurrencyLocked, List<LegalEntityProductDto> Products, DateTime CreatedAtUtc, DateTime? UpdatedAtUtc, LegalEntityAccessDto Access);

/// <summary>A product the entity operates (only products the reader may read are listed).</summary>
public sealed record LegalEntityProductDto(string Key, string Name, string Status);

public sealed record LegalEntityListDto(List<LegalEntityDto> Items, bool CanCreate);

public sealed class RegulatoryRequirementInput
{
    public string? Jurisdiction { get; set; }
    public string? Category { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }
    public string? Regulator { get; set; }
    public string? Reference { get; set; }
    public string? EvidenceReference { get; set; }
    public bool? IsRequiredForLaunch { get; set; }
    public DateTime? ValidUntilUtc { get; set; }
    /// <summary>Set true to clear <see cref="ValidUntilUtc"/>.</summary>
    public bool? ClearValidUntil { get; set; }
}

public sealed class RegulatoryDecisionInput
{
    /// <summary>approved, rejected or not_applicable.</summary>
    public string Decision { get; set; } = string.Empty;
    public string? Note { get; set; }
    /// <summary>Optional expiry of an approval (licence or opinion end date).</summary>
    public DateTime? ValidUntilUtc { get; set; }
}

public sealed record RegulatoryAccessDto(bool CanUpdate, bool CanDecide, bool CanDelete, string? DecideBlockedBecause);

public sealed record RegulatoryRequirementDto(
    Guid Id, string ProductKey, string ProductName, string Jurisdiction, string Category, string Title, string? Description,
    string? Regulator, string? Reference, string? EvidenceReference, bool IsRequiredForLaunch, string Status, bool Satisfied,
    bool Expired, DateTime? ValidUntilUtc, string? ReviewedByEmail, DateTime? ReviewedAtUtc, string? ReviewNote,
    DateTime CreatedAtUtc, DateTime? UpdatedAtUtc, RegulatoryAccessDto Access);

public sealed record RegulatoryListDto(List<RegulatoryRequirementDto> Items, bool CanCreate);

/// <summary>Counts across the register for the overview, per product the reader may read.</summary>
public sealed record RegulatoryProductSummaryDto(
    string ProductKey, string ProductName, string ProductStatus, int Total, int Blocking, int Satisfied, int Open, int InReview,
    int Rejected, int Expired, int ExpiringSoon, bool CanCreate);

public sealed record RegulatoryCatalogDto(IReadOnlyList<string> Categories, IReadOnlyList<string> Statuses, IReadOnlyList<string> Decisions);

/// <summary>One line of a product's launch checklist.</summary>
public sealed record ProductReadinessItemDto(string Key, string Label, bool Ok, string? Detail);

public sealed record ProductReadinessDto(bool Ready, List<ProductReadinessItemDto> Items);
