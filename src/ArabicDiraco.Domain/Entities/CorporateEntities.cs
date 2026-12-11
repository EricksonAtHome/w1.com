using ArabicDiraco.Domain.Common;

namespace ArabicDiraco.Domain.Entities;

/// <summary>
/// Corporate details of a legal entity of the group (DIRACO 3.0 §2): legal form, incorporation and share capital. One
/// per entity. <see cref="StructureVersion"/> changes with every change to the entity's owners, so two people changing
/// them at once can't together give away more than 100 %.
/// </summary>
public class CorporateProfile : BaseEntity
{
    public Guid LegalEntityId { get; set; }
    /// <summary>For example LLC, FZ-LLC, B.V., N.V.</summary>
    public string? LegalForm { get; set; }
    public DateOnly? IncorporatedOn { get; set; }
    /// <summary>Issued share capital in minor units of <see cref="ShareCapitalCurrency"/>.</summary>
    public long? ShareCapitalMinor { get; set; }
    public string? ShareCapitalCurrency { get; set; }
    /// <summary>What the company is for, as in its articles.</summary>
    public string? Purpose { get; set; }
    public int StructureVersion { get; set; }
    public Guid? UpdatedById { get; set; }
}

/// <summary>
/// A person or organisation outside the group's legal entities that holds shares or an office in one of them: a
/// director, a shareholder, an auditor firm. Names of people are personal data.
/// </summary>
public class CorporateParty : BaseEntity
{
    /// <summary>person or organization.</summary>
    public string Kind { get; set; } = "person";
    public string Name { get; set; } = string.Empty;
    /// <summary>ISO 3166-1 country of residence (person) or registration (organisation).</summary>
    public string? CountryCode { get; set; }
    /// <summary>Company registration number, for organisations.</summary>
    public string? RegistrationNumber { get; set; }
    public string? Notes { get; set; }
    public string Status { get; set; } = "active";
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}

/// <summary>
/// A shareholding in a legal entity of the group, held by another entity of the group or by a party. Ended holdings are
/// kept (with <see cref="EffectiveTo"/>) so the structure on any past date can be shown.
/// </summary>
public class CorporateOwnership : BaseEntity
{
    public Guid HeldEntityId { get; set; }
    public Guid? OwnerEntityId { get; set; }
    public Guid? OwnerPartyId { get; set; }
    /// <summary>Share of the issued capital, 0.0001 to 100.</summary>
    public decimal SharesPercent { get; set; }
    /// <summary>Share of the votes when it differs from the share of capital; null means the same.</summary>
    public decimal? VotingPercent { get; set; }
    public string? ShareClass { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    /// <summary>Where the holding is recorded: a share register page, a deed, a filing number.</summary>
    public string? EvidenceReference { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}

/// <summary>An office in a legal entity: director, chair, managing director, secretary, authorised representative, auditor.</summary>
public class CorporateAppointment : BaseEntity
{
    public Guid LegalEntityId { get; set; }
    public Guid? PartyId { get; set; }
    /// <summary>Another entity of the group holding the office (a corporate director).</summary>
    public Guid? HolderEntityId { get; set; }
    public string Role { get; set; } = "director";
    public string? Title { get; set; }
    public string? Responsibilities { get; set; }
    /// <summary>none, sole or joint.</summary>
    public string SigningAuthority { get; set; } = "none";
    public DateOnly StartsOn { get; set; }
    public DateOnly? EndsOn { get; set; }
    public string? EvidenceReference { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}

/// <summary>
/// A resolution of a legal entity's board or shareholders. Drafted here, recorded as adopted only through an approval
/// request decided by someone else; an adopted resolution gets the entity's next number and never changes again (the
/// database refuses it).
/// </summary>
public class BoardResolution : BaseEntity
{
    public Guid LegalEntityId { get; set; }
    /// <summary>board or shareholders.</summary>
    public string Body { get; set; } = "board";
    public string Title { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public DateOnly? MeetingOn { get; set; }
    public DateOnly? EffectiveOn { get; set; }
    /// <summary>draft, adopted or withdrawn.</summary>
    public string Status { get; set; } = "draft";
    /// <summary>Sequential per entity, given on adoption.</summary>
    public int? Number { get; set; }
    public DateTime? AdoptedAtUtc { get; set; }
    public Guid? AdoptedApprovalId { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}

/// <summary>A date the entity must not miss: a board meeting, the annual meeting, a filing, a licence renewal, an audit.</summary>
public class GovernanceCalendarItem : BaseEntity
{
    public Guid LegalEntityId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Kind { get; set; } = "other";
    public DateOnly DueOn { get; set; }
    /// <summary>none, monthly, quarterly or yearly; completing a recurring item adds the next one.</summary>
    public string Recurrence { get; set; } = "none";
    public string? Notes { get; set; }
    public string? OwnerEmail { get; set; }
    /// <summary>open, done or cancelled.</summary>
    public string Status { get; set; } = "open";
    public DateTime? CompletedAtUtc { get; set; }
    public Guid? CompletedById { get; set; }
    public Guid? NextItemId { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}
