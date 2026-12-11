namespace ArabicDiraco.Application.Corporate;

/// <summary>Permission resources of the corporate structure. Each legal entity has its own, so a role on the holding
/// gives nothing on a subsidiary (DIRACO 3.0 §2: a holding doesn't automatically have its subsidiaries' permissions).</summary>
public static class CorporateResources
{
    public static string Entity(string entityKey) => $"corporate:{entityKey}";
    public const string AllEntities = "corporate:*";
    public const string Parties = "corporate-parties";
}

public static class CorporatePartyKinds
{
    public const string Person = "person", Organization = "organization";
    public static readonly string[] All = { Person, Organization };
}

public static class CorporatePartyStatuses
{
    public const string Active = "active", Inactive = "inactive";
    public static readonly string[] All = { Active, Inactive };
}

public static class CorporateRoles
{
    public const string Director = "director", Chair = "chair", ManagingDirector = "managing_director", Secretary = "secretary",
        AuthorizedRepresentative = "authorized_representative", Auditor = "auditor", SupervisoryDirector = "supervisory_director";
    public static readonly string[] All = { Director, Chair, ManagingDirector, Secretary, AuthorizedRepresentative, Auditor, SupervisoryDirector };
}

public static class CorporateSigning
{
    public const string None = "none", Sole = "sole", Joint = "joint";
    public static readonly string[] All = { None, Sole, Joint };
}

public static class ResolutionBodies
{
    public const string Board = "board", Shareholders = "shareholders";
    public static readonly string[] All = { Board, Shareholders };
}

public static class ResolutionStatuses
{
    public const string Draft = "draft", Adopted = "adopted", Withdrawn = "withdrawn";
    public static readonly string[] All = { Draft, Adopted, Withdrawn };
}

public static class CalendarKinds
{
    public const string BoardMeeting = "board_meeting", ShareholdersMeeting = "shareholders_meeting", Filing = "filing",
        LicenceRenewal = "licence_renewal", Audit = "audit", Tax = "tax", Other = "other";
    public static readonly string[] All = { BoardMeeting, ShareholdersMeeting, Filing, LicenceRenewal, Audit, Tax, Other };
    /// <summary>Kinds the calendar adds by itself from other records; they can't be created by hand.</summary>
    public const string AppointmentEnds = "appointment_ends", RegulatoryExpires = "regulatory_expires";
}

public static class CalendarRecurrences
{
    public const string None = "none", Monthly = "monthly", Quarterly = "quarterly", Yearly = "yearly";
    public static readonly string[] All = { None, Monthly, Quarterly, Yearly };

    public static DateOnly Next(DateOnly due, string recurrence) => recurrence switch
    {
        Monthly => due.AddMonths(1),
        Quarterly => due.AddMonths(3),
        Yearly => due.AddYears(1),
        _ => throw new ArgumentOutOfRangeException(nameof(recurrence), recurrence, "Not a recurring item.")
    };
}

public static class CalendarStatuses
{
    public const string Open = "open", Done = "done", Cancelled = "cancelled";
    public static readonly string[] All = { Open, Done, Cancelled };
}

// ---------------------------------------------------------------- Inputs

public sealed class CorporateProfileInput
{
    public string? LegalForm { get; set; }
    public DateOnly? IncorporatedOn { get; set; }
    public bool? ClearIncorporatedOn { get; set; }
    /// <summary>Issued share capital as a decimal string in the currency, for example "100000.00".</summary>
    public string? ShareCapital { get; set; }
    public string? ShareCapitalCurrency { get; set; }
    public bool? ClearShareCapital { get; set; }
    public string? Purpose { get; set; }
}

public sealed class CorporatePartyInput
{
    public string? Kind { get; set; }
    public string? Name { get; set; }
    public string? CountryCode { get; set; }
    public string? RegistrationNumber { get; set; }
    public string? Notes { get; set; }
    public string? Status { get; set; }
}

public sealed class CorporateOwnershipInput
{
    /// <summary>Key of the owning legal entity of the group; or <see cref="OwnerPartyId"/>.</summary>
    public string? OwnerEntity { get; set; }
    public Guid? OwnerPartyId { get; set; }
    public decimal? SharesPercent { get; set; }
    public decimal? VotingPercent { get; set; }
    public bool? ClearVotingPercent { get; set; }
    public string? ShareClass { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public string? EvidenceReference { get; set; }
}

public sealed class CorporateEndInput
{
    /// <summary>The first day the holding or office no longer applies. Defaults to today.</summary>
    public DateOnly? EndsOn { get; set; }
    public string? EvidenceReference { get; set; }
}

public sealed class CorporateAppointmentInput
{
    public Guid? PartyId { get; set; }
    /// <summary>Key of another legal entity of the group that holds the office.</summary>
    public string? HolderEntity { get; set; }
    public string? Role { get; set; }
    public string? Title { get; set; }
    public string? Responsibilities { get; set; }
    public string? SigningAuthority { get; set; }
    public DateOnly? StartsOn { get; set; }
    public string? EvidenceReference { get; set; }
}

public sealed class BoardResolutionInput
{
    public string? Body { get; set; }
    public string? Title { get; set; }
    public string? Text { get; set; }
    public DateOnly? MeetingOn { get; set; }
    public bool? ClearMeetingOn { get; set; }
    public DateOnly? EffectiveOn { get; set; }
    public bool? ClearEffectiveOn { get; set; }
}

public sealed class GovernanceCalendarInput
{
    public string? Title { get; set; }
    public string? Kind { get; set; }
    public DateOnly? DueOn { get; set; }
    public string? Recurrence { get; set; }
    public string? Notes { get; set; }
    public string? OwnerEmail { get; set; }
}

public sealed class GovernanceCalendarQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? Entity { get; set; }
    public bool IncludeDone { get; set; }
}

// ---------------------------------------------------------------- Results

public sealed record CorporateEntityRefDto(string Key, string Name, string CountryCode, string Status);

public sealed record CorporatePartyDto(Guid Id, string Kind, string Name, string? CountryCode, string? RegistrationNumber, string? Notes,
    string Status, int Holdings, int Appointments, DateTime CreatedAtUtc, DateTime? UpdatedAtUtc);

public sealed record CorporatePartyListDto(List<CorporatePartyDto> Items, bool CanCreate, bool CanUpdate);

public sealed record CorporateProfileDto(string? LegalForm, DateOnly? IncorporatedOn, string? ShareCapital, string? ShareCapitalCurrency,
    string? Purpose, int StructureVersion, DateTime? UpdatedAtUtc);

/// <summary>A shareholding. The owner is an entity of the group (<see cref="OwnerEntity"/>), a party, or, when the reader may
/// not see the owning entity, neither (<see cref="OwnerHidden"/>).</summary>
public sealed record CorporateOwnershipDto(Guid Id, string HeldEntity, string OwnerType, CorporateEntityRefDto? OwnerEntity,
    CorporatePartyDto? OwnerParty, bool OwnerHidden, decimal SharesPercent, decimal? VotingPercent, string? ShareClass,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo, bool Current, string? EvidenceReference, DateTime CreatedAtUtc, DateTime? UpdatedAtUtc);

public sealed record CorporateAppointmentDto(Guid Id, string Entity, string Role, string? Title, CorporatePartyDto? Party,
    CorporateEntityRefDto? HolderEntity, bool HolderHidden, string? Responsibilities, string SigningAuthority, DateOnly StartsOn,
    DateOnly? EndsOn, bool Current, string? EvidenceReference, DateTime CreatedAtUtc, DateTime? UpdatedAtUtc);

public sealed record BoardResolutionAccessDto(bool CanEdit, bool CanRequestAdoption, string? AdoptionBlockedBecause);

public sealed record BoardResolutionDto(Guid Id, string Entity, string Body, string Title, string Text, DateOnly? MeetingOn,
    DateOnly? EffectiveOn, string Status, int? Number, DateTime? AdoptedAtUtc, Guid? AdoptedApprovalId, Guid? PendingApprovalId,
    DateTime CreatedAtUtc, DateTime? UpdatedAtUtc, BoardResolutionAccessDto Access);

public sealed record GovernanceCalendarItemDto(Guid? Id, string Entity, string EntityName, string Title, string Kind, DateOnly DueOn,
    string Recurrence, string? Notes, string? OwnerEmail, string Status, bool Overdue, bool Derived, string? Link,
    DateTime? CompletedAtUtc, Guid? NextItemId, bool CanUpdate);

public sealed record GovernanceCalendarDto(DateOnly From, DateOnly To, List<GovernanceCalendarItemDto> Items);

public sealed record CorporateEntityAccessDto(bool CanUpdate, bool CanRequestAdoption, bool CanReadParties, bool CanCreateParties);

public sealed record CorporateEntityDto(CorporateEntityRefDto Entity, string LegalName, string? RegistrationNumber, CorporateProfileDto Profile,
    List<CorporateOwnershipDto> Owners, decimal CurrentSharesPercent, List<CorporateOwnershipDto> Holdings,
    List<CorporateAppointmentDto> Appointments, List<BoardResolutionDto> Resolutions, List<GovernanceCalendarItemDto> Calendar,
    CorporateEntityAccessDto Access);

/// <summary>An entity in the structure chart, with what the reader may know about its owners.</summary>
public sealed record CorporateStructureNodeDto(CorporateEntityRefDto Entity, string? LegalForm, bool IsTopParent,
    decimal OwnedByVisibleEntitiesPercent, decimal OwnedByPartiesPercent, decimal OwnedByHiddenEntitiesPercent,
    List<CorporateGroupInterestDto> GroupInterest, int Directors, int OpenCalendarItems);

/// <summary>Look-through interest of a top parent in the entity: the products of the percentages along every chain of holdings, added up.</summary>
public sealed record CorporateGroupInterestDto(string TopParent, decimal Percent);

public sealed record CorporateStructureEdgeDto(Guid Id, string Owner, string Held, decimal SharesPercent, decimal? VotingPercent);

public sealed record CorporateStructureDto(DateOnly AsOf, List<CorporateStructureNodeDto> Nodes, List<CorporateStructureEdgeDto> Edges,
    bool SomeEntitiesHidden);

public sealed record CorporateCatalogDto(IReadOnlyList<string> Roles, IReadOnlyList<string> Signing, IReadOnlyList<string> Bodies,
    IReadOnlyList<string> CalendarKinds, IReadOnlyList<string> Recurrences, IReadOnlyList<string> PartyKinds);
