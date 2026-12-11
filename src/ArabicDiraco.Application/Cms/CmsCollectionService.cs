using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Cms;

/// <summary>A loaded collection with its parsed schema.</summary>
public sealed record CmsCollectionContext(CmsCollection Entity, List<CmsField> Fields, CmsCollectionSettings Settings)
{
    public string Slug => Entity.Slug;
    public string Resource => CmsResources.Collection(Entity.Slug);
}

/// <summary>Designing collections: create, change the schema (with versions and renames), delete.</summary>
public sealed class CmsCollectionService
{
    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;
    private readonly CmsModuleService _modules;
    private readonly ICmsRecordQueryExecutor _executor;

    public CmsCollectionService(IApplicationDbContext db, CmsAccessService access, CmsModuleService modules, ICmsRecordQueryExecutor executor)
    {
        _db = db;
        _access = access;
        _modules = modules;
        _executor = executor;
    }

    public static List<CmsField> ParseFields(string json) => CmsJson.Deserialize(json, new List<CmsField>());
    public static CmsCollectionSettings ParseSettings(string json) => CmsJson.Deserialize(json, new CmsCollectionSettings());

    public static CmsCollectionContext ToContext(CmsCollection c) => new(c, ParseFields(c.FieldsJson), ParseSettings(c.SettingsJson));

    public async Task<CmsCollectionContext> LoadAsync(string slug, CancellationToken ct, bool tracked = false)
    {
        await _modules.RequireEnabledAsync("data", ct);
        var query = tracked ? _db.CmsCollections : _db.CmsCollections.AsNoTracking();
        var collection = await query.FirstOrDefaultAsync(c => c.Slug == slug, ct) ?? throw CmsException.NotFound("The collection");
        return ToContext(collection);
    }

    private async Task<List<string>> AllowedActionsAsync(string slug, CancellationToken ct)
    {
        var actions = new List<string>();
        // Only what can be done directly: actions behind an approval rule are asked for one record at a time.
        foreach (var action in new[] { CmsActions.Read, CmsActions.Create, CmsActions.Update, CmsActions.Delete, CmsActions.Publish })
            if (await _access.CanAsync(CmsResources.Collection(slug), action, ct)) actions.Add(action);
        return actions;
    }

    public async Task<List<CmsCollectionSummaryDto>> ListAsync(CancellationToken ct)
    {
        await _modules.RequireEnabledAsync("data", ct);
        _access.RequireUserId();
        var canSeeSchema = await _access.CanAsync(CmsResources.DataSchema, CmsActions.Read, ct);
        var collections = await _db.CmsCollections.AsNoTracking().OrderBy(c => c.Group).ThenBy(c => c.PluralName).ToListAsync(ct);
        var counts = await _db.CmsRecords.AsNoTracking()
            .GroupBy(r => new { r.CollectionId, r.Status })
            .Select(g => new { g.Key.CollectionId, g.Key.Status, Count = g.Count() })
            .ToListAsync(ct);

        var result = new List<CmsCollectionSummaryDto>();
        foreach (var c in collections)
        {
            var allowed = await AllowedActionsAsync(c.Slug, ct);
            if (!canSeeSchema && !allowed.Contains(CmsActions.Read)) continue;
            var statusCounts = counts.Where(x => x.CollectionId == c.Id).ToDictionary(x => CmsQuery.StatusName(x.Status), x => x.Count);
            result.Add(new CmsCollectionSummaryDto(c.Id, c.Slug, c.Name, c.PluralName, c.Description, c.Icon, c.Group, c.SchemaVersion, c.IsSystem,
                statusCounts.Values.Sum(), statusCounts, allowed, c.CreatedAtUtc, c.UpdatedAtUtc));
        }
        return result;
    }

    public async Task<CmsCollectionDto> GetAsync(string slug, CancellationToken ct)
    {
        var ctx = await LoadAsync(slug, ct);
        _access.RequireUserId();
        var allowed = await AllowedActionsAsync(slug, ct);
        if (!allowed.Contains(CmsActions.Read) && !await _access.CanAsync(CmsResources.DataSchema, CmsActions.Read, ct))
            throw CmsException.NotFound("The collection");
        return await ToDtoAsync(ctx, allowed, ct);
    }

    private async Task<CmsCollectionDto> ToDtoAsync(CmsCollectionContext ctx, List<string> allowed, CancellationToken ct)
    {
        var c = ctx.Entity;
        var count = await _db.CmsRecords.AsNoTracking().CountAsync(r => r.CollectionId == c.Id, ct);
        var hidden = (await _access.DecideAsync(ctx.Resource, CmsActions.Read, ct)).DeniedFields;
        var canDesign = await _access.CanAsync(CmsResources.DataSchema, CmsActions.Read, ct);
        // Users who may not read a field don't see its definition either (unless they design collections).
        var fields = canDesign ? ctx.Fields : ctx.Fields.Where(f => !hidden.Contains(f.Name)).ToList();
        return new CmsCollectionDto(c.Id, c.Slug, c.Name, c.PluralName, c.Description, c.Icon, c.Group, fields, ctx.Settings, c.SchemaVersion, c.IsSystem, count,
            allowed,
            await _access.CanAsync(CmsResources.DataSchema, CmsActions.Update, ct),
            await _access.CanRequestAsync(CmsResources.DataSchema, CmsActions.Delete, ct),
            c.CreatedAtUtc, c.UpdatedAtUtc);
    }

    private static void Normalize(CmsCollectionRequest request)
    {
        request.Name = request.Name?.Trim() ?? string.Empty;
        request.PluralName = string.IsNullOrWhiteSpace(request.PluralName) ? request.Name : request.PluralName.Trim();
        request.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        request.Icon = string.IsNullOrWhiteSpace(request.Icon) ? null : request.Icon.Trim();
        request.Group = string.IsNullOrWhiteSpace(request.Group) ? null : request.Group.Trim();
        request.Settings ??= new CmsCollectionSettings();
        if (string.IsNullOrEmpty(request.Settings.TitleField))
            request.Settings.TitleField = request.Fields.FirstOrDefault(f => CmsFieldTypes.TitleCapable.Contains(f.Type) && !f.HasMany)?.Name;
    }

    private static CmsValidationErrors ValidateBasics(CmsCollectionRequest request)
    {
        var errors = new CmsValidationErrors();
        if (request.Name.Length is 0 or > 120) errors.AddOnce("name", "Give the collection a name of at most 120 characters.");
        if (request.PluralName!.Length > 120) errors.AddOnce("pluralName", "The plural name can have at most 120 characters.");
        if (request.Description is { Length: > 1000 }) errors.AddOnce("description", "The description can have at most 1000 characters.");
        if (request.Icon is { Length: > 64 }) errors.AddOnce("icon", "Choose a shorter icon name.");
        if (request.Group is { Length: > 64 }) errors.AddOnce("group", "Choose a shorter group name.");
        return errors;
    }

    public async Task<CmsCollectionDto> CreateAsync(CmsCollectionRequest request, CancellationToken ct)
    {
        await _modules.RequireEnabledAsync("data", ct);
        await _access.RequireAsync(CmsResources.DataSchema, CmsActions.Create, ct);
        Normalize(request);
        var slug = string.IsNullOrWhiteSpace(request.Slug) ? CmsText.Slugify(request.PluralName) : request.Slug.Trim();

        var errors = ValidateBasics(request);
        if (!CmsSchemaValidator.IsValidSlug(slug))
            errors.AddOnce("slug", "Use lower-case letters, digits and hyphens, starting with a letter. Some words such as 'new' are reserved.");
        else if (await _db.CmsCollections.AnyAsync(c => c.Slug == slug, ct))
            errors.AddOnce("slug", $"There is already a collection '{slug}'.");

        var maxCollections = (int)await _modules.GetNumberAsync("data", "maxCollections", 200, ct);
        if (await _db.CmsCollections.CountAsync(ct) >= maxCollections)
            throw CmsException.Conflict("LIMIT_REACHED", $"This installation allows {maxCollections} collections. An administrator can raise the limit under System → Modules.");

        var known = await _db.CmsCollections.Select(c => c.Slug).ToListAsync(ct);
        known.Add(slug);
        var maxFields = (int)await _modules.GetNumberAsync("data", "maxFieldsPerCollection", 200, ct);
        foreach (var (k, v) in CmsSchemaValidator.Validate(request.Fields, request.Settings!, known, maxFields)) errors.AddOnce(k, v);
        if (errors.Count > 0) throw CmsException.Invalid("Check the collection.", errors);

        var userId = _access.RequireUserId();
        var collection = new CmsCollection
        {
            Slug = slug,
            Name = request.Name,
            PluralName = request.PluralName!,
            Description = request.Description,
            Icon = request.Icon,
            Group = request.Group,
            FieldsJson = CmsJson.Serialize(request.Fields),
            SettingsJson = CmsJson.Serialize(request.Settings),
            SchemaVersion = 1,
            CreatedById = userId,
            UpdatedById = userId
        };
        _db.CmsCollections.Add(collection);
        _db.CmsCollectionVersions.Add(new CmsCollectionVersion
        {
            CollectionId = collection.Id,
            Version = 1,
            FieldsJson = collection.FieldsJson,
            SettingsJson = collection.SettingsJson,
            ChangesJson = CmsJson.Serialize(new CmsSchemaChangesDto(request.Fields.Select(f => f.Name).ToList(), new(), new(), new(), new(), 0)),
            Note = string.IsNullOrWhiteSpace(request.Note) ? "Created" : CmsText.Truncate(request.Note, 500),
            AuthorId = userId,
            AuthorEmail = _access.Context.Email
        });
        CmsAudit.Add(_db, _access.Context, "cms.collection.create", "cms.collection", collection.Id.ToString(),
            new { collection = slug, name = collection.Name, fields = request.Fields.Count });
        await _db.SaveChangesAsync(ct);
        return await GetAsync(slug, ct);
    }

    public async Task<(CmsCollectionDto Collection, CmsSchemaChangesDto Changes)> UpdateAsync(string slug, CmsCollectionRequest request, CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.DataSchema, CmsActions.Update, ct);
        var ctx = await LoadAsync(slug, ct, tracked: true);
        var collection = ctx.Entity;
        if (request.ExpectedSchemaVersion.HasValue && request.ExpectedSchemaVersion != collection.SchemaVersion)
            throw CmsException.Conflict("SCHEMA_CHANGED", $"Someone changed this collection in the meantime (now version {collection.SchemaVersion}). Reload and apply your change again.");

        Normalize(request);
        var errors = ValidateBasics(request);
        var known = await _db.CmsCollections.Select(c => c.Slug).ToListAsync(ct);
        var maxFields = (int)await _modules.GetNumberAsync("data", "maxFieldsPerCollection", 200, ct);
        foreach (var (k, v) in CmsSchemaValidator.Validate(request.Fields, request.Settings!, known, maxFields)) errors.AddOnce(k, v);
        // Duplicate or empty names were reported above; stop before they break the comparison below.
        if (errors.Count > 0) throw CmsException.Invalid("Check the collection.", errors);

        var oldByName = ctx.Fields.ToDictionary(f => f.Name, StringComparer.Ordinal);
        var newByName = request.Fields.ToDictionary(f => f.Name, StringComparer.Ordinal);
        var renames = request.Renames ?? new Dictionary<string, string>();
        foreach (var (from, to) in renames)
        {
            if (!oldByName.ContainsKey(from)) errors.AddOnce($"renames.{from}", $"'{from}' is not a current field.");
            else if (!newByName.ContainsKey(to)) errors.AddOnce($"renames.{from}", $"'{to}' is not in the new fields.");
            else if (oldByName.ContainsKey(to)) errors.AddOnce($"renames.{from}", $"'{to}' already exists; choose a new name.");
        }
        if (errors.Count > 0) throw CmsException.Invalid("Check the collection.", errors);

        var renamedTo = renames.ToDictionary(r => r.Value, r => r.Key, StringComparer.Ordinal);
        var added = request.Fields.Where(f => !oldByName.ContainsKey(f.Name) && !renamedTo.ContainsKey(f.Name)).Select(f => f.Name).ToList();
        var removed = ctx.Fields.Where(f => !newByName.ContainsKey(f.Name) && !renames.ContainsKey(f.Name)).Select(f => f.Name).ToList();
        var typeChanged = new List<CmsTypeChangeDto>();
        var nowRequired = new List<string>();
        foreach (var field in request.Fields)
        {
            var oldName = renamedTo.TryGetValue(field.Name, out var o) ? o : field.Name;
            if (!oldByName.TryGetValue(oldName, out var old)) continue;
            if (old.Type != field.Type || old.HasMany != field.HasMany)
                typeChanged.Add(new CmsTypeChangeDto(field.Name, old.Type + (old.HasMany ? "[]" : ""), field.Type + (field.HasMany ? "[]" : "")));
            if (field.Required && !old.Required) nowRequired.Add(field.Name);
        }

        // Changing a field to a type that can't hold its stored values would lose data: refuse while records use it.
        foreach (var change in typeChanged)
        {
            var oldName = renamedTo.TryGetValue(change.Field, out var o) ? o : change.Field;
            var old = oldByName[oldName];
            var neu = newByName[change.Field];
            if (CmsFieldTypes.Family(old.Type) == CmsFieldTypes.Family(neu.Type) && old.HasMany == neu.HasMany) continue;
            var inUse = await _executor.QueryAsync(new CmsRecordQuery
            {
                CollectionId = collection.Id,
                Filter = new CmsResolvedFilter { Kind = "cond", Condition = new CmsResolvedCondition { Path = new[] { oldName }, FieldType = old.Type, HasMany = old.HasMany, Op = "exists", Value = JsonValue.Create(true) } },
                Take = 1
            }, ct);
            if (inUse.Total > 0)
                throw CmsException.Conflict("TYPE_CHANGE_BLOCKED",
                    $"'{neu.DisplayLabel}' can't change from {change.From} to {change.To}: {inUse.Total} record(s) have a value that wouldn't fit. Add a new field instead and move the values.");
        }

        var userId = _access.RequireUserId();
        var titleChanged = request.Settings!.TitleField != ctx.Settings.TitleField;
        var updated = 0;
        if (renames.Count > 0 || titleChanged)
        {
            var records = await _db.CmsRecords.Where(r => r.CollectionId == collection.Id).ToListAsync(ct);
            foreach (var record in records)
            {
                var data = CmsJson.ParseObject(record.DataJson);
                var changed = Rename(data, renames);
                if (record.PublishedJson is not null)
                {
                    var published = CmsJson.ParseObject(record.PublishedJson);
                    if (Rename(published, renames)) record.PublishedJson = CmsJson.ToJson(published);
                }
                var title = CmsRecordService.TitleOf(data, request.Settings);
                if (changed) record.DataJson = CmsJson.ToJson(data);
                if (title != record.Title) { record.Title = title; changed = true; }
                if (changed) updated++;
            }
        }

        var changes = new CmsSchemaChangesDto(added, removed, renames.Select(r => new CmsRenameDto(r.Key, r.Value)).ToList(), typeChanged, nowRequired, updated);
        collection.Name = request.Name;
        collection.PluralName = request.PluralName!;
        collection.Description = request.Description;
        collection.Icon = request.Icon;
        collection.Group = request.Group;
        collection.FieldsJson = CmsJson.Serialize(request.Fields);
        collection.SettingsJson = CmsJson.Serialize(request.Settings);
        collection.SchemaVersion += 1;
        collection.UpdatedById = userId;
        _db.CmsCollectionVersions.Add(new CmsCollectionVersion
        {
            CollectionId = collection.Id,
            Version = collection.SchemaVersion,
            FieldsJson = collection.FieldsJson,
            SettingsJson = collection.SettingsJson,
            ChangesJson = CmsJson.Serialize(changes),
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : CmsText.Truncate(request.Note, 500),
            AuthorId = userId,
            AuthorEmail = _access.Context.Email
        });
        CmsAudit.Add(_db, _access.Context, "cms.collection.update", "cms.collection", collection.Id.ToString(),
            new { collection = slug, version = collection.SchemaVersion, changes.Added, changes.Removed, changes.Renamed, changes.TypeChanged, recordsUpdated = updated });
        await _db.SaveChangesAsync(ct);
        return (await GetAsync(slug, ct), changes);
    }

    private static bool Rename(JsonObject data, Dictionary<string, string> renames)
    {
        var changed = false;
        foreach (var (from, to) in renames)
        {
            if (!data.TryGetPropertyValue(from, out var value)) continue;
            data.Remove(from);
            data[to] = value?.DeepClone();
            changed = true;
        }
        return changed;
    }

    public async Task DeleteAsync(string slug, string? confirm, CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.DataSchema, CmsActions.Delete, ct);
        var ctx = await LoadAsync(slug, ct, tracked: true);
        if (!string.Equals(confirm, slug, StringComparison.Ordinal))
            throw CmsException.Invalid($"To delete this collection and all its records, confirm with its key '{slug}'.");

        var others = await _db.CmsCollections.AsNoTracking().Where(c => c.Id != ctx.Entity.Id).ToListAsync(ct);
        var referencing = others.Where(c => References(ParseFields(c.FieldsJson), slug)).Select(c => c.PluralName).ToList();
        if (referencing.Count > 0)
            throw CmsException.Conflict("COLLECTION_IN_USE", $"Remove the links to this collection first, in: {string.Join(", ", referencing)}.");

        var now = DateTime.UtcNow;
        var records = await _db.CmsRecords.Where(r => r.CollectionId == ctx.Entity.Id).ToListAsync(ct);
        foreach (var record in records)
        {
            record.IsDeleted = true;
            record.DeletedAtUtc = now;
        }
        var collection = ctx.Entity;
        collection.IsDeleted = true;
        collection.DeletedAtUtc = now;
        // Frees the key for a new collection; the deleted one stays in the database.
        collection.Slug = CmsText.Truncate($"{slug}--deleted-{Guid.NewGuid():N}", 64);
        CmsAudit.Add(_db, _access.Context, "cms.collection.delete", "cms.collection", collection.Id.ToString(),
            new { collection = slug, records = records.Count });
        await _db.SaveChangesAsync(ct);
    }

    private static bool References(IEnumerable<CmsField> fields, string slug) =>
        fields.Any(f => f.Type == CmsFieldTypes.Relationship && f.RelationTo == slug || f.Fields is not null && References(f.Fields, slug));

    public async Task<List<CmsCollectionVersionDto>> VersionsAsync(string slug, CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.DataSchema, CmsActions.Read, ct);
        var ctx = await LoadAsync(slug, ct);
        var versions = await _db.CmsCollectionVersions.AsNoTracking()
            .Where(v => v.CollectionId == ctx.Entity.Id)
            .OrderByDescending(v => v.Version)
            .Take(100)
            .ToListAsync(ct);
        return versions.Select(v => new CmsCollectionVersionDto(v.Version, v.Note, v.AuthorEmail, v.CreatedAtUtc,
            JsonNode.Parse(v.ChangesJson), ParseFields(v.FieldsJson))).ToList();
    }
}
