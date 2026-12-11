using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Events;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Legal;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Corporate;

/// <summary>
/// Board and shareholders' resolutions. A resolution is drafted here and recorded as adopted only through an approval
/// request that someone else decides (operation <c>corporate.resolution.adopt</c>, high impact), never directly, not even by
/// a super administrator. The approval covers exactly the text that was sent; a draft can't be edited while it waits.
/// </summary>
public sealed class BoardResolutionService
{
    public const string AdoptOperationKey = "corporate.resolution.adopt";

    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;
    private readonly CorporateService _corporate;

    public BoardResolutionService(IApplicationDbContext db, CmsAccessService access, CorporateService corporate)
    {
        _db = db;
        _access = access;
        _corporate = corporate;
    }

    public async Task<List<BoardResolutionDto>> ListAsync(string key, CancellationToken ct)
    {
        var entity = await _corporate.LoadEntityAsync(key, CmsActions.Read, ct);
        var items = await _db.BoardResolutions.AsNoTracking().Where(r => r.LegalEntityId == entity.Id).ToListAsync(ct);
        var pending = await PendingAsync(entity.Key, ct);
        var access = await AccessAsync(entity, ct);
        return items.OrderBy(r => r.Status == ResolutionStatuses.Draft ? 0 : r.Status == ResolutionStatuses.Adopted ? 1 : 2)
            .ThenByDescending(r => r.Number).ThenByDescending(r => r.CreatedAtUtc)
            .Select(r => ToDto(entity, r, PendingFor(pending, r.Id), access)).ToList();
    }

    public async Task<BoardResolutionDto> GetAsync(string key, Guid id, CancellationToken ct)
    {
        var entity = await _corporate.LoadEntityAsync(key, CmsActions.Read, ct);
        var r = await _db.BoardResolutions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.LegalEntityId == entity.Id, ct)
                ?? throw CmsException.NotFound("The resolution");
        return ToDto(entity, r, PendingFor(await PendingAsync(entity.Key, ct), r.Id), await AccessAsync(entity, ct));
    }

    public async Task<BoardResolutionDto> CreateAsync(string key, BoardResolutionInput input, CancellationToken ct)
    {
        var entity = await _corporate.LoadEntityAsync(key, CmsActions.Update, ct);
        var resolution = new BoardResolution
        {
            LegalEntityId = entity.Id, Status = ResolutionStatuses.Draft, CreatedById = _access.Context.UserId, UpdatedById = _access.Context.UserId
        };
        var errors = new CmsValidationErrors();
        Apply(resolution, input, errors, isNew: true);
        if (errors.Count > 0) throw CmsException.Invalid("Check the resolution.", errors);
        _db.BoardResolutions.Add(resolution);
        CmsAudit.Add(_db, _access.Context, "corporate.resolution.create", "board-resolution", resolution.Id.ToString(), new { entity = entity.Key },
            after: Snapshot(resolution));
        await _db.SaveChangesAsync(ct);
        return ToDto(entity, resolution, null, await AccessAsync(entity, ct));
    }

    public async Task<BoardResolutionDto> UpdateAsync(string key, Guid id, BoardResolutionInput input, CancellationToken ct)
    {
        var entity = await _corporate.LoadEntityAsync(key, CmsActions.Update, ct);
        var resolution = await LoadDraftAsync(entity, id, ct);
        var before = Snapshot(resolution);
        var errors = new CmsValidationErrors();
        Apply(resolution, input, errors, isNew: false);
        if (errors.Count > 0) throw CmsException.Invalid("Check the resolution.", errors);
        resolution.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "corporate.resolution.update", "board-resolution", resolution.Id.ToString(), new { entity = entity.Key },
            before, Snapshot(resolution));
        await _db.SaveChangesAsync(ct);
        return ToDto(entity, resolution, null, await AccessAsync(entity, ct));
    }

    public async Task<BoardResolutionDto> WithdrawAsync(string key, Guid id, CancellationToken ct)
    {
        var entity = await _corporate.LoadEntityAsync(key, CmsActions.Update, ct);
        var resolution = await LoadDraftAsync(entity, id, ct);
        var before = Snapshot(resolution);
        resolution.Status = ResolutionStatuses.Withdrawn;
        resolution.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "corporate.resolution.withdraw", "board-resolution", resolution.Id.ToString(), new { entity = entity.Key },
            before, Snapshot(resolution));
        await _db.SaveChangesAsync(ct);
        return ToDto(entity, resolution, null, await AccessAsync(entity, ct));
    }

    /// <summary>A draft that isn't waiting for approval; anything else can't be changed.</summary>
    private async Task<BoardResolution> LoadDraftAsync(LegalEntity entity, Guid id, CancellationToken ct)
    {
        var resolution = await _db.BoardResolutions.FirstOrDefaultAsync(r => r.Id == id && r.LegalEntityId == entity.Id, ct)
                         ?? throw CmsException.NotFound("The resolution");
        if (resolution.Status != ResolutionStatuses.Draft)
            throw CmsException.Conflict("RESOLUTION_NOT_DRAFT", resolution.Status == ResolutionStatuses.Adopted
                ? "An adopted resolution can't be changed. Draft a new resolution that amends it."
                : "A withdrawn resolution can't be changed.");
        if ((await PendingAsync(entity.Key, ct)).ContainsKey(resolution.Id))
            throw CmsException.Conflict("RESOLUTION_PENDING", "This resolution is waiting for approval. Cancel the request first to change it.");
        return resolution;
    }

    private static void Apply(BoardResolution r, BoardResolutionInput input, CmsValidationErrors errors, bool isNew)
    {
        if (isNew || input.Body is not null)
        {
            var body = (input.Body ?? ResolutionBodies.Board).Trim().ToLowerInvariant();
            if (!ResolutionBodies.All.Contains(body)) errors.AddOnce("body", "Choose board or shareholders.");
            else r.Body = body;
        }
        if (isNew || input.Title is not null) r.Title = LegalCodes.Text(input.Title, 3, 200, errors, "title", true) ?? r.Title;
        if (isNew || input.Text is not null) r.Text = LegalCodes.Text(input.Text, 10, 20000, errors, "text", true) ?? r.Text;
        if (input.ClearMeetingOn == true) r.MeetingOn = null;
        else if (input.MeetingOn is { } meeting) r.MeetingOn = meeting;
        if (input.ClearEffectiveOn == true) r.EffectiveOn = null;
        else if (input.EffectiveOn is { } effective) r.EffectiveOn = effective;
        if (r.MeetingOn is { } m && r.EffectiveOn is { } e && e < m) errors.AddOnce("effectiveOn", "Can't be before the meeting.");
    }

    // ---------------------------------------------------------------- Adoption through approval

    /// <summary>For an approval request: checks the user may ask to record the draft as adopted, and describes it.</summary>
    public async Task<CmsApprovalPlan> PlanAdoptAsync(string key, Guid id, CancellationToken ct)
    {
        var entity = await _corporate.LoadEntityAsync(key, CmsActions.Read, ct);
        var resource = CorporateResources.Entity(entity.Key);
        if (!await _access.CanRequestAsync(resource, CmsActions.Publish, ct)) throw CmsException.Forbidden();
        var resolution = await LoadDraftAsync(entity, id, ct);
        var body = resolution.Body == ResolutionBodies.Board ? "Board" : "Shareholders'";
        var meeting = resolution.MeetingOn is { } m ? $", meeting of {m.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}" : "";
        return new CmsApprovalPlan(resource, CmsActions.Publish, $"Record “{resolution.Title}” as adopted",
            $"{body} resolution of {entity.Name}{meeting}. It gets the next number and can't be changed afterwards.",
            null, ApprovalSnapshot(resolution));
    }

    /// <summary>Records an approved draft as adopted: the entity's next number, the approval behind it, frozen from now on.</summary>
    public async Task<BoardResolutionDto> AdoptAsync(string key, Guid id, CmsApprovalRequest request, CancellationToken ct)
    {
        var entity = await _corporate.LoadEntityAsync(key, CmsActions.Publish, ct);
        var resource = CorporateResources.Entity(entity.Key);
        if (!_access.ApprovalCovers(resource, CmsActions.Publish) || _access.Context.Approval?.RequestId != request.Id)
            throw CmsAccessService.ApprovalRequired(resource, CmsActions.Publish);
        var resolution = await _db.BoardResolutions.FirstOrDefaultAsync(r => r.Id == id && r.LegalEntityId == entity.Id, ct)
                         ?? throw CmsException.NotFound("The resolution");
        if (resolution.Status != ResolutionStatuses.Draft)
            throw CmsException.Conflict("RESOLUTION_NOT_DRAFT", "Only a draft can be recorded as adopted.");
        if (Digest(resolution) != ApprovedDigest(request))
            throw CmsException.Conflict("RESOLUTION_CHANGED", "The resolution changed after it was sent for approval. Send it again.");

        var before = Snapshot(resolution);
        for (var attempt = 1; ; attempt++)
        {
            var last = await _db.BoardResolutions.Where(r => r.LegalEntityId == entity.Id && r.Number != null).MaxAsync(r => r.Number, ct) ?? 0;
            resolution.Number = last + 1;
            resolution.Status = ResolutionStatuses.Adopted;
            resolution.AdoptedAtUtc = DateTime.UtcNow;
            resolution.AdoptedApprovalId = request.Id;
            resolution.UpdatedById = _access.Context.UserId;
            var audit = CmsAudit.Add(_db, _access.Context, "corporate.resolution.adopt", "board-resolution", resolution.Id.ToString(),
                new { entity = entity.Key, number = resolution.Number }, before, Snapshot(resolution));
            var evt = PlatformEvents.Stage(_db, "corporate.resolution.adopted", 1, new
            {
                resolutionId = resolution.Id, entity = entity.Key, number = resolution.Number, body = resolution.Body, title = resolution.Title,
                effectiveOn = resolution.EffectiveOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), approvalRequestId = request.Id
            }, actorUserId: _access.Context.UserId, correlationId: $"approval:{request.Id}");
            try
            {
                await _db.SaveChangesAsync(ct);
                break;
            }
            catch (DbUpdateException ex) when (attempt < 3 && CorporateService.IsUniqueViolation(ex))
            {
                // Another resolution of the same entity took the number at the same time: take the next one.
                _db.OutboxMessages.Remove(evt);
                _db.AuditLogs.Remove(audit);
                resolution.Number = null;
                resolution.Status = ResolutionStatuses.Draft;
            }
        }
        return ToDto(entity, resolution, null, await AccessAsync(entity, ct));
    }

    private static object Snapshot(BoardResolution r) => new
    {
        r.Body, r.Title, r.Text, MeetingOn = r.MeetingOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        EffectiveOn = r.EffectiveOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), r.Status, r.Number
    };

    private static object ApprovalSnapshot(BoardResolution r) => new
    {
        resolution = r.Id, body = r.Body, title = r.Title, text = r.Text,
        meetingOn = r.MeetingOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        effectiveOn = r.EffectiveOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), digest = Digest(r)
    };

    /// <summary>A fingerprint of everything an approver agrees to: who decides, the title, the text and the dates.</summary>
    public static string Digest(BoardResolution r)
    {
        var canonical = JsonSerializer.Serialize(new[]
        {
            r.Id.ToString(), r.Body, r.Title, r.Text,
            r.MeetingOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "", r.EffectiveOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? ""
        });
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private static string? ApprovedDigest(CmsApprovalRequest request)
    {
        try
        {
            return JsonNode.Parse(request.AfterJson ?? "null")?["digest"]?.GetValue<string>();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    // GetValueOrDefault would give Guid.Empty for a resolution without a request, which reads as "waiting".
    private static Guid? PendingFor(Dictionary<Guid, Guid> pending, Guid resolutionId) =>
        pending.TryGetValue(resolutionId, out var approvalId) ? approvalId : null;

    private async Task<Dictionary<Guid, Guid>> PendingAsync(string entityKey, CancellationToken ct)
    {
        // Few requests are pending for this operation; the input is jsonb on PostgreSQL, so it is matched here.
        var requests = await _db.CmsApprovalRequests.AsNoTracking()
            .Where(a => a.Status == CmsApprovalStatuses.Pending && a.Operation == AdoptOperationKey && a.Resource == CorporateResources.Entity(entityKey))
            .ToListAsync(ct);
        var result = new Dictionary<Guid, Guid>();
        foreach (var r in requests)
        {
            try
            {
                if (JsonNode.Parse(r.InputJson)?["resolution"]?.GetValue<string>() is { } s && Guid.TryParse(s, out var id)) result.TryAdd(id, r.Id);
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException) { }
        }
        return result;
    }

    private async Task<(bool CanEdit, bool CanRequest)> AccessAsync(LegalEntity entity, CancellationToken ct)
    {
        var resource = CorporateResources.Entity(entity.Key);
        return (await _access.CanAsync(resource, CmsActions.Update, ct), await _access.CanRequestAsync(resource, CmsActions.Publish, ct));
    }

    private static BoardResolutionDto ToDto(LegalEntity entity, BoardResolution r, Guid? pending, (bool CanEdit, bool CanRequest) access)
    {
        var isDraft = r.Status == ResolutionStatuses.Draft;
        string? blocked = !isDraft ? null
            : pending is not null ? "Waiting for approval."
            : !access.CanRequest ? "You may not ask to record resolutions of this company."
            : null;
        return new BoardResolutionDto(r.Id, entity.Key, r.Body, r.Title, r.Text, r.MeetingOn, r.EffectiveOn, r.Status, r.Number, r.AdoptedAtUtc,
            r.AdoptedApprovalId, pending, r.CreatedAtUtc, r.UpdatedAtUtc,
            new BoardResolutionAccessDto(isDraft && pending is null && access.CanEdit, isDraft && blocked is null, isDraft ? blocked : null));
    }
}

/// <summary>Records a draft resolution as adopted once someone else approves the request.</summary>
public sealed class ResolutionAdoptApprovalOperation : ICmsApprovalOperation
{
    public string Key => BoardResolutionService.AdoptOperationKey;
    public string Label => "Record a board or shareholders' resolution as adopted";
    public string Impact => CmsImpact.High;

    public Task<CmsApprovalPlan> PrepareAsync(IServiceProvider services, JsonObject input, CancellationToken ct) =>
        services.GetRequiredService<BoardResolutionService>().PlanAdoptAsync(CmsApprovalOperations.RequiredString(input, "entity", 32), ResolutionId(input), ct);

    public async Task<object?> ExecuteAsync(IServiceProvider services, CmsApprovalRequest request, JsonObject input, CancellationToken ct)
    {
        var r = await services.GetRequiredService<BoardResolutionService>()
            .AdoptAsync(CmsApprovalOperations.RequiredString(input, "entity", 32), ResolutionId(input), request, ct);
        return new { resolution = r.Id, number = r.Number };
    }

    private static Guid ResolutionId(JsonObject input) =>
        Guid.TryParse(CmsApprovalOperations.RequiredString(input, "resolution", 40), out var id) ? id : throw CmsException.Invalid("Name the resolution.", new { resolution = "Not a valid id." });
}

// ---------------------------------------------------------------- Governance calendar

/// <summary>
/// Dates each entity must not miss. Shows the entries people add (recurring ones roll forward when done) and, from the
/// regulatory register, approvals of products the entity operates that expire, for readers who may see that register.
/// </summary>
public sealed class GovernanceCalendarService
{
    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;
    private readonly CorporateService _corporate;

    public GovernanceCalendarService(IApplicationDbContext db, CmsAccessService access, CorporateService corporate)
    {
        _db = db;
        _access = access;
        _corporate = corporate;
    }

    public async Task<GovernanceCalendarDto> ListAsync(GovernanceCalendarQuery query, CancellationToken ct)
    {
        _access.RequireUserId();
        var today = CorporateService.Today;
        var from = query.From ?? today.AddDays(-30);
        var to = query.To ?? today.AddDays(180);
        if (to < from) throw CmsException.Invalid("The end of the period is before its start.", new { to = "Before the start." });
        if (to.DayNumber - from.DayNumber > 3 * 366) throw CmsException.Invalid("Choose a period of at most three years.", new { to = "Too far." });

        List<LegalEntity> entities;
        if (!string.IsNullOrWhiteSpace(query.Entity)) entities = new List<LegalEntity> { await _corporate.LoadEntityAsync(query.Entity.Trim(), CmsActions.Read, ct) };
        else
        {
            var all = await _db.LegalEntities.AsNoTracking().ToListAsync(ct);
            var readable = await _corporate.ReadableEntityIdsAsync(all, ct);
            if (readable.Count == 0) throw CmsException.Forbidden();
            entities = all.Where(e => readable.Contains(e.Id)).ToList();
        }
        var ids = entities.Select(e => e.Id).ToList();
        var byId = entities.ToDictionary(e => e.Id);
        var canUpdate = new Dictionary<Guid, bool>();
        foreach (var e in entities) canUpdate[e.Id] = await _access.CanAsync(CorporateResources.Entity(e.Key), CmsActions.Update, ct);

        // Open items before the period stay visible as overdue, so nothing slips out of view.
        var stored = await _db.GovernanceCalendarItems.AsNoTracking()
            .Where(i => ids.Contains(i.LegalEntityId) &&
                        ((i.DueOn >= from && i.DueOn <= to && (query.IncludeDone || i.Status == CalendarStatuses.Open)) ||
                         (i.Status == CalendarStatuses.Open && i.DueOn < from)))
            .ToListAsync(ct);
        var items = stored.Select(i => ToDto(i, byId[i.LegalEntityId], today, canUpdate[i.LegalEntityId])).ToList();

        // Offices that end in the period (today or later), so a director's term doesn't lapse unnoticed. Anyone who may
        // read the company's record sees its officers, so they see these too; a group company holding the office is
        // named only to those who may read that company.
        var endingFrom = from > today ? from : today;
        var ending = await _db.CorporateAppointments.AsNoTracking()
            .Where(a => ids.Contains(a.LegalEntityId) && a.EndsOn != null && a.EndsOn >= endingFrom && a.EndsOn <= to)
            .ToListAsync(ct);
        if (ending.Count > 0)
        {
            var partyIds = ending.Where(a => a.PartyId != null).Select(a => a.PartyId!.Value).Distinct().ToList();
            var partyNames = await _db.CorporateParties.AsNoTracking().Where(x => partyIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name, ct);
            var holderIds = ending.Where(a => a.HolderEntityId != null).Select(a => a.HolderEntityId!.Value).Distinct().ToList();
            var holders = await _db.LegalEntities.AsNoTracking().Where(e => holderIds.Contains(e.Id)).ToListAsync(ct);
            var readableHolders = await _corporate.ReadableEntityIdsAsync(holders, ct);
            foreach (var a in ending)
            {
                var entity = byId[a.LegalEntityId];
                var who = a.PartyId is { } pid && partyNames.TryGetValue(pid, out var name) ? name
                    : a.HolderEntityId is { } hid && readableHolders.Contains(hid) ? holders.First(h => h.Id == hid).Name
                    : "A group company";
                items.Add(new GovernanceCalendarItemDto(null, entity.Key, entity.Name, $"{who}: term as {RoleWords(a.Role)} ends",
                    CalendarKinds.AppointmentEnds, a.EndsOn!.Value, CalendarRecurrences.None, a.Title, null, CalendarStatuses.Open, false, true,
                    $"/legal/structure/{entity.Key}?tab=officers", null, null, false));
            }
        }

        var fromUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var toUtc = to.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
        var products = await _db.Products.AsNoTracking().Where(p => p.LegalEntityId != null && ids.Contains(p.LegalEntityId.Value))
            .Select(p => new { p.Id, p.Key, p.Name, EntityId = p.LegalEntityId!.Value }).ToListAsync(ct);
        foreach (var p in products)
        {
            if (!await _access.CanAsync(LegalResources.Regulatory(p.Key), CmsActions.Read, ct)) continue;
            var expiring = await _db.RegulatoryRequirements.AsNoTracking()
                .Where(r => r.ProductId == p.Id && r.Status == RegulatoryStatuses.Approved && r.ValidUntilUtc != null && r.ValidUntilUtc >= fromUtc && r.ValidUntilUtc <= toUtc)
                .ToListAsync(ct);
            foreach (var r in expiring)
            {
                var due = DateOnly.FromDateTime(r.ValidUntilUtc!.Value);
                var entity = byId[p.EntityId];
                items.Add(new GovernanceCalendarItemDto(null, entity.Key, entity.Name, $"{p.Name}: {r.Title} ({r.Jurisdiction}) expires",
                    CalendarKinds.RegulatoryExpires, due, CalendarRecurrences.None, r.Regulator, null, CalendarStatuses.Open, due < today, true,
                    $"/legal/regulatory?product={p.Key}", null, null, false));
            }
        }
        return new GovernanceCalendarDto(from, to, items.OrderBy(i => i.DueOn).ThenBy(i => i.EntityName).ThenBy(i => i.Title).ToList());
    }

    private static string RoleWords(string role) => role switch
    {
        CorporateRoles.ManagingDirector => "managing director",
        CorporateRoles.AuthorizedRepresentative => "authorised representative",
        CorporateRoles.SupervisoryDirector => "supervisory director",
        _ => role
    };

    public async Task<GovernanceCalendarItemDto> CreateAsync(string key, GovernanceCalendarInput input, CancellationToken ct)
    {
        var entity = await _corporate.LoadEntityAsync(key, CmsActions.Update, ct);
        var item = new GovernanceCalendarItem
        {
            LegalEntityId = entity.Id, Status = CalendarStatuses.Open, CreatedById = _access.Context.UserId, UpdatedById = _access.Context.UserId
        };
        var errors = new CmsValidationErrors();
        Apply(item, input, errors, isNew: true);
        if (errors.Count > 0) throw CmsException.Invalid("Check the calendar entry.", errors);
        _db.GovernanceCalendarItems.Add(item);
        CmsAudit.Add(_db, _access.Context, "corporate.calendar.create", "governance-calendar", item.Id.ToString(), new { entity = entity.Key }, after: Snapshot(item));
        await _db.SaveChangesAsync(ct);
        return ToDto(item, entity, CorporateService.Today, true);
    }

    public async Task<GovernanceCalendarItemDto> UpdateAsync(Guid id, GovernanceCalendarInput input, CancellationToken ct)
    {
        var (item, entity) = await LoadOpenAsync(id, ct);
        var before = Snapshot(item);
        var errors = new CmsValidationErrors();
        Apply(item, input, errors, isNew: false);
        if (errors.Count > 0) throw CmsException.Invalid("Check the calendar entry.", errors);
        item.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "corporate.calendar.update", "governance-calendar", item.Id.ToString(), new { entity = entity.Key }, before, Snapshot(item));
        await _db.SaveChangesAsync(ct);
        return ToDto(item, entity, CorporateService.Today, true);
    }

    /// <summary>Marks an entry done; a recurring entry gets its next date as a new open entry.</summary>
    public async Task<GovernanceCalendarItemDto> CompleteAsync(Guid id, CancellationToken ct)
    {
        var (item, entity) = await LoadOpenAsync(id, ct);
        var before = Snapshot(item);
        item.Status = CalendarStatuses.Done;
        item.CompletedAtUtc = DateTime.UtcNow;
        item.CompletedById = _access.Context.UserId;
        item.UpdatedById = _access.Context.UserId;
        if (item.Recurrence != CalendarRecurrences.None)
        {
            var next = new GovernanceCalendarItem
            {
                LegalEntityId = item.LegalEntityId, Title = item.Title, Kind = item.Kind, DueOn = CalendarRecurrences.Next(item.DueOn, item.Recurrence),
                Recurrence = item.Recurrence, Notes = item.Notes, OwnerEmail = item.OwnerEmail, Status = CalendarStatuses.Open,
                CreatedById = _access.Context.UserId, UpdatedById = _access.Context.UserId
            };
            _db.GovernanceCalendarItems.Add(next);
            item.NextItemId = next.Id;
        }
        CmsAudit.Add(_db, _access.Context, "corporate.calendar.complete", "governance-calendar", item.Id.ToString(), new { entity = entity.Key }, before, Snapshot(item));
        await _db.SaveChangesAsync(ct);
        return ToDto(item, entity, CorporateService.Today, true);
    }

    public async Task<GovernanceCalendarItemDto> CancelAsync(Guid id, CancellationToken ct)
    {
        var (item, entity) = await LoadOpenAsync(id, ct);
        var before = Snapshot(item);
        item.Status = CalendarStatuses.Cancelled;
        item.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "corporate.calendar.cancel", "governance-calendar", item.Id.ToString(), new { entity = entity.Key }, before, Snapshot(item));
        await _db.SaveChangesAsync(ct);
        return ToDto(item, entity, CorporateService.Today, true);
    }

    private async Task<(GovernanceCalendarItem, LegalEntity)> LoadOpenAsync(Guid id, CancellationToken ct)
    {
        _access.RequireUserId();
        var item = await _db.GovernanceCalendarItems.FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw CmsException.NotFound("The calendar entry");
        var entityKey = await _db.LegalEntities.AsNoTracking().Where(e => e.Id == item.LegalEntityId).Select(e => e.Key).FirstAsync(ct);
        LegalEntity entity;
        try
        {
            entity = await _corporate.LoadEntityAsync(entityKey, CmsActions.Update, ct);
        }
        catch (CmsException ex) when (ex.Status == 404)
        {
            throw CmsException.NotFound("The calendar entry");
        }
        if (item.Status != CalendarStatuses.Open) throw CmsException.Conflict("CALENDAR_CLOSED", "This entry is already done or cancelled.");
        return (item, entity);
    }

    private static void Apply(GovernanceCalendarItem item, GovernanceCalendarInput input, CmsValidationErrors errors, bool isNew)
    {
        if (isNew || input.Title is not null) item.Title = LegalCodes.Text(input.Title, 3, 200, errors, "title", true) ?? item.Title;
        if (isNew || input.Kind is not null)
        {
            var kind = (input.Kind ?? CalendarKinds.Other).Trim().ToLowerInvariant();
            if (!CalendarKinds.All.Contains(kind)) errors.AddOnce("kind", "Choose a kind such as board meeting or filing.");
            else item.Kind = kind;
        }
        if (isNew || input.DueOn is not null)
        {
            if (input.DueOn is not { } due) errors.AddOnce("dueOn", "Fill this in.");
            else if (due.Year < 2000 || due > CorporateService.Today.AddYears(10)) errors.AddOnce("dueOn", "Use a date between 2000 and ten years from now.");
            else item.DueOn = due;
        }
        if (isNew || input.Recurrence is not null)
        {
            var recurrence = (input.Recurrence ?? CalendarRecurrences.None).Trim().ToLowerInvariant();
            if (!CalendarRecurrences.All.Contains(recurrence)) errors.AddOnce("recurrence", "Use none, monthly, quarterly or yearly.");
            else item.Recurrence = recurrence;
        }
        if (input.Notes is not null) item.Notes = LegalCodes.Text(input.Notes, 1, 1000, errors, "notes", false);
        if (input.OwnerEmail is not null)
        {
            var email = input.OwnerEmail.Trim();
            if (email.Length == 0) item.OwnerEmail = null;
            else if (email.Length > 256 || !System.Net.Mail.MailAddress.TryCreate(email, out _)) errors.AddOnce("ownerEmail", "Enter an email address.");
            else item.OwnerEmail = email.ToLowerInvariant();
        }
    }

    private static object Snapshot(GovernanceCalendarItem i) => new
    {
        i.Title, i.Kind, DueOn = i.DueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), i.Recurrence, i.Notes, i.OwnerEmail, i.Status
    };

    internal static GovernanceCalendarItemDto ToDto(GovernanceCalendarItem i, LegalEntity entity, DateOnly today, bool canUpdate) =>
        new(i.Id, entity.Key, entity.Name, i.Title, i.Kind, i.DueOn, i.Recurrence, i.Notes, i.OwnerEmail, i.Status,
            i.Status == CalendarStatuses.Open && i.DueOn < today, false, null, i.CompletedAtUtc, i.NextItemId, canUpdate && i.Status == CalendarStatuses.Open);
}

// ---------------------------------------------------------------- Module

/// <summary>The group's corporate structure. It can't be switched off: it is part of the group's legal record.</summary>
public sealed class CorporatePlatformModule : ICmsModule
{
    public const string ModuleKey = "corporate";

    public CmsModuleDefinition Definition { get; } = new()
    {
        Key = ModuleKey,
        Name = "Corporate structure",
        Description = "Holding and subsidiaries: shareholdings with history, directors and representatives, board and shareholders' resolutions recorded through approval, and the governance calendar.",
        Version = "1.0.0",
        CanDisable = false,
        Dependencies = new Dictionary<string, string> { ["core"] = "1.0.0", ["security"] = "1.0.0", ["legal"] = "1.0.0" },
        Resources = new[]
        {
            new CmsResourceDefinition
            {
                Key = CorporateResources.Parties, Label = "People and organisations outside the group", Group = "Legal",
                Actions = new[] { CmsActions.Read, CmsActions.Create, CmsActions.Update }
            },
            new CmsResourceDefinition
            {
                Key = CorporateResources.AllEntities, Label = "Corporate records of all legal entities", Group = "Legal",
                Actions = new[] { CmsActions.Read, CmsActions.Update, CmsActions.Publish }
            }
        },
        // The menu entry is added by the registry for anyone who may read the corporate record of at least one entity.
        Navigation = Array.Empty<CmsNavItem>()
    };
}
