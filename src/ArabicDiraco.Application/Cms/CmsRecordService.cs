using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Cms;

/// <summary>
/// Records of collections and their content operations: drafts, publishing, scheduling, expiry, archiving,
/// ownership, versions, compare, rollback, locking, bulk actions. Every operation checks permissions here, so no
/// caller can skip them.
/// </summary>
public sealed class CmsRecordService
{
    public const string ResourceType = "record";
    private const int MaxBulk = 200;

    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;
    private readonly CmsCollectionService _collections;
    private readonly CmsModuleService _modules;
    private readonly ICmsRecordQueryExecutor _executor;

    public CmsRecordService(IApplicationDbContext db, CmsAccessService access, CmsCollectionService collections,
        CmsModuleService modules, ICmsRecordQueryExecutor executor)
    {
        _db = db;
        _access = access;
        _collections = collections;
        _modules = modules;
        _executor = executor;
    }

    // ------------------------------------------------------------------ Helpers

    public static string TitleOf(JsonObject data, CmsCollectionSettings settings)
    {
        var value = settings.TitleField is { } tf ? data[tf] : null;
        var text = CmsJson.AsString(value) ?? (CmsJson.TryNumber(value, out var n) ? n.ToString(System.Globalization.CultureInfo.InvariantCulture) : null);
        return CmsText.Truncate(string.IsNullOrWhiteSpace(text) ? "Untitled" : text.Trim(), 300);
    }

    public static string? SlugOf(JsonObject data, IReadOnlyList<CmsField> fields)
    {
        var field = fields.FirstOrDefault(f => f.Type == CmsFieldTypes.Slug);
        return field is null ? null : CmsJson.AsString(data[field.Name]);
    }

    private static JsonObject WithoutFields(JsonObject data, IReadOnlySet<string> hidden)
    {
        if (hidden.Count == 0) return data;
        var copy = (JsonObject)data.DeepClone();
        foreach (var name in hidden) copy.Remove(name);
        return copy;
    }

    private async Task<(CmsRecord Record, CmsCollectionContext Collection)> LoadRecordAsync(string slug, Guid id, bool tracked, CancellationToken ct)
    {
        var collection = await _collections.LoadAsync(slug, ct);
        var query = tracked ? _db.CmsRecords : _db.CmsRecords.AsNoTracking();
        var record = await query.FirstOrDefaultAsync(r => r.Id == id && r.CollectionId == collection.Entity.Id, ct)
                     ?? throw CmsException.NotFound("The record");
        return (record, collection);
    }

    /// <summary>Checks an action on a specific record, including record conditions. Records the user can't read are reported as not found.</summary>
    private async Task<CmsAccessDecision> RequireOnRecordAsync(CmsCollectionContext collection, CmsRecord record, JsonObject data, string action, CancellationToken ct)
    {
        var userId = _access.RequireUserId();
        var read = await _access.DecideAsync(collection.Resource, CmsActions.Read, ct);
        if (!read.Allowed || !CmsQuery.Matches(CmsPermissionEngine.ToFilter(read, collection.Fields, userId), record, data))
            throw CmsException.NotFound("The record");
        if (action == CmsActions.Read) return read;
        var decision = await _access.DecideAsync(collection.Resource, action, ct);
        if (!decision.Allowed || !CmsQuery.Matches(CmsPermissionEngine.ToFilter(decision, collection.Fields, userId), record, data))
            throw CmsException.Forbidden();
        _access.EnsureApproved(decision, collection.Resource, action);
        return decision;
    }

    /// <summary>
    /// For an approval request: the user may do <paramref name="action"/> on this record, at least with approval.
    /// Returns the record's title and its working and published data, for the request's preview.
    /// </summary>
    public async Task<(string Title, JsonObject Data, JsonObject? Published, string Status)> DescribeForApprovalAsync(string slug, Guid id, string action, CancellationToken ct)
    {
        var (record, collection) = await LoadRecordAsync(slug, id, false, ct);
        var data = CmsJson.ParseObject(record.DataJson);
        var read = await _access.DecideAsync(collection.Resource, CmsActions.Read, ct);
        var userId = _access.RequireUserId();
        if (!read.Allowed || !CmsQuery.Matches(CmsPermissionEngine.ToFilter(read, collection.Fields, userId), record, data))
            throw CmsException.NotFound("The record");
        var decision = await _access.DecideAsync(collection.Resource, action, ct);
        if (!decision.Allowed || !CmsQuery.Matches(CmsPermissionEngine.ToFilter(decision, collection.Fields, userId), record, data))
            throw CmsException.Forbidden();
        var published = record.PublishedJson is null ? null : WithoutFields(CmsJson.ParseObject(record.PublishedJson), read.DeniedFields);
        return (record.Title, WithoutFields(data, read.DeniedFields), published, record.Status.ToString().ToLowerInvariant());
    }

    private async Task<List<string>> ApprovalActionsAsync(CmsCollectionContext collection, CancellationToken ct)
    {
        var actions = new List<string>();
        foreach (var action in CmsPermissionEngine.ApprovableActions)
            if (await NeedsApprovalAsync(collection, action, ct)) actions.Add(action);
        return actions;
    }

    private async Task<bool> NeedsApprovalAsync(CmsCollectionContext collection, string action, CancellationToken ct)
    {
        var decision = await _access.DecideAsync(collection.Resource, action, ct);
        return decision.Allowed && decision.RequiresApproval && !_access.ApprovalCovers(collection.Resource, action);
    }

    private async Task<bool> AllowsAsync(CmsCollectionContext collection, CmsRecord record, JsonObject data, string action, CancellationToken ct)
    {
        var decision = await _access.DecideAsync(collection.Resource, action, ct);
        return decision.Allowed && CmsQuery.Matches(CmsPermissionEngine.ToFilter(decision, collection.Fields, _access.Context.UserId), record, data);
    }

    private async Task<CmsLock?> ActiveLockAsync(Guid recordId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        return await _db.CmsLocks.AsNoTracking()
            .Where(l => l.ResourceType == ResourceType && l.ResourceId == recordId && l.ExpiresAtUtc > now)
            .OrderByDescending(l => l.ExpiresAtUtc)
            .FirstOrDefaultAsync(ct);
    }

    private async Task EnsureNotLockedByOtherAsync(Guid recordId, CancellationToken ct)
    {
        var active = await ActiveLockAsync(recordId, ct);
        if (active is not null && active.UserId != _access.Context.UserId)
            throw CmsException.Conflict("LOCKED", $"{active.UserEmail ?? "Someone"} is editing this record. Try again when they are done.",
                new { userId = active.UserId, userEmail = active.UserEmail, expiresAtUtc = active.ExpiresAtUtc });
    }

    private CmsValidationErrors ThrowIfInvalid(CmsValidationErrors errors)
    {
        if (errors.Count > 0) throw CmsException.Invalid("Some fields need attention.", errors);
        return errors;
    }

    /// <summary>Checks unique values and that linked records exist.</summary>
    private async Task CheckReferencesAsync(CmsCollectionContext collection, CmsDataValidator.Collected collected, Guid? excludeId, CancellationToken ct)
    {
        var errors = new CmsValidationErrors();
        foreach (var (field, value) in collected.Unique)
        {
            var condition = new CmsResolvedCondition { Path = new[] { field.Name }, FieldType = field.Type, Op = "equals", Value = value };
            var existing = await _executor.QueryAsync(new CmsRecordQuery
            {
                CollectionId = collection.Entity.Id,
                Filter = new CmsResolvedFilter { Kind = "cond", Condition = condition },
                ExcludeId = excludeId,
                Take = 1
            }, ct);
            if (existing.Total > 0) errors.AddOnce(field.Name, $"Another record already has this {field.DisplayLabel.ToLowerInvariant()}.");
        }

        foreach (var group in collected.Relations.GroupBy(r => r.Collection))
        {
            var target = await _db.CmsCollections.AsNoTracking().Where(c => c.Slug == group.Key).Select(c => (Guid?)c.Id).FirstOrDefaultAsync(ct);
            var ids = group.Select(r => r.Id).Distinct().ToList();
            var found = target is null
                ? new List<Guid>()
                : await _db.CmsRecords.AsNoTracking().Where(r => r.CollectionId == target && ids.Contains(r.Id)).Select(r => r.Id).ToListAsync(ct);
            foreach (var missing in group.Where(r => !found.Contains(r.Id)))
                errors.AddOnce(missing.Path, "The linked record doesn't exist (anymore).");
        }
        ThrowIfInvalid(errors);
    }

    private async Task AddVersionAsync(CmsRecord record, string kind, string? note, int maxVersions, CancellationToken ct)
    {
        var stored = await _db.CmsVersions.Where(v => v.ResourceType == ResourceType && v.ResourceId == record.Id).Select(v => (int?)v.Number).MaxAsync(ct) ?? 0;
        var pending = _db.CmsVersions.Local.Where(v => v.ResourceType == ResourceType && v.ResourceId == record.Id).Select(v => v.Number).DefaultIfEmpty(0).Max();
        _db.CmsVersions.Add(new CmsVersion
        {
            ResourceType = ResourceType,
            ResourceId = record.Id,
            Number = Math.Max(stored, pending) + 1,
            DataJson = record.DataJson,
            Kind = kind,
            Note = string.IsNullOrWhiteSpace(note) ? null : CmsText.Truncate(note, 500),
            AuthorId = _access.Context.UserId,
            AuthorEmail = _access.Context.Email ?? (_access.Context.UserId is null ? "system" : null)
        });

        // Keep the newest versions; published versions are never removed.
        var prunable = await _db.CmsVersions
            .Where(v => v.ResourceType == ResourceType && v.ResourceId == record.Id && v.Kind != "publish")
            .OrderByDescending(v => v.Number)
            .Skip(Math.Max(maxVersions - 1, 0))
            .ToListAsync(ct);
        foreach (var old in prunable) _db.CmsVersions.Remove(old);
    }

    private static void Publish(CmsRecord record, DateTime now)
    {
        record.PublishedJson = record.DataJson;
        record.Status = CmsRecordStatus.Published;
        record.PublishedAtUtc ??= now;
        record.ScheduledPublishAtUtc = null;
    }

    private static List<Guid> RelationIds(IReadOnlyList<CmsField> fields, JsonObject data)
    {
        var ids = new List<Guid>();
        foreach (var field in fields)
        {
            var value = data[field.Name];
            if (value is null) continue;
            switch (field.Type)
            {
                case CmsFieldTypes.Relationship:
                    foreach (var item in value is JsonArray a ? a.ToList() : new List<JsonNode?> { value })
                        if (Guid.TryParse(CmsJson.AsString(item), out var id)) ids.Add(id);
                    break;
                case CmsFieldTypes.Group when value is JsonObject group:
                    ids.AddRange(RelationIds(field.Fields ?? new(), group));
                    break;
                case CmsFieldTypes.Array when value is JsonArray rows:
                    foreach (var row in rows.OfType<JsonObject>()) ids.AddRange(RelationIds(field.Fields ?? new(), row));
                    break;
            }
        }
        return ids;
    }

    /// <summary>Titles of linked records, for display. Records in collections the user can't read show as restricted.</summary>
    private async Task<Dictionary<string, CmsRelationDto>> RelationsAsync(IEnumerable<Guid> ids, bool publicOnly, CancellationToken ct)
    {
        var list = ids.Distinct().Take(500).ToList();
        var result = new Dictionary<string, CmsRelationDto>();
        if (list.Count == 0) return result;
        var rows = await (from r in _db.CmsRecords.AsNoTracking()
                          join c in _db.CmsCollections.AsNoTracking() on r.CollectionId equals c.Id
                          where list.Contains(r.Id)
                          select new { r.Id, r.Title, r.Slug, r.Status, r.PublishedJson, Collection = c.Slug, c.SettingsJson }).ToListAsync(ct);
        foreach (var row in rows)
        {
            if (publicOnly)
            {
                if (row.PublishedJson is null || row.Status == CmsRecordStatus.Archived || !CmsCollectionService.ParseSettings(row.SettingsJson).PublicRead) continue;
                result[row.Id.ToString()] = new CmsRelationDto(row.Id, row.Collection, row.Title, row.Slug, CmsQuery.StatusName(row.Status));
                continue;
            }
            var readable = await _access.CanAsync(CmsResources.Collection(row.Collection), CmsActions.Read, ct);
            result[row.Id.ToString()] = readable
                ? new CmsRelationDto(row.Id, row.Collection, row.Title, row.Slug, CmsQuery.StatusName(row.Status))
                : new CmsRelationDto(row.Id, row.Collection, "Restricted record", null, "restricted");
        }
        return result;
    }

    private CmsRecordDto ToDto(CmsRecord r, CmsCollectionContext collection, IReadOnlySet<string> hidden, CmsRecordAccessDto? access,
        CmsLockDto? lockDto, Dictionary<string, CmsRelationDto>? relations)
    {
        var now = DateTime.UtcNow;
        return new CmsRecordDto(r.Id, collection.Slug, r.Title, r.Slug, CmsQuery.StatusName(r.Status), r.Revision,
            WithoutFields(CmsJson.ParseObject(r.DataJson), hidden),
            r.PublishedJson is null ? null : WithoutFields(CmsJson.ParseObject(r.PublishedJson), hidden),
            r.OwnerId, r.CreatedById, r.UpdatedById, r.CreatedAtUtc, r.UpdatedAtUtc, r.PublishedAtUtc, r.ScheduledPublishAtUtc,
            r.ExpiresAtUtc, r.ArchivedAtUtc, r.SortOrder, r.ExpiresAtUtc is { } e && e <= now, access, lockDto, relations);
    }

    // ------------------------------------------------------------------ Read

    public async Task<CmsRecordListDto> ListAsync(string slug, CmsRecordListQuery query, CancellationToken ct)
    {
        var collection = await _collections.LoadAsync(slug, ct);
        var read = await _access.RequireAsync(collection.Resource, CmsActions.Read, ct);

        CmsFilter? filter = null;
        if (!string.IsNullOrWhiteSpace(query.Filter))
        {
            try { filter = JsonSerializer.Deserialize<CmsFilter>(query.Filter, CmsJson.Options); }
            catch (JsonException) { throw CmsException.Invalid("The filter is not valid JSON."); }
        }
        var visibleFields = collection.Fields.Where(f => !read.DeniedFields.Contains(f.Name)).ToList();
        var userFilter = CmsQuery.Resolve(filter, visibleFields);

        var now = DateTime.UtcNow;
        CmsResolvedFilter statusFilter = (query.Status ?? "all").ToLowerInvariant() switch
        {
            "all" or "" => Cond("status", "not_equals", "archived"),
            "scheduled" => CmsResolvedFilter.All(Cond("status", "not_equals", "archived"), new CmsResolvedFilter
            {
                Kind = "cond",
                Condition = CmsQuery.ResolveCondition("scheduledAt", "exists", JsonValue.Create(true), collection.Fields)
            }),
            "expired" => CmsResolvedFilter.All(Cond("status", "not_equals", "archived"), new CmsResolvedFilter
            {
                Kind = "cond",
                Condition = CmsQuery.ResolveCondition("expiresAt", "lte", JsonValue.Create(now.ToString("o")), collection.Fields)
            }),
            var s when CmsQuery.TryParseStatus(s, out _) => Cond("status", "equals", s),
            _ => throw CmsException.Invalid("Status must be all, draft, published, changed, archived, scheduled or expired.")
        };
        var filters = new List<CmsResolvedFilter?> { userFilter, statusFilter, CmsPermissionEngine.ToFilter(read, collection.Fields, _access.Context.UserId) };

        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var page = Math.Max(query.Page, 1);
        var sort = CmsQuery.ResolveSort(query.Sort, visibleFields, collection.Settings.DefaultSort ?? "-updatedAt");
        var (items, total) = await _executor.QueryAsync(new CmsRecordQuery
        {
            CollectionId = collection.Entity.Id,
            Filter = CmsResolvedFilter.All(filters.ToArray()),
            Search = query.Q,
            SearchPaths = CmsQuery.SearchPaths(visibleFields),
            Sort = sort,
            Skip = (page - 1) * pageSize,
            Take = pageSize
        }, ct);

        var dtos = items.Select(r => ToDto(r, collection, read.DeniedFields, null, null, null)).ToList();
        var relationIds = dtos.SelectMany(d => RelationIds(visibleFields, d.Data));
        return new CmsRecordListDto(dtos, total, page, pageSize, await RelationsAsync(relationIds, false, ct));

        static CmsResolvedFilter Cond(string field, string op, string value) =>
            new() { Kind = "cond", Condition = new CmsResolvedCondition { System = field, Op = op, Value = JsonValue.Create(value) } };
    }

    /// <summary>
    /// Searches the records of every collection the user may read (for the admin's search popup). Each collection is
    /// searched with the same permission filters as its list, so hidden records and fields never match.
    /// </summary>
    public async Task<List<CmsSearchHitDto>> SearchAsync(string? q, int perCollection, CancellationToken ct)
    {
        _access.RequireUserId();
        var term = q?.Trim() ?? string.Empty;
        if (term.Length < 2 || !await _modules.IsEnabledAsync("data", ct)) return new List<CmsSearchHitDto>();
        var take = Math.Clamp(perCollection, 1, 10);
        var hits = new List<CmsSearchHitDto>();
        var collections = await _db.CmsCollections.AsNoTracking().OrderBy(c => c.PluralName).Select(c => new { c.Slug, c.PluralName }).ToListAsync(ct);
        foreach (var c in collections.Take(50))
        {
            if (!await _access.CanAsync(CmsResources.Collection(c.Slug), CmsActions.Read, ct)) continue;
            var list = await ListAsync(c.Slug, new CmsRecordListQuery { Q = term, PageSize = take }, ct);
            hits.AddRange(list.Items.Select(r => new CmsSearchHitDto(c.Slug, c.PluralName, r.Id, r.Title, r.Status, r.UpdatedAtUtc ?? r.CreatedAtUtc)));
            if (hits.Count >= 40) break;
        }
        return hits;
    }

    public async Task<CmsRecordDto> GetAsync(string slug, Guid id, CancellationToken ct)
    {
        var (record, collection) = await LoadRecordAsync(slug, id, false, ct);
        var data = CmsJson.ParseObject(record.DataJson);
        var read = await RequireOnRecordAsync(collection, record, data, CmsActions.Read, ct);

        var update = await _access.DecideAsync(collection.Resource, CmsActions.Update, ct);
        var canUpdate = await AllowsAsync(collection, record, data, CmsActions.Update, ct);
        var readOnly = canUpdate ? update.DeniedFields.Except(read.DeniedFields).ToList() : collection.Fields.Select(f => f.Name).ToList();
        // Actions behind an approval rule are not "can do": the admin offers to ask for approval instead.
        var needsApproval = await ApprovalActionsAsync(collection, ct);
        var access = new CmsRecordAccessDto(
            canUpdate && record.Status != CmsRecordStatus.Archived,
            !needsApproval.Contains(CmsActions.Delete) && await AllowsAsync(collection, record, data, CmsActions.Delete, ct),
            !needsApproval.Contains(CmsActions.Publish) && await AllowsAsync(collection, record, data, CmsActions.Publish, ct),
            await _access.CanAsync(collection.Resource, CmsActions.Create, ct),
            readOnly,
            read.DeniedFields.ToList(),
            needsApproval);

        var active = await ActiveLockAsync(record.Id, ct);
        var lockDto = active is null ? null : new CmsLockDto(active.UserId, active.UserEmail, active.ExpiresAtUtc, active.UserId == _access.Context.UserId);
        var visible = collection.Fields.Where(f => !read.DeniedFields.Contains(f.Name)).ToList();
        var ids = RelationIds(visible, data);
        if (record.PublishedJson is not null) ids.AddRange(RelationIds(visible, CmsJson.ParseObject(record.PublishedJson)));
        return ToDto(record, collection, read.DeniedFields, access, lockDto, await RelationsAsync(ids, false, ct));
    }

    // ------------------------------------------------------------------ Write

    public async Task<CmsRecordDto> CreateAsync(string slug, CmsRecordWriteRequest request, CancellationToken ct)
    {
        var collection = await _collections.LoadAsync(slug, ct);
        var create = await _access.RequireAsync(collection.Resource, CmsActions.Create, ct);
        var userId = _access.RequireUserId();
        var input = request.Data ?? new JsonObject();

        var forbidden = input.Select(p => p.Key).Where(create.DeniedFields.Contains).ToList();
        if (forbidden.Count > 0)
            throw new CmsException(403, "FIELD_FORBIDDEN", $"You may not set: {string.Join(", ", forbidden)}.", new { fields = forbidden });

        var (data, errors, collected) = CmsDataValidator.Validate(collection.Fields, input, null);
        ThrowIfInvalid(errors);
        await CheckReferencesAsync(collection, collected, null, ct);

        var now = DateTime.UtcNow;
        var record = new CmsRecord
        {
            CollectionId = collection.Entity.Id,
            DataJson = CmsJson.ToJson(data),
            Title = TitleOf(data, collection.Settings),
            Slug = SlugOf(data, collection.Fields),
            SchemaVersion = collection.Entity.SchemaVersion,
            OwnerId = userId,
            CreatedById = userId,
            UpdatedById = userId,
            SortOrder = request.SortOrder ?? 0,
            ExpiresAtUtc = request.ExpiresAt?.ToUniversalTime()
        };

        if (request.OwnerId is { } owner && owner != userId)
        {
            if (!(await _access.DecideAsync(collection.Resource, CmsActions.Update, ct)).Unrestricted)
                throw CmsException.Forbidden("Only users who may edit all records can choose another owner.");
            if (!await _db.Users.AnyAsync(u => u.Id == owner, ct)) throw CmsException.Invalid("The chosen owner doesn't exist.");
            record.OwnerId = owner;
        }

        if (!CmsQuery.Matches(CmsPermissionEngine.ToFilter(create, collection.Fields, userId), record, data))
            throw CmsException.Forbidden("Your role doesn't allow records with these values.");

        var publishNow = request.Publish || !collection.Settings.Drafts;
        if (publishNow || request.ScheduledPublishAt.HasValue)
        {
            var publish = await _access.RequireAsync(collection.Resource, CmsActions.Publish, ct);
            if (!CmsQuery.Matches(CmsPermissionEngine.ToFilter(publish, collection.Fields, userId), record, data))
                throw CmsException.Forbidden("You may not publish this record.");
        }
        if (request.ScheduledPublishAt is { } at && !publishNow)
        {
            if (at.ToUniversalTime() <= now) throw CmsException.Invalid("Choose a publishing time in the future.");
            record.ScheduledPublishAtUtc = at.ToUniversalTime();
        }
        if (publishNow) Publish(record, now);

        _db.CmsRecords.Add(record);
        await AddVersionAsync(record, publishNow ? "publish" : "create", request.Note, collection.Settings.MaxVersions, ct);
        CmsAudit.Add(_db, _access.Context, publishNow ? "cms.record.create_publish" : "cms.record.create", "cms.record", record.Id.ToString(),
            new { collection = slug, title = record.Title });
        await _db.SaveChangesAsync(ct);
        return await GetAsync(slug, record.Id, ct);
    }

    public async Task<CmsRecordDto> UpdateAsync(string slug, Guid id, CmsRecordWriteRequest request, CancellationToken ct)
    {
        var (record, collection) = await LoadRecordAsync(slug, id, true, ct);
        var existing = CmsJson.ParseObject(record.DataJson);
        var update = await RequireOnRecordAsync(collection, record, existing, CmsActions.Update, ct);
        if (record.Status == CmsRecordStatus.Archived)
            throw CmsException.Conflict("ARCHIVED", "This record is archived. Restore it from the archive to edit it.");
        await EnsureNotLockedByOtherAsync(record.Id, ct);
        if (request.BaseRevision.HasValue && request.BaseRevision != record.Revision)
            throw CmsException.Conflict("REVISION_CONFLICT", "This record was changed after you opened it. Reload to see the latest version.",
                new { revision = record.Revision, updatedById = record.UpdatedById, updatedAtUtc = record.UpdatedAtUtc });

        var input = request.Data ?? new JsonObject();
        var forbidden = input.Where(p => update.DeniedFields.Contains(p.Key) && !CmsJson.Equal(p.Value, existing[p.Key])).Select(p => p.Key).ToList();
        if (forbidden.Count > 0)
            throw new CmsException(403, "FIELD_FORBIDDEN", $"You may not change: {string.Join(", ", forbidden)}.", new { fields = forbidden });

        var (data, errors, collected) = CmsDataValidator.Validate(collection.Fields, input, existing);
        ThrowIfInvalid(errors);
        await CheckReferencesAsync(collection, collected, record.Id, ct);

        var userId = _access.RequireUserId();
        var after = new CmsRecord { Id = record.Id, OwnerId = record.OwnerId, CreatedById = record.CreatedById, Status = record.Status, Title = TitleOf(data, collection.Settings) };
        if (!CmsQuery.Matches(CmsPermissionEngine.ToFilter(update, collection.Fields, userId), after, data))
            throw CmsException.Forbidden("Your role doesn't allow records with these values.");

        var changes = CmsJsonDiff.Compare(existing, data);
        var publishNow = request.Publish || !collection.Settings.Drafts;
        if (publishNow)
            await RequireOnRecordAsync(collection, record, data, CmsActions.Publish, ct);

        if (changes.Count == 0 && !publishNow)
            return await GetAsync(slug, id, ct);

        var now = DateTime.UtcNow;
        if (changes.Count > 0)
        {
            record.DataJson = CmsJson.ToJson(data);
            record.Title = TitleOf(data, collection.Settings);
            record.Slug = SlugOf(data, collection.Fields);
            record.SchemaVersion = collection.Entity.SchemaVersion;
            record.Revision += 1;
            record.UpdatedById = userId;
            if (record.Status is CmsRecordStatus.Published or CmsRecordStatus.Changed)
                record.Status = record.PublishedJson is not null && CmsJson.Equal(JsonNode.Parse(record.PublishedJson), data)
                    ? CmsRecordStatus.Published
                    : CmsRecordStatus.Changed;
        }
        if (publishNow) Publish(record, now);

        await AddVersionAsync(record, publishNow ? "publish" : "save", request.Note, collection.Settings.MaxVersions, ct);
        // The audit row keeps the old and new value of each changed field (the first 50), so the trail shows what changed.
        var beforeValues = new JsonObject();
        var afterValues = new JsonObject();
        foreach (var change in changes.Take(50))
        {
            beforeValues[change.Path] = change.Before?.DeepClone();
            afterValues[change.Path] = change.After?.DeepClone();
        }
        CmsAudit.Add(_db, _access.Context, publishNow ? "cms.record.save_publish" : "cms.record.save", "cms.record", record.Id.ToString(),
            new { collection = slug, title = record.Title, revision = record.Revision, changed = changes.Select(c => c.Path).Take(50) },
            beforeValues, afterValues);
        await _db.SaveChangesAsync(ct);
        return await GetAsync(slug, id, ct);
    }

    public async Task<CmsRecordDto> PublishAsync(string slug, Guid id, string? note, CancellationToken ct)
    {
        var (record, collection) = await LoadRecordAsync(slug, id, true, ct);
        var data = CmsJson.ParseObject(record.DataJson);
        await RequireOnRecordAsync(collection, record, data, CmsActions.Publish, ct);
        if (record.Status == CmsRecordStatus.Archived)
            throw CmsException.Conflict("ARCHIVED", "Restore the record from the archive before publishing it.");
        await EnsureNotLockedByOtherAsync(record.Id, ct);

        // The schema may have changed since the record was saved: publish only valid data.
        var (validated, errors, collected) = CmsDataValidator.Validate(collection.Fields, new JsonObject(), data);
        ThrowIfInvalid(errors);
        await CheckReferencesAsync(collection, collected, record.Id, ct);
        record.DataJson = CmsJson.ToJson(validated);

        Publish(record, DateTime.UtcNow);
        record.UpdatedById = _access.Context.UserId;
        await AddVersionAsync(record, "publish", note, collection.Settings.MaxVersions, ct);
        CmsAudit.Add(_db, _access.Context, "cms.record.publish", "cms.record", record.Id.ToString(), new { collection = slug, title = record.Title });
        await _db.SaveChangesAsync(ct);
        return await GetAsync(slug, id, ct);
    }

    public async Task<CmsRecordDto> UnpublishAsync(string slug, Guid id, CancellationToken ct)
    {
        var (record, collection) = await LoadRecordAsync(slug, id, true, ct);
        await RequireOnRecordAsync(collection, record, CmsJson.ParseObject(record.DataJson), CmsActions.Publish, ct);
        if (record.PublishedJson is null && record.Status != CmsRecordStatus.Archived)
            return await GetAsync(slug, id, ct);
        record.PublishedJson = null;
        record.Status = CmsRecordStatus.Draft;
        record.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "cms.record.unpublish", "cms.record", record.Id.ToString(), new { collection = slug, title = record.Title });
        await _db.SaveChangesAsync(ct);
        return await GetAsync(slug, id, ct);
    }

    public async Task<CmsRecordDto> ArchiveAsync(string slug, Guid id, bool archive, CancellationToken ct)
    {
        var (record, collection) = await LoadRecordAsync(slug, id, true, ct);
        await RequireOnRecordAsync(collection, record, CmsJson.ParseObject(record.DataJson), CmsActions.Publish, ct);
        await EnsureNotLockedByOtherAsync(record.Id, ct);
        if (archive && record.Status != CmsRecordStatus.Archived)
        {
            record.Status = CmsRecordStatus.Archived;
            record.PublishedJson = null;
            record.ScheduledPublishAtUtc = null;
            record.ArchivedAtUtc = DateTime.UtcNow;
        }
        else if (!archive && record.Status == CmsRecordStatus.Archived)
        {
            record.Status = CmsRecordStatus.Draft;
            record.ArchivedAtUtc = null;
        }
        else return await GetAsync(slug, id, ct);

        record.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, archive ? "cms.record.archive" : "cms.record.unarchive", "cms.record", record.Id.ToString(),
            new { collection = slug, title = record.Title });
        await _db.SaveChangesAsync(ct);
        return await GetAsync(slug, id, ct);
    }

    public async Task<CmsRecordDto> UpdateMetaAsync(string slug, Guid id, CmsRecordMetaRequest request, CancellationToken ct)
    {
        var (record, collection) = await LoadRecordAsync(slug, id, true, ct);
        var data = CmsJson.ParseObject(record.DataJson);
        await RequireOnRecordAsync(collection, record, data, CmsActions.Update, ct);
        await EnsureNotLockedByOtherAsync(record.Id, ct);
        var now = DateTime.UtcNow;
        var changed = new Dictionary<string, object?>();

        if (request.ClearSchedule || request.ScheduledPublishAt.HasValue)
        {
            await RequireOnRecordAsync(collection, record, data, CmsActions.Publish, ct);
            if (request.ClearSchedule) record.ScheduledPublishAtUtc = null;
            else
            {
                var at = request.ScheduledPublishAt!.Value.ToUniversalTime();
                if (at <= now) throw CmsException.Invalid("Choose a publishing time in the future.");
                if (record.Status == CmsRecordStatus.Archived) throw CmsException.Conflict("ARCHIVED", "Restore the record from the archive first.");
                record.ScheduledPublishAtUtc = at;
            }
            changed["scheduledPublishAtUtc"] = record.ScheduledPublishAtUtc;
        }
        if (request.ClearExpiry || request.ExpiresAt.HasValue)
        {
            record.ExpiresAtUtc = request.ClearExpiry ? null : request.ExpiresAt!.Value.ToUniversalTime();
            changed["expiresAtUtc"] = record.ExpiresAtUtc;
        }
        if (request.OwnerId is { } owner && owner != record.OwnerId)
        {
            if (!(await _access.DecideAsync(collection.Resource, CmsActions.Update, ct)).Unrestricted)
                throw CmsException.Forbidden("Only users who may edit all records can change the owner.");
            if (!await _db.Users.AnyAsync(u => u.Id == owner, ct)) throw CmsException.Invalid("The chosen owner doesn't exist.");
            record.OwnerId = owner;
            changed["ownerId"] = owner;
        }
        if (request.SortOrder is { } order)
        {
            record.SortOrder = order;
            changed["sortOrder"] = order;
        }
        if (changed.Count == 0) return await GetAsync(slug, id, ct);

        record.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "cms.record.meta", "cms.record", record.Id.ToString(), new { collection = slug, title = record.Title, changed });
        await _db.SaveChangesAsync(ct);
        return await GetAsync(slug, id, ct);
    }

    public async Task DeleteAsync(string slug, Guid id, CancellationToken ct)
    {
        var (record, collection) = await LoadRecordAsync(slug, id, true, ct);
        await RequireOnRecordAsync(collection, record, CmsJson.ParseObject(record.DataJson), CmsActions.Delete, ct);
        await EnsureNotLockedByOtherAsync(record.Id, ct);
        record.IsDeleted = true;
        record.DeletedAtUtc = DateTime.UtcNow;
        foreach (var l in await _db.CmsLocks.Where(l => l.ResourceType == ResourceType && l.ResourceId == record.Id).ToListAsync(ct))
            _db.CmsLocks.Remove(l);
        CmsAudit.Add(_db, _access.Context, "cms.record.delete", "cms.record", record.Id.ToString(), new { collection = slug, title = record.Title });
        await _db.SaveChangesAsync(ct);
    }

    public async Task<CmsRecordDto> DuplicateAsync(string slug, Guid id, CancellationToken ct)
    {
        var (record, collection) = await LoadRecordAsync(slug, id, false, ct);
        var read = await RequireOnRecordAsync(collection, record, CmsJson.ParseObject(record.DataJson), CmsActions.Read, ct);
        var data = WithoutFields(CmsJson.ParseObject(record.DataJson), read.DeniedFields);

        if (collection.Settings.TitleField is { } tf && CmsJson.AsString(data[tf]) is { } title && collection.Fields.First(f => f.Name == tf).Type != CmsFieldTypes.Select)
            data[tf] = CmsText.Truncate($"{title} (copy)", 1000);
        foreach (var field in collection.Fields.Where(f => f.Unique || f.Type == CmsFieldTypes.Slug))
        {
            if (CmsJson.AsString(data[field.Name]) is { } s)
            {
                var candidate = $"{s}-copy";
                for (var n = 2; n < 50; n++)
                {
                    var taken = await _executor.QueryAsync(new CmsRecordQuery
                    {
                        CollectionId = collection.Entity.Id,
                        Filter = new CmsResolvedFilter { Kind = "cond", Condition = new CmsResolvedCondition { Path = new[] { field.Name }, FieldType = field.Type, Op = "equals", Value = JsonValue.Create(candidate) } },
                        Take = 1
                    }, ct);
                    if (taken.Total == 0) break;
                    candidate = $"{s}-copy-{n}";
                }
                data[field.Name] = candidate;
            }
            else data.Remove(field.Name);
        }
        return await CreateAsync(slug, new CmsRecordWriteRequest { Data = data, Note = $"Copy of {record.Title}" }, ct);
    }

    // ------------------------------------------------------------------ Versions

    public async Task<List<CmsVersionDto>> VersionsAsync(string slug, Guid id, CancellationToken ct)
    {
        var (record, collection) = await LoadRecordAsync(slug, id, false, ct);
        await RequireOnRecordAsync(collection, record, CmsJson.ParseObject(record.DataJson), CmsActions.Read, ct);
        var versions = await _db.CmsVersions.AsNoTracking()
            .Where(v => v.ResourceType == ResourceType && v.ResourceId == id)
            .OrderByDescending(v => v.Number)
            .Take(200)
            .ToListAsync(ct);
        return versions.Select(v => new CmsVersionDto(v.Number, v.Kind, v.Note, v.AuthorId, v.AuthorEmail, v.CreatedAtUtc, null)).ToList();
    }

    public async Task<CmsVersionDto> GetVersionAsync(string slug, Guid id, int number, CancellationToken ct)
    {
        var (record, collection) = await LoadRecordAsync(slug, id, false, ct);
        var read = await RequireOnRecordAsync(collection, record, CmsJson.ParseObject(record.DataJson), CmsActions.Read, ct);
        var v = await _db.CmsVersions.AsNoTracking().FirstOrDefaultAsync(v => v.ResourceType == ResourceType && v.ResourceId == id && v.Number == number, ct)
                ?? throw CmsException.NotFound("The version");
        return new CmsVersionDto(v.Number, v.Kind, v.Note, v.AuthorId, v.AuthorEmail, v.CreatedAtUtc, WithoutFields(CmsJson.ParseObject(v.DataJson), read.DeniedFields));
    }

    /// <summary>Compares two states of a record: version numbers, "current" (the working data) or "published".</summary>
    public async Task<CmsCompareDto> CompareAsync(string slug, Guid id, string from, string to, CancellationToken ct)
    {
        var (record, collection) = await LoadRecordAsync(slug, id, false, ct);
        var read = await RequireOnRecordAsync(collection, record, CmsJson.ParseObject(record.DataJson), CmsActions.Read, ct);

        async Task<JsonObject> StateAsync(string which)
        {
            if (which == "current") return CmsJson.ParseObject(record.DataJson);
            if (which == "published") return CmsJson.ParseObject(record.PublishedJson);
            if (!int.TryParse(which, out var n)) throw CmsException.Invalid("Compare version numbers, 'current' or 'published'.");
            var json = await _db.CmsVersions.AsNoTracking()
                .Where(v => v.ResourceType == ResourceType && v.ResourceId == id && v.Number == n)
                .Select(v => v.DataJson).FirstOrDefaultAsync(ct) ?? throw CmsException.NotFound($"Version {n}");
            return CmsJson.ParseObject(json);
        }

        var before = WithoutFields(await StateAsync(from), read.DeniedFields);
        var after = WithoutFields(await StateAsync(to), read.DeniedFields);
        return new CmsCompareDto(from, to, CmsJsonDiff.Compare(before, after));
    }

    /// <summary>Makes an earlier version the working data again. History is kept: the restore is a new version.</summary>
    public async Task<CmsRecordDto> RestoreAsync(string slug, Guid id, int number, CancellationToken ct)
    {
        var (record, collection) = await LoadRecordAsync(slug, id, true, ct);
        var existing = CmsJson.ParseObject(record.DataJson);
        var update = await RequireOnRecordAsync(collection, record, existing, CmsActions.Update, ct);
        if (record.Status == CmsRecordStatus.Archived)
            throw CmsException.Conflict("ARCHIVED", "Restore the record from the archive first.");
        await EnsureNotLockedByOtherAsync(record.Id, ct);
        var json = await _db.CmsVersions.AsNoTracking()
            .Where(v => v.ResourceType == ResourceType && v.ResourceId == id && v.Number == number)
            .Select(v => v.DataJson).FirstOrDefaultAsync(ct) ?? throw CmsException.NotFound($"Version {number}");

        var input = CmsJson.ParseObject(json);
        foreach (var field in collection.Fields)
        {
            if (update.DeniedFields.Contains(field.Name)) { input.Remove(field.Name); continue; }
            if (!input.ContainsKey(field.Name)) input[field.Name] = null;
        }
        var (data, errors, collected) = CmsDataValidator.Validate(collection.Fields, input, existing, skipRequired: true);
        ThrowIfInvalid(errors);
        await CheckReferencesAsync(collection, collected, record.Id, ct);

        record.DataJson = CmsJson.ToJson(data);
        record.Title = TitleOf(data, collection.Settings);
        record.Slug = SlugOf(data, collection.Fields);
        record.Revision += 1;
        record.UpdatedById = _access.Context.UserId;
        if (record.Status is CmsRecordStatus.Published or CmsRecordStatus.Changed)
            record.Status = record.PublishedJson is not null && CmsJson.Equal(JsonNode.Parse(record.PublishedJson), data) ? CmsRecordStatus.Published : CmsRecordStatus.Changed;

        await AddVersionAsync(record, "restore", $"Restored version {number}", collection.Settings.MaxVersions, ct);
        CmsAudit.Add(_db, _access.Context, "cms.record.restore", "cms.record", record.Id.ToString(), new { collection = slug, title = record.Title, version = number });
        await _db.SaveChangesAsync(ct);
        return await GetAsync(slug, id, ct);
    }

    // ------------------------------------------------------------------ Locks

    public async Task<CmsLockDto> LockAsync(string slug, Guid id, bool force, CancellationToken ct)
    {
        var (record, collection) = await LoadRecordAsync(slug, id, false, ct);
        var data = CmsJson.ParseObject(record.DataJson);
        await RequireOnRecordAsync(collection, record, data, CmsActions.Update, ct);
        var userId = _access.RequireUserId();
        var now = DateTime.UtcNow;
        var minutes = await _modules.GetNumberAsync("data", "lockMinutes", 2, ct);

        var locks = await _db.CmsLocks.Where(l => l.ResourceType == ResourceType && l.ResourceId == id).ToListAsync(ct);
        var other = locks.FirstOrDefault(l => l.ExpiresAtUtc > now && l.UserId != userId);
        if (other is not null)
        {
            if (!force)
                throw CmsException.Conflict("LOCKED", $"{other.UserEmail ?? "Someone"} is editing this record.",
                    new { userId = other.UserId, userEmail = other.UserEmail, expiresAtUtc = other.ExpiresAtUtc });
            if (!await AllowsAsync(collection, record, data, CmsActions.Publish, ct))
                throw CmsException.Forbidden("Only users who may publish this record can take over editing.");
            CmsAudit.Add(_db, _access.Context, "cms.record.lock_takeover", "cms.record", id.ToString(), new { collection = slug, from = other.UserEmail });
        }
        foreach (var l in locks) _db.CmsLocks.Remove(l);
        var lockRow = new CmsLock { ResourceType = ResourceType, ResourceId = id, UserId = userId, UserEmail = _access.Context.Email, ExpiresAtUtc = now.AddMinutes(minutes) };
        _db.CmsLocks.Add(lockRow);
        await _db.SaveChangesAsync(ct);
        return new CmsLockDto(userId, lockRow.UserEmail, lockRow.ExpiresAtUtc, true);
    }

    public async Task UnlockAsync(string slug, Guid id, CancellationToken ct)
    {
        var (record, collection) = await LoadRecordAsync(slug, id, false, ct);
        await RequireOnRecordAsync(collection, record, CmsJson.ParseObject(record.DataJson), CmsActions.Read, ct);
        var userId = _access.RequireUserId();
        var mine = await _db.CmsLocks.Where(l => l.ResourceType == ResourceType && l.ResourceId == id && l.UserId == userId).ToListAsync(ct);
        if (mine.Count == 0) return;
        foreach (var l in mine) _db.CmsLocks.Remove(l);
        await _db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------------ Bulk and activity

    public async Task<CmsBulkResultDto> BulkAsync(string slug, CmsBulkRequest request, CancellationToken ct)
    {
        await _collections.LoadAsync(slug, ct);
        _access.RequireUserId();
        var ids = request.Ids.Distinct().ToList();
        if (ids.Count == 0) throw CmsException.Invalid("Select at least one record.");
        if (ids.Count > MaxBulk) throw CmsException.Invalid($"Select at most {MaxBulk} records at a time.");
        var action = request.Action.ToLowerInvariant();
        if (action is not ("publish" or "unpublish" or "archive" or "unarchive" or "delete" or "set"))
            throw CmsException.Invalid("Choose publish, unpublish, archive, unarchive, delete or set.");
        if (action == "set" && string.IsNullOrWhiteSpace(request.Field))
            throw CmsException.Invalid("Choose the field to set.");

        var results = new List<CmsBulkItemResult>();
        foreach (var id in ids)
        {
            try
            {
                switch (action)
                {
                    case "publish": await PublishAsync(slug, id, "Bulk publish", ct); break;
                    case "unpublish": await UnpublishAsync(slug, id, ct); break;
                    case "archive": await ArchiveAsync(slug, id, true, ct); break;
                    case "unarchive": await ArchiveAsync(slug, id, false, ct); break;
                    case "delete": await DeleteAsync(slug, id, ct); break;
                    case "set": await UpdateAsync(slug, id, new CmsRecordWriteRequest { Data = new JsonObject { [request.Field!] = request.Value?.DeepClone() }, Note = "Bulk edit" }, ct); break;
                }
                results.Add(new CmsBulkItemResult(id, true, null));
            }
            catch (CmsException ex)
            {
                var detail = ex.Details is CmsValidationErrors v && v.Count > 0 ? $"{ex.Message} {v.Values.First()}" : ex.Message;
                results.Add(new CmsBulkItemResult(id, false, detail));
            }
        }
        if (results.Any(r => r.Ok))
        {
            CmsAudit.Add(_db, _access.Context, $"cms.record.bulk_{action}", "cms.collection", slug,
                new { collection = slug, action, field = request.Field, succeeded = results.Count(r => r.Ok), failed = results.Count(r => !r.Ok) });
            await _db.SaveChangesAsync(ct);
        }
        return new CmsBulkResultDto(results.Count(r => r.Ok), results.Count(r => !r.Ok), results);
    }

    public async Task<List<CmsActivityDto>> ActivityAsync(string slug, Guid id, CancellationToken ct)
    {
        var (record, collection) = await LoadRecordAsync(slug, id, false, ct);
        await RequireOnRecordAsync(collection, record, CmsJson.ParseObject(record.DataJson), CmsActions.Read, ct);
        var key = id.ToString();
        var rows = await _db.AuditLogs.AsNoTracking()
            .Where(a => a.EntityName == "cms.record" && a.EntityId == key)
            .OrderByDescending(a => a.TimestampUtc)
            .Take(100)
            .ToListAsync(ct);
        return rows.Select(a => new CmsActivityDto(a.Action, a.UserEmail, a.TimestampUtc,
            string.IsNullOrEmpty(a.DetailsJson) ? null : JsonNode.Parse(a.DetailsJson))).ToList();
    }

    // ------------------------------------------------------------------ Scheduler

    /// <summary>Publishes records whose scheduled time has come. Runs without a signed-in user.</summary>
    public async Task<int> PublishDueAsync(DateTime nowUtc, CancellationToken ct)
    {
        var due = await _db.CmsRecords
            .Where(r => r.ScheduledPublishAtUtc != null && r.ScheduledPublishAtUtc <= nowUtc && r.Status != CmsRecordStatus.Archived)
            .Take(100)
            .ToListAsync(ct);
        var published = 0;
        foreach (var record in due)
        {
            var collection = await _db.CmsCollections.AsNoTracking().FirstOrDefaultAsync(c => c.Id == record.CollectionId, ct);
            if (collection is null) { record.ScheduledPublishAtUtc = null; continue; }
            var ctx = CmsCollectionService.ToContext(collection);
            var (validated, errors, _) = CmsDataValidator.Validate(ctx.Fields, new JsonObject(), CmsJson.ParseObject(record.DataJson));
            if (errors.Count > 0)
            {
                record.ScheduledPublishAtUtc = null;
                CmsAudit.Add(_db, _access.Context, "cms.record.schedule_failed", "cms.record", record.Id.ToString(),
                    new { collection = collection.Slug, title = record.Title, errors });
                continue;
            }
            record.DataJson = CmsJson.ToJson(validated);
            Publish(record, nowUtc);
            await AddVersionAsync(record, "publish", "Scheduled publication", ctx.Settings.MaxVersions, ct);
            CmsAudit.Add(_db, _access.Context, "cms.record.publish_scheduled", "cms.record", record.Id.ToString(), new { collection = collection.Slug, title = record.Title });
            published++;
        }
        if (due.Count > 0) await _db.SaveChangesAsync(ct);
        return published;
    }

    // ------------------------------------------------------------------ Public API

    public async Task<CmsPublicListDto> PublicListAsync(string slug, CmsRecordListQuery query, CancellationToken ct)
    {
        var collection = await PublicCollectionAsync(slug, ct);
        var fields = collection.Fields.Where(f => !f.Private).ToList();
        CmsFilter? filter = null;
        if (!string.IsNullOrWhiteSpace(query.Filter))
        {
            try { filter = JsonSerializer.Deserialize<CmsFilter>(query.Filter, CmsJson.Options); }
            catch (JsonException) { throw CmsException.Invalid("The filter is not valid JSON."); }
        }
        var resolved = CmsQuery.Resolve(filter, fields);
        if (ContainsSystem(resolved, "status", "ownerId", "createdById"))
            throw CmsException.Invalid("Only published records are available here.");
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var page = Math.Max(query.Page, 1);
        var (items, total) = await _executor.QueryAsync(new CmsRecordQuery
        {
            CollectionId = collection.Entity.Id,
            UsePublished = true,
            Filter = resolved,
            Search = query.Q,
            SearchPaths = CmsQuery.SearchPaths(fields),
            Sort = CmsQuery.ResolveSort(query.Sort, fields, collection.Settings.DefaultSort ?? "-publishedAt"),
            NotExpiredAt = DateTime.UtcNow,
            Skip = (page - 1) * pageSize,
            Take = pageSize
        }, ct);
        var dtos = items.Select(r => ToPublic(r, collection)).ToList();
        var relations = await RelationsAsync(dtos.SelectMany(d => RelationIds(fields, d.Data)), true, ct);
        return new CmsPublicListDto(dtos, total, page, pageSize, relations);
    }

    public async Task<(CmsPublicRecordDto Record, Dictionary<string, CmsRelationDto> Relations)> PublicGetAsync(string slug, string idOrSlug, CancellationToken ct)
    {
        var collection = await PublicCollectionAsync(slug, ct);
        var now = DateTime.UtcNow;
        var query = _db.CmsRecords.AsNoTracking().Where(r => r.CollectionId == collection.Entity.Id && r.PublishedJson != null &&
                                                             r.Status != CmsRecordStatus.Archived && (r.ExpiresAtUtc == null || r.ExpiresAtUtc > now));
        var record = Guid.TryParse(idOrSlug, out var id)
            ? await query.FirstOrDefaultAsync(r => r.Id == id, ct)
            : await query.FirstOrDefaultAsync(r => r.Slug == idOrSlug, ct);
        if (record is null) throw CmsException.NotFound("The record");
        var dto = ToPublic(record, collection);
        var fields = collection.Fields.Where(f => !f.Private).ToList();
        return (dto, await RelationsAsync(RelationIds(fields, dto.Data), true, ct));
    }

    private async Task<CmsCollectionContext> PublicCollectionAsync(string slug, CancellationToken ct)
    {
        if (!await _modules.IsEnabledAsync("data", ct)) throw CmsException.NotFound("The collection");
        var collection = await _db.CmsCollections.AsNoTracking().FirstOrDefaultAsync(c => c.Slug == slug, ct);
        if (collection is null) throw CmsException.NotFound("The collection");
        var ctx = CmsCollectionService.ToContext(collection);
        if (!ctx.Settings.PublicRead) throw CmsException.NotFound("The collection");
        return ctx;
    }

    private static CmsPublicRecordDto ToPublic(CmsRecord r, CmsCollectionContext collection)
    {
        var data = CmsJson.ParseObject(r.PublishedJson);
        foreach (var field in collection.Fields.Where(f => f.Private)) data.Remove(field.Name);
        var title = TitleOf(data, collection.Settings);
        return new CmsPublicRecordDto(r.Id, SlugOf(data, collection.Fields), title, data, r.PublishedAtUtc, r.UpdatedAtUtc);
    }

    private static bool ContainsSystem(CmsResolvedFilter filter, params string[] names) =>
        filter.Condition?.System is { } s && names.Contains(s) || filter.Children.Any(c => ContainsSystem(c, names));
}
