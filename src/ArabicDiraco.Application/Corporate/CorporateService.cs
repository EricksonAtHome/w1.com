using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Events;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Ledger;
using ArabicDiraco.Application.Legal;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Corporate;

/// <summary>
/// The group's corporate structure (DIRACO 3.0 §2): corporate profile, shareholdings, appointments and the structure
/// chart. Every legal entity is its own permission resource (<c>corporate:{key}</c>); reading the holding shows nothing
/// of a subsidiary the reader may not read, except the share of it held by entities they can't see, without names.
/// Every change is audited and published as an event.
/// </summary>
public sealed class CorporateService
{
    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;

    public CorporateService(IApplicationDbContext db, CmsAccessService access)
    {
        _db = db;
        _access = access;
    }

    internal CmsAccessService Access => _access;

    public static CorporateCatalogDto Catalog { get; } = new(CorporateRoles.All, CorporateSigning.All, ResolutionBodies.All,
        CalendarKinds.All, CalendarRecurrences.All, CorporatePartyKinds.All);

    internal static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    // ---------------------------------------------------------------- Loading and permissions

    /// <summary>An entity the reader may at least read the corporate record of; otherwise "not found", so keys don't leak.</summary>
    internal async Task<LegalEntity> LoadEntityAsync(string key, string action, CancellationToken ct)
    {
        _access.RequireUserId();
        var entity = await _db.LegalEntities.AsNoTracking().FirstOrDefaultAsync(e => e.Key == key, ct);
        var resource = entity is null ? null : CorporateResources.Entity(entity.Key);
        if (entity is null || !await _access.CanRequestAsync(resource!, CmsActions.Read, ct)) throw CmsException.NotFound("The legal entity");
        await _access.RequireAsync(resource!, action, ct);
        return entity;
    }

    /// <summary>Keys of the entities whose corporate record the reader may read.</summary>
    internal async Task<HashSet<Guid>> ReadableEntityIdsAsync(IEnumerable<LegalEntity> entities, CancellationToken ct)
    {
        var readable = new HashSet<Guid>();
        foreach (var e in entities)
            if (await _access.CanAsync(CorporateResources.Entity(e.Key), CmsActions.Read, ct)) readable.Add(e.Id);
        return readable;
    }

    private static CorporateEntityRefDto Ref(LegalEntity e) => new(e.Key, e.Name, e.CountryCode, e.Status);

    /// <summary>
    /// Changes the structure version of each entity's profile (creating it if needed), so a second writer working from the
    /// same state fails with a concurrency conflict instead of both passing the 100 % and circle checks.
    /// </summary>
    private async Task BumpStructureAsync(IEnumerable<Guid> entityIds, CancellationToken ct)
    {
        foreach (var id in entityIds.Distinct())
        {
            var profile = await _db.CorporateProfiles.FirstOrDefaultAsync(p => p.LegalEntityId == id, ct);
            if (profile is null) _db.CorporateProfiles.Add(new CorporateProfile { LegalEntityId = id, StructureVersion = 1, UpdatedById = _access.Context.UserId });
            else profile.StructureVersion++;
        }
    }

    private async Task SaveStructureAsync(CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || IsUniqueViolation(ex))
        {
            throw CmsException.Conflict("STRUCTURE_CHANGED", "Someone else changed this company's owners at the same time. Reload and try again.");
        }
    }

    internal static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException?.GetType().GetProperty("SqlState")?.GetValue(ex.InnerException) as string == "23505";

    // ---------------------------------------------------------------- Parties

    public async Task<CorporatePartyListDto> PartiesAsync(string? query, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(CorporateResources.Parties, CmsActions.Read, ct);
        var parties = await _db.CorporateParties.AsNoTracking().OrderBy(p => p.Name).ToListAsync(ct);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim();
            parties = parties.Where(p => p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || (p.RegistrationNumber ?? "").Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        var counts = await PartyCountsAsync(parties.Select(p => p.Id).ToList(), ct);
        return new CorporatePartyListDto(parties.Select(p => PartyDto(p, counts)).ToList(),
            await _access.CanAsync(CorporateResources.Parties, CmsActions.Create, ct),
            await _access.CanAsync(CorporateResources.Parties, CmsActions.Update, ct));
    }

    public async Task<CorporatePartyDto> CreatePartyAsync(CorporatePartyInput input, CancellationToken ct)
    {
        var userId = _access.RequireUserId();
        await _access.RequireAsync(CorporateResources.Parties, CmsActions.Create, ct);
        var party = new CorporateParty { CreatedById = userId, UpdatedById = userId, Status = CorporatePartyStatuses.Active };
        var errors = new CmsValidationErrors();
        ApplyParty(party, input, errors, isNew: true);
        if (errors.Count > 0) throw CmsException.Invalid("Check the person or organisation.", errors);
        _db.CorporateParties.Add(party);
        CmsAudit.Add(_db, _access.Context, "corporate.party.create", "corporate-party", party.Id.ToString(), new { party.Kind }, after: PartySnapshot(party));
        await _db.SaveChangesAsync(ct);
        return PartyDto(party, new());
    }

    public async Task<CorporatePartyDto> UpdatePartyAsync(Guid id, CorporatePartyInput input, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(CorporateResources.Parties, CmsActions.Update, ct);
        var party = await _db.CorporateParties.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw CmsException.NotFound("The person or organisation");
        var before = PartySnapshot(party);
        var errors = new CmsValidationErrors();
        ApplyParty(party, input, errors, isNew: false);
        if (errors.Count > 0) throw CmsException.Invalid("Check the person or organisation.", errors);
        party.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "corporate.party.update", "corporate-party", party.Id.ToString(), new { party.Kind }, before, PartySnapshot(party));
        await _db.SaveChangesAsync(ct);
        return PartyDto(party, await PartyCountsAsync(new List<Guid> { party.Id }, ct));
    }

    private static void ApplyParty(CorporateParty party, CorporatePartyInput input, CmsValidationErrors errors, bool isNew)
    {
        if (isNew || input.Kind is not null)
        {
            var kind = (input.Kind ?? string.Empty).Trim().ToLowerInvariant();
            if (!CorporatePartyKinds.All.Contains(kind)) errors.AddOnce("kind", "Choose person or organisation.");
            else if (!isNew && kind != party.Kind) errors.AddOnce("kind", "Can't change. Add a new entry instead.");
            else party.Kind = kind;
        }
        if (isNew || input.Name is not null) party.Name = LegalCodes.Text(input.Name, 2, 200, errors, "name", true) ?? party.Name;
        if (input.CountryCode is not null)
            party.CountryCode = string.IsNullOrWhiteSpace(input.CountryCode) ? null : LegalCodes.Country(input.CountryCode, errors, "countryCode");
        if (input.RegistrationNumber is not null) party.RegistrationNumber = LegalCodes.Text(input.RegistrationNumber, 1, 64, errors, "registrationNumber", false);
        if (input.Notes is not null) party.Notes = LegalCodes.Text(input.Notes, 1, 1000, errors, "notes", false);
        if (input.Status is not null)
        {
            if (!CorporatePartyStatuses.All.Contains(input.Status)) errors.AddOnce("status", "Use active or inactive.");
            else party.Status = input.Status;
        }
        if (party.Kind == CorporatePartyKinds.Person && party.RegistrationNumber is not null)
            errors.AddOnce("registrationNumber", "Only organisations have a registration number.");
    }

    private async Task<Dictionary<Guid, (int Holdings, int Appointments)>> PartyCountsAsync(List<Guid> ids, CancellationToken ct)
    {
        var today = Today;
        var holdings = await _db.CorporateOwnerships.AsNoTracking()
            .Where(o => o.OwnerPartyId != null && ids.Contains(o.OwnerPartyId.Value) && (o.EffectiveTo == null || o.EffectiveTo > today))
            .GroupBy(o => o.OwnerPartyId!.Value).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var appointments = await _db.CorporateAppointments.AsNoTracking()
            .Where(a => a.PartyId != null && ids.Contains(a.PartyId.Value) && (a.EndsOn == null || a.EndsOn > today))
            .GroupBy(a => a.PartyId!.Value).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        return ids.ToDictionary(id => id, id => (holdings.FirstOrDefault(h => h.Key == id)?.Count ?? 0, appointments.FirstOrDefault(a => a.Key == id)?.Count ?? 0));
    }

    internal static CorporatePartyDto PartyDto(CorporateParty p, Dictionary<Guid, (int Holdings, int Appointments)> counts)
    {
        var c = counts.GetValueOrDefault(p.Id);
        return new CorporatePartyDto(p.Id, p.Kind, p.Name, p.CountryCode, p.RegistrationNumber, p.Notes, p.Status, c.Holdings, c.Appointments, p.CreatedAtUtc, p.UpdatedAtUtc);
    }

    private static object PartySnapshot(CorporateParty p) => new { p.Kind, p.Name, p.CountryCode, p.RegistrationNumber, p.Notes, p.Status };

    // ---------------------------------------------------------------- Profile

    public async Task<CorporateProfileDto> UpdateProfileAsync(string key, CorporateProfileInput input, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(key, CmsActions.Update, ct);
        var profile = await _db.CorporateProfiles.FirstOrDefaultAsync(p => p.LegalEntityId == entity.Id, ct);
        var isNew = profile is null;
        profile ??= new CorporateProfile { LegalEntityId = entity.Id };
        var before = ProfileSnapshot(profile);
        var errors = new CmsValidationErrors();
        if (input.LegalForm is not null) profile.LegalForm = LegalCodes.Text(input.LegalForm, 1, 40, errors, "legalForm", false);
        if (input.ClearIncorporatedOn == true) profile.IncorporatedOn = null;
        else if (input.IncorporatedOn is { } inc)
        {
            if (inc > Today) errors.AddOnce("incorporatedOn", "Can't be in the future.");
            else profile.IncorporatedOn = inc;
        }
        if (input.Purpose is not null) profile.Purpose = LegalCodes.Text(input.Purpose, 1, 2000, errors, "purpose", false);
        if (input.ClearShareCapital == true) { profile.ShareCapitalMinor = null; profile.ShareCapitalCurrency = null; }
        else if (input.ShareCapital is not null || input.ShareCapitalCurrency is not null)
        {
            var code = (input.ShareCapitalCurrency ?? profile.ShareCapitalCurrency ?? entity.FunctionalCurrency).Trim().ToUpperInvariant();
            var currency = await _db.LedgerCurrencies.AsNoTracking().FirstOrDefaultAsync(c => c.Code == code, ct);
            if (currency is null) errors.AddOnce("shareCapitalCurrency", "Choose a currency the platform knows, such as AED or EUR.");
            else
            {
                var text = input.ShareCapital ?? (profile.ShareCapitalMinor is { } m ? LedgerMoney.Format(m, currency.MinorUnits) : null);
                var minor = LedgerMoney.ParseMinor(text, currency.MinorUnits, out var error);
                if (minor is null) errors.AddOnce("shareCapital", error ?? "Enter an amount.");
                else if (minor <= 0) errors.AddOnce("shareCapital", "Must be more than zero.");
                else { profile.ShareCapitalMinor = minor; profile.ShareCapitalCurrency = code; }
            }
        }
        if (errors.Count > 0) throw CmsException.Invalid("Check the corporate details.", errors);
        profile.UpdatedById = _access.Context.UserId;
        if (isNew) _db.CorporateProfiles.Add(profile);
        CmsAudit.Add(_db, _access.Context, "corporate.profile.update", "corporate-profile", entity.Id.ToString(), new { entity = entity.Key },
            before, ProfileSnapshot(profile));
        await SaveStructureAsync(ct);
        return await ProfileDtoAsync(profile, ct);
    }

    internal async Task<CorporateProfileDto> ProfileDtoAsync(CorporateProfile? p, CancellationToken ct)
    {
        if (p is null) return new CorporateProfileDto(null, null, null, null, null, 0, null);
        string? capital = null;
        if (p.ShareCapitalMinor is { } minor && p.ShareCapitalCurrency is { } code)
        {
            var units = await _db.LedgerCurrencies.AsNoTracking().Where(c => c.Code == code).Select(c => (int?)c.MinorUnits).FirstOrDefaultAsync(ct) ?? 2;
            capital = LedgerMoney.Format(minor, units);
        }
        return new CorporateProfileDto(p.LegalForm, p.IncorporatedOn, capital, p.ShareCapitalCurrency, p.Purpose, p.StructureVersion, p.UpdatedAtUtc);
    }

    private static object ProfileSnapshot(CorporateProfile p) =>
        new { p.LegalForm, IncorporatedOn = p.IncorporatedOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), p.ShareCapitalMinor, p.ShareCapitalCurrency, p.Purpose };

    // ---------------------------------------------------------------- Shareholdings

    private async Task<List<HoldingSpan>> SpansAsync(CancellationToken ct) =>
        (await _db.CorporateOwnerships.AsNoTracking().ToListAsync(ct))
        .Select(o => new HoldingSpan(o.Id, o.HeldEntityId, o.OwnerEntityId, o.SharesPercent, o.EffectiveFrom, o.EffectiveTo)).ToList();

    public async Task<CorporateOwnershipDto> AddOwnershipAsync(string key, CorporateOwnershipInput input, CancellationToken ct)
    {
        var held = await LoadEntityAsync(key, CmsActions.Update, ct);
        var errors = new CmsValidationErrors();
        LegalEntity? ownerEntity = null;
        CorporateParty? ownerParty = null;
        var hasEntity = !string.IsNullOrWhiteSpace(input.OwnerEntity);
        if (hasEntity == (input.OwnerPartyId is not null)) errors.AddOnce("owner", "Choose either an entity of the group or a person or organisation.");
        else if (hasEntity)
        {
            var ownerKey = input.OwnerEntity!.Trim().ToLowerInvariant();
            ownerEntity = await _db.LegalEntities.AsNoTracking().FirstOrDefaultAsync(e => e.Key == ownerKey, ct);
            // The owner must be an entity the user may read; it changes that entity's holdings too.
            if (ownerEntity is null || !await _access.CanAsync(CorporateResources.Entity(ownerEntity.Key), CmsActions.Read, ct))
                errors.AddOnce("ownerEntity", "Choose an entity of the group you can see.");
            else if (ownerEntity.Id == held.Id) errors.AddOnce("ownerEntity", "A company can't hold its own shares here.");
        }
        else
        {
            ownerParty = await _db.CorporateParties.AsNoTracking().FirstOrDefaultAsync(p => p.Id == input.OwnerPartyId, ct);
            if (ownerParty is null) errors.AddOnce("ownerPartyId", "Choose a person or organisation.");
            else if (ownerParty.Status != CorporatePartyStatuses.Active) errors.AddOnce("ownerPartyId", "This person or organisation is inactive.");
        }

        var holding = new CorporateOwnership
        {
            HeldEntityId = held.Id, OwnerEntityId = ownerEntity?.Id, OwnerPartyId = ownerParty?.Id,
            EffectiveFrom = input.EffectiveFrom ?? Today, CreatedById = _access.Context.UserId, UpdatedById = _access.Context.UserId
        };
        ApplyShares(holding, input, errors, isNew: true);
        if (errors.Count > 0) throw CmsException.Invalid("Check the shareholding.", errors);

        await CheckStructureAsync(holding, errors, ct);
        if (errors.Count > 0) throw CmsException.Invalid("Check the shareholding.", errors);

        _db.CorporateOwnerships.Add(holding);
        await BumpStructureAsync(ownerEntity is null ? new[] { held.Id } : new[] { held.Id, ownerEntity.Id }, ct);
        CmsAudit.Add(_db, _access.Context, "corporate.ownership.add", "corporate-ownership", holding.Id.ToString(), new { entity = held.Key },
            after: OwnershipSnapshot(holding, ownerEntity?.Key));
        StageOwnershipEvent(holding, held.Key, ownerEntity?.Key, "added");
        await SaveStructureAsync(ct);
        return await OwnershipDtoAsync(holding, ct);
    }

    public async Task<CorporateOwnershipDto> UpdateOwnershipAsync(string key, Guid id, CorporateOwnershipInput input, CancellationToken ct)
    {
        var held = await LoadEntityAsync(key, CmsActions.Update, ct);
        var holding = await _db.CorporateOwnerships.FirstOrDefaultAsync(o => o.Id == id && o.HeldEntityId == held.Id, ct)
                      ?? throw CmsException.NotFound("The shareholding");
        if (holding.EffectiveTo is not null) throw CmsException.Conflict("HOLDING_ENDED", "An ended shareholding can't be changed. Add a new one.");
        if (input.OwnerEntity is not null || input.OwnerPartyId is not null)
            throw CmsException.Invalid("The owner of a shareholding can't change. End it and add a new one.", new { owner = "Can't change." });
        var ownerKey = holding.OwnerEntityId is { } oid ? await _db.LegalEntities.AsNoTracking().Where(e => e.Id == oid).Select(e => e.Key).FirstAsync(ct) : null;
        var before = OwnershipSnapshot(holding, ownerKey);
        var errors = new CmsValidationErrors();
        ApplyShares(holding, input, errors, isNew: false);
        if (input.EffectiveFrom is { } from) holding.EffectiveFrom = from;
        if (errors.Count > 0) throw CmsException.Invalid("Check the shareholding.", errors);
        await CheckStructureAsync(holding, errors, ct);
        if (errors.Count > 0) throw CmsException.Invalid("Check the shareholding.", errors);

        holding.UpdatedById = _access.Context.UserId;
        await BumpStructureAsync(holding.OwnerEntityId is { } o ? new[] { held.Id, o } : new[] { held.Id }, ct);
        CmsAudit.Add(_db, _access.Context, "corporate.ownership.update", "corporate-ownership", holding.Id.ToString(), new { entity = held.Key },
            before, OwnershipSnapshot(holding, ownerKey));
        StageOwnershipEvent(holding, held.Key, ownerKey, "updated");
        await SaveStructureAsync(ct);
        return await OwnershipDtoAsync(holding, ct);
    }

    public async Task<CorporateOwnershipDto> EndOwnershipAsync(string key, Guid id, CorporateEndInput input, CancellationToken ct)
    {
        var held = await LoadEntityAsync(key, CmsActions.Update, ct);
        var holding = await _db.CorporateOwnerships.FirstOrDefaultAsync(o => o.Id == id && o.HeldEntityId == held.Id, ct)
                      ?? throw CmsException.NotFound("The shareholding");
        if (holding.EffectiveTo is not null) throw CmsException.Conflict("HOLDING_ENDED", "This shareholding has already ended.");
        var ends = input.EndsOn ?? Today;
        var errors = new CmsValidationErrors();
        if (ends <= holding.EffectiveFrom) errors.AddOnce("endsOn", $"Must be after the start ({holding.EffectiveFrom:yyyy-MM-dd}).");
        if (input.EvidenceReference is not null) holding.EvidenceReference = LegalCodes.Text(input.EvidenceReference, 1, 200, errors, "evidenceReference", false);
        if (errors.Count > 0) throw CmsException.Invalid("Check the end of the shareholding.", errors);
        var ownerKey = holding.OwnerEntityId is { } oid ? await _db.LegalEntities.AsNoTracking().Where(e => e.Id == oid).Select(e => e.Key).FirstAsync(ct) : null;
        var before = OwnershipSnapshot(holding, ownerKey);
        holding.EffectiveTo = ends;
        holding.UpdatedById = _access.Context.UserId;
        await BumpStructureAsync(holding.OwnerEntityId is { } o ? new[] { held.Id, o } : new[] { held.Id }, ct);
        CmsAudit.Add(_db, _access.Context, "corporate.ownership.end", "corporate-ownership", holding.Id.ToString(), new { entity = held.Key },
            before, OwnershipSnapshot(holding, ownerKey));
        StageOwnershipEvent(holding, held.Key, ownerKey, "ended");
        await SaveStructureAsync(ct);
        return await OwnershipDtoAsync(holding, ct);
    }

    private static void ApplyShares(CorporateOwnership holding, CorporateOwnershipInput input, CmsValidationErrors errors, bool isNew)
    {
        if (isNew || input.SharesPercent is not null)
        {
            var shares = input.SharesPercent;
            if (shares is null) errors.AddOnce("sharesPercent", "Fill this in.");
            else if (shares <= 0 || shares > 100) errors.AddOnce("sharesPercent", "Use more than 0 and at most 100.");
            else if (decimal.Round(shares.Value, 4) != shares.Value) errors.AddOnce("sharesPercent", "Use at most 4 decimals.");
            else holding.SharesPercent = shares.Value;
        }
        if (input.ClearVotingPercent == true) holding.VotingPercent = null;
        else if (input.VotingPercent is { } votes)
        {
            if (votes < 0 || votes > 100) errors.AddOnce("votingPercent", "Use 0 to 100.");
            else if (decimal.Round(votes, 4) != votes) errors.AddOnce("votingPercent", "Use at most 4 decimals.");
            else holding.VotingPercent = votes;
        }
        if (input.ShareClass is not null) holding.ShareClass = LegalCodes.Text(input.ShareClass, 1, 40, errors, "shareClass", false);
        if (input.EvidenceReference is not null) holding.EvidenceReference = LegalCodes.Text(input.EvidenceReference, 1, 200, errors, "evidenceReference", false);
        if (input.EffectiveFrom is { } from && from > Today.AddYears(1)) errors.AddOnce("effectiveFrom", "Use a date at most a year ahead.");
    }

    /// <summary>At most 100 % on every day, and no company ends up holding itself through others.</summary>
    private async Task CheckStructureAsync(CorporateOwnership holding, CmsValidationErrors errors, CancellationToken ct)
    {
        var spans = await SpansAsync(ct);
        var candidate = new HoldingSpan(holding.Id, holding.HeldEntityId, holding.OwnerEntityId, holding.SharesPercent, holding.EffectiveFrom, holding.EffectiveTo);
        var total = CorporateStructureMath.MaxTotal(spans, candidate);
        if (total > 100m)
            errors.AddOnce("sharesPercent", $"With this, more than 100 % of the shares would be held ({total.ToString("0.####", CultureInfo.InvariantCulture)} %). End or correct another holding first.");
        if (holding.OwnerEntityId is { } owner &&
            CorporateStructureMath.WouldCreateCycle(spans, owner, holding.HeldEntityId, holding.EffectiveFrom, holding.EffectiveTo, holding.Id))
            errors.AddOnce("ownerEntity", "This would make the company hold itself through other companies of the group.");
    }

    private void StageOwnershipEvent(CorporateOwnership h, string heldKey, string? ownerKey, string change) =>
        PlatformEvents.Stage(_db, "corporate.ownership.changed", 1, new
        {
            ownershipId = h.Id, heldEntity = heldKey, change, ownerType = h.OwnerEntityId is null ? "party" : "entity",
            ownerEntity = ownerKey, ownerPartyId = h.OwnerPartyId, sharesPercent = h.SharesPercent, votingPercent = h.VotingPercent,
            effectiveFrom = h.EffectiveFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            effectiveTo = h.EffectiveTo?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        }, actorUserId: _access.Context.UserId, correlationId: CorrelationId());

    internal string? CorrelationId() => _access.Context.Approval is { } a ? $"approval:{a.RequestId}" : null;

    private static object OwnershipSnapshot(CorporateOwnership o, string? ownerKey) => new
    {
        ownerEntity = ownerKey, o.OwnerPartyId, o.SharesPercent, o.VotingPercent, o.ShareClass,
        EffectiveFrom = o.EffectiveFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        EffectiveTo = o.EffectiveTo?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), o.EvidenceReference
    };

    private async Task<CorporateOwnershipDto> OwnershipDtoAsync(CorporateOwnership o, CancellationToken ct)
    {
        var entities = await _db.LegalEntities.AsNoTracking().ToListAsync(ct);
        var readable = await ReadableEntityIdsAsync(entities, ct);
        var parties = o.OwnerPartyId is { } pid ? await _db.CorporateParties.AsNoTracking().Where(p => p.Id == pid).ToListAsync(ct) : new List<CorporateParty>();
        return OwnershipDto(o, entities.ToDictionary(e => e.Id), parties.ToDictionary(p => p.Id), readable, Today);
    }

    internal static CorporateOwnershipDto OwnershipDto(CorporateOwnership o, Dictionary<Guid, LegalEntity> entities, Dictionary<Guid, CorporateParty> parties,
        HashSet<Guid> readable, DateOnly today)
    {
        var held = entities[o.HeldEntityId].Key;
        CorporateEntityRefDto? ownerEntity = null;
        var hidden = false;
        if (o.OwnerEntityId is { } oid)
        {
            if (readable.Contains(oid)) ownerEntity = Ref(entities[oid]);
            else hidden = true;
        }
        var party = o.OwnerPartyId is { } pid && parties.TryGetValue(pid, out var p) ? PartyDto(p, new()) : null;
        var span = new HoldingSpan(o.Id, o.HeldEntityId, o.OwnerEntityId, o.SharesPercent, o.EffectiveFrom, o.EffectiveTo);
        return new CorporateOwnershipDto(o.Id, held, o.OwnerEntityId is null ? "party" : "entity", ownerEntity, party, hidden,
            o.SharesPercent, o.VotingPercent, o.ShareClass, o.EffectiveFrom, o.EffectiveTo, span.ActiveOn(today),
            hidden ? null : o.EvidenceReference, o.CreatedAtUtc, o.UpdatedAtUtc);
    }

    // ---------------------------------------------------------------- Appointments

    public async Task<CorporateAppointmentDto> AddAppointmentAsync(string key, CorporateAppointmentInput input, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(key, CmsActions.Update, ct);
        var errors = new CmsValidationErrors();
        CorporateParty? party = null;
        LegalEntity? holder = null;
        var hasEntity = !string.IsNullOrWhiteSpace(input.HolderEntity);
        if (hasEntity == (input.PartyId is not null)) errors.AddOnce("holder", "Choose either a person or organisation, or an entity of the group.");
        else if (hasEntity)
        {
            var holderKey = input.HolderEntity!.Trim().ToLowerInvariant();
            holder = await _db.LegalEntities.AsNoTracking().FirstOrDefaultAsync(e => e.Key == holderKey, ct);
            if (holder is null || !await _access.CanAsync(CorporateResources.Entity(holder.Key), CmsActions.Read, ct))
                errors.AddOnce("holderEntity", "Choose an entity of the group you can see.");
            else if (holder.Id == entity.Id) errors.AddOnce("holderEntity", "A company can't hold an office in itself.");
        }
        else
        {
            party = await _db.CorporateParties.AsNoTracking().FirstOrDefaultAsync(p => p.Id == input.PartyId, ct);
            if (party is null) errors.AddOnce("partyId", "Choose a person or organisation.");
            else if (party.Status != CorporatePartyStatuses.Active) errors.AddOnce("partyId", "This person or organisation is inactive.");
        }
        var appointment = new CorporateAppointment
        {
            LegalEntityId = entity.Id, PartyId = party?.Id, HolderEntityId = holder?.Id, StartsOn = input.StartsOn ?? Today,
            CreatedById = _access.Context.UserId, UpdatedById = _access.Context.UserId
        };
        ApplyAppointment(appointment, input, errors, isNew: true);
        if (errors.Count > 0) throw CmsException.Invalid("Check the appointment.", errors);

        _db.CorporateAppointments.Add(appointment);
        CmsAudit.Add(_db, _access.Context, "corporate.appointment.add", "corporate-appointment", appointment.Id.ToString(), new { entity = entity.Key },
            after: AppointmentSnapshot(appointment, holder?.Key));
        StageAppointmentEvent(appointment, entity.Key, holder?.Key, "added");
        await _db.SaveChangesAsync(ct);
        return await AppointmentDtoAsync(appointment, ct);
    }

    public async Task<CorporateAppointmentDto> UpdateAppointmentAsync(string key, Guid id, CorporateAppointmentInput input, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(key, CmsActions.Update, ct);
        var appointment = await _db.CorporateAppointments.FirstOrDefaultAsync(a => a.Id == id && a.LegalEntityId == entity.Id, ct)
                          ?? throw CmsException.NotFound("The appointment");
        if (appointment.EndsOn is not null) throw CmsException.Conflict("APPOINTMENT_ENDED", "An ended appointment can't be changed. Add a new one.");
        if (input.PartyId is not null || input.HolderEntity is not null)
            throw CmsException.Invalid("Who holds an office can't change. End it and add a new appointment.", new { holder = "Can't change." });
        var holderKey = await HolderKeyAsync(appointment, ct);
        var before = AppointmentSnapshot(appointment, holderKey);
        var errors = new CmsValidationErrors();
        ApplyAppointment(appointment, input, errors, isNew: false);
        if (errors.Count > 0) throw CmsException.Invalid("Check the appointment.", errors);
        appointment.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "corporate.appointment.update", "corporate-appointment", appointment.Id.ToString(), new { entity = entity.Key },
            before, AppointmentSnapshot(appointment, holderKey));
        StageAppointmentEvent(appointment, entity.Key, holderKey, "updated");
        await _db.SaveChangesAsync(ct);
        return await AppointmentDtoAsync(appointment, ct);
    }

    public async Task<CorporateAppointmentDto> EndAppointmentAsync(string key, Guid id, CorporateEndInput input, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(key, CmsActions.Update, ct);
        var appointment = await _db.CorporateAppointments.FirstOrDefaultAsync(a => a.Id == id && a.LegalEntityId == entity.Id, ct)
                          ?? throw CmsException.NotFound("The appointment");
        if (appointment.EndsOn is not null) throw CmsException.Conflict("APPOINTMENT_ENDED", "This appointment has already ended.");
        var ends = input.EndsOn ?? Today;
        var errors = new CmsValidationErrors();
        if (ends <= appointment.StartsOn) errors.AddOnce("endsOn", $"Must be after the start ({appointment.StartsOn:yyyy-MM-dd}).");
        if (input.EvidenceReference is not null) appointment.EvidenceReference = LegalCodes.Text(input.EvidenceReference, 1, 200, errors, "evidenceReference", false);
        if (errors.Count > 0) throw CmsException.Invalid("Check the end of the appointment.", errors);
        var holderKey = await HolderKeyAsync(appointment, ct);
        var before = AppointmentSnapshot(appointment, holderKey);
        appointment.EndsOn = ends;
        appointment.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "corporate.appointment.end", "corporate-appointment", appointment.Id.ToString(), new { entity = entity.Key },
            before, AppointmentSnapshot(appointment, holderKey));
        StageAppointmentEvent(appointment, entity.Key, holderKey, "ended");
        await _db.SaveChangesAsync(ct);
        return await AppointmentDtoAsync(appointment, ct);
    }

    private static void ApplyAppointment(CorporateAppointment a, CorporateAppointmentInput input, CmsValidationErrors errors, bool isNew)
    {
        if (isNew || input.Role is not null)
        {
            var role = (input.Role ?? string.Empty).Trim().ToLowerInvariant();
            if (!CorporateRoles.All.Contains(role)) errors.AddOnce("role", "Choose a role such as director or authorised representative.");
            else a.Role = role;
        }
        if (isNew || input.SigningAuthority is not null)
        {
            var signing = (input.SigningAuthority ?? CorporateSigning.None).Trim().ToLowerInvariant();
            if (!CorporateSigning.All.Contains(signing)) errors.AddOnce("signingAuthority", "Use none, sole or joint.");
            else a.SigningAuthority = signing;
        }
        if (input.Title is not null) a.Title = LegalCodes.Text(input.Title, 1, 100, errors, "title", false);
        if (input.Responsibilities is not null) a.Responsibilities = LegalCodes.Text(input.Responsibilities, 1, 2000, errors, "responsibilities", false);
        if (input.EvidenceReference is not null) a.EvidenceReference = LegalCodes.Text(input.EvidenceReference, 1, 200, errors, "evidenceReference", false);
        if (input.StartsOn is { } starts)
        {
            if (starts > Today.AddYears(1)) errors.AddOnce("startsOn", "Use a date at most a year ahead.");
            else a.StartsOn = starts;
        }
        if (a.Role == CorporateRoles.Auditor && a.SigningAuthority != CorporateSigning.None)
            errors.AddOnce("signingAuthority", "An auditor doesn't sign for the company.");
    }

    private async Task<string?> HolderKeyAsync(CorporateAppointment a, CancellationToken ct) =>
        a.HolderEntityId is { } hid ? await _db.LegalEntities.AsNoTracking().Where(e => e.Id == hid).Select(e => e.Key).FirstAsync(ct) : null;

    private void StageAppointmentEvent(CorporateAppointment a, string entityKey, string? holderKey, string change) =>
        PlatformEvents.Stage(_db, "corporate.appointment.changed", 1, new
        {
            appointmentId = a.Id, entity = entityKey, change, role = a.Role, partyId = a.PartyId, holderEntity = holderKey,
            signingAuthority = a.SigningAuthority,
            startsOn = a.StartsOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            endsOn = a.EndsOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        }, actorUserId: _access.Context.UserId, correlationId: CorrelationId());

    private static object AppointmentSnapshot(CorporateAppointment a, string? holderKey) => new
    {
        a.PartyId, holderEntity = holderKey, a.Role, a.Title, a.Responsibilities, a.SigningAuthority,
        StartsOn = a.StartsOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        EndsOn = a.EndsOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), a.EvidenceReference
    };

    private async Task<CorporateAppointmentDto> AppointmentDtoAsync(CorporateAppointment a, CancellationToken ct)
    {
        var entities = await _db.LegalEntities.AsNoTracking().ToListAsync(ct);
        var readable = await ReadableEntityIdsAsync(entities, ct);
        var parties = a.PartyId is { } pid ? await _db.CorporateParties.AsNoTracking().Where(p => p.Id == pid).ToListAsync(ct) : new List<CorporateParty>();
        return AppointmentDto(a, entities.ToDictionary(e => e.Id), parties.ToDictionary(p => p.Id), readable, Today);
    }

    internal static CorporateAppointmentDto AppointmentDto(CorporateAppointment a, Dictionary<Guid, LegalEntity> entities, Dictionary<Guid, CorporateParty> parties,
        HashSet<Guid> readable, DateOnly today)
    {
        CorporateEntityRefDto? holder = null;
        var hidden = false;
        if (a.HolderEntityId is { } hid)
        {
            if (readable.Contains(hid)) holder = Ref(entities[hid]);
            else hidden = true;
        }
        var party = a.PartyId is { } pid && parties.TryGetValue(pid, out var p) ? PartyDto(p, new()) : null;
        var current = a.StartsOn <= today && (a.EndsOn is null || a.EndsOn > today);
        return new CorporateAppointmentDto(a.Id, entities[a.LegalEntityId].Key, a.Role, a.Title, party, holder, hidden, a.Responsibilities,
            a.SigningAuthority, a.StartsOn, a.EndsOn, current, a.EvidenceReference, a.CreatedAtUtc, a.UpdatedAtUtc);
    }

    // ---------------------------------------------------------------- Structure chart and entity page

    public async Task<CorporateStructureDto> StructureAsync(DateOnly? asOf, CancellationToken ct)
    {
        _access.RequireUserId();
        var day = asOf ?? Today;
        var entities = await _db.LegalEntities.AsNoTracking().OrderBy(e => e.Name).ToListAsync(ct);
        var readable = await ReadableEntityIdsAsync(entities, ct);
        if (readable.Count == 0) throw CmsException.Forbidden();

        var spans = await SpansAsync(ct);
        var active = spans.Where(s => s.ActiveOn(day)).ToList();
        var interest = CorporateStructureMath.GroupInterest(entities.Select(e => e.Id).ToList(), spans, day);
        var profiles = await _db.CorporateProfiles.AsNoTracking().ToDictionaryAsync(p => p.LegalEntityId, ct);
        var directors = (await _db.CorporateAppointments.AsNoTracking()
                .Where(a => a.StartsOn <= day && (a.EndsOn == null || a.EndsOn > day) && (a.Role == CorporateRoles.Director || a.Role == CorporateRoles.ManagingDirector))
                .Select(a => a.LegalEntityId).ToListAsync(ct))
            .GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
        var open = (await _db.GovernanceCalendarItems.AsNoTracking().Where(i => i.Status == CalendarStatuses.Open).Select(i => i.LegalEntityId).ToListAsync(ct))
            .GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
        var byId = entities.ToDictionary(e => e.Id);

        var nodes = new List<CorporateStructureNodeDto>();
        foreach (var e in entities.Where(e => readable.Contains(e.Id)))
        {
            var owners = active.Where(s => s.Held == e.Id).ToList();
            var visible = owners.Where(s => s.OwnerEntity is { } o && readable.Contains(o)).Sum(s => s.Shares);
            var hidden = owners.Where(s => s.OwnerEntity is { } o && !readable.Contains(o)).Sum(s => s.Shares);
            var partyShares = owners.Where(s => s.OwnerEntity is null).Sum(s => s.Shares);
            var group = interest[e.Id].Where(kv => readable.Contains(kv.Key) && kv.Key != e.Id)
                .Select(kv => new CorporateGroupInterestDto(byId[kv.Key].Key, kv.Value)).OrderByDescending(g => g.Percent).ToList();
            var isTop = !owners.Any(s => s.OwnerEntity is not null);
            nodes.Add(new CorporateStructureNodeDto(Ref(e), profiles.GetValueOrDefault(e.Id)?.LegalForm, isTop, visible, partyShares, hidden, group,
                directors.GetValueOrDefault(e.Id), open.GetValueOrDefault(e.Id)));
        }
        var edges = active.Where(s => s.OwnerEntity is { } o && readable.Contains(o) && readable.Contains(s.Held))
            .Select(s => new CorporateStructureEdgeDto(s.Id, byId[s.OwnerEntity!.Value].Key, byId[s.Held].Key, s.Shares,
                null)).ToList();
        // Voting percentages come from the stored rows (the spans keep only what the rules need).
        var votes = await _db.CorporateOwnerships.AsNoTracking().Where(o => o.VotingPercent != null).ToDictionaryAsync(o => o.Id, o => o.VotingPercent, ct);
        edges = edges.Select(e => e with { VotingPercent = votes.GetValueOrDefault(e.Id) }).ToList();
        return new CorporateStructureDto(day, nodes, edges, readable.Count < entities.Count);
    }

    public async Task<CorporateEntityDto> EntityAsync(string key, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(key, CmsActions.Read, ct);
        var today = Today;
        var resource = CorporateResources.Entity(entity.Key);
        var entities = await _db.LegalEntities.AsNoTracking().ToListAsync(ct);
        var byId = entities.ToDictionary(e => e.Id);
        var readable = await ReadableEntityIdsAsync(entities, ct);

        var ownerships = await _db.CorporateOwnerships.AsNoTracking()
            .Where(o => o.HeldEntityId == entity.Id || o.OwnerEntityId == entity.Id).ToListAsync(ct);
        var appointments = await _db.CorporateAppointments.AsNoTracking().Where(a => a.LegalEntityId == entity.Id).ToListAsync(ct);
        var partyIds = ownerships.Select(o => o.OwnerPartyId).Concat(appointments.Select(a => a.PartyId)).OfType<Guid>().Distinct().ToList();
        var parties = await _db.CorporateParties.AsNoTracking().Where(p => partyIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);

        var owners = ownerships.Where(o => o.HeldEntityId == entity.Id)
            .Select(o => OwnershipDto(o, byId, parties, readable, today))
            .OrderByDescending(o => o.Current).ThenByDescending(o => o.SharesPercent).ToList();
        // Holdings in other entities are listed only where the reader may read the held entity.
        var holdings = ownerships.Where(o => o.OwnerEntityId == entity.Id && readable.Contains(o.HeldEntityId))
            .Select(o => OwnershipDto(o, byId, parties, readable, today))
            .OrderByDescending(o => o.Current).ThenByDescending(o => o.SharesPercent).ToList();
        var appointmentDtos = appointments.Select(a => AppointmentDto(a, byId, parties, readable, today))
            .OrderByDescending(a => a.Current).ThenBy(a => Array.IndexOf(CorporateRoles.All, a.Role)).ThenBy(a => a.StartsOn).ToList();

        var profile = await _db.CorporateProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.LegalEntityId == entity.Id, ct);
        var currentShares = owners.Where(o => o.Current).Sum(o => o.SharesPercent);
        var canUpdate = await _access.CanAsync(resource, CmsActions.Update, ct);
        var canRequestAdoption = await _access.CanRequestAsync(resource, CmsActions.Publish, ct);
        return new CorporateEntityDto(Ref(entity), entity.LegalName, entity.RegistrationNumber, await ProfileDtoAsync(profile, ct),
            owners, currentShares, holdings, appointmentDtos, new List<BoardResolutionDto>(), new List<GovernanceCalendarItemDto>(),
            new CorporateEntityAccessDto(canUpdate, canRequestAdoption,
                await _access.CanAsync(CorporateResources.Parties, CmsActions.Read, ct),
                await _access.CanAsync(CorporateResources.Parties, CmsActions.Create, ct)));
    }
}
