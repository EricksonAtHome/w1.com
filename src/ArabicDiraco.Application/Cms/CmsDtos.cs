using System.Text.Json.Nodes;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Cms;

// ---------------------------------------------------------------- Collections

public sealed record CmsCollectionSummaryDto(
    Guid Id, string Slug, string Name, string PluralName, string? Description, string? Icon, string? Group,
    int SchemaVersion, bool IsSystem, int RecordCount, Dictionary<string, int> StatusCounts,
    IReadOnlyList<string> AllowedActions, DateTime CreatedAtUtc, DateTime? UpdatedAtUtc);

public sealed record CmsCollectionDto(
    Guid Id, string Slug, string Name, string PluralName, string? Description, string? Icon, string? Group,
    List<CmsField> Fields, CmsCollectionSettings Settings, int SchemaVersion, bool IsSystem, int RecordCount,
    IReadOnlyList<string> AllowedActions, bool CanEditSchema, bool CanDeleteCollection,
    DateTime CreatedAtUtc, DateTime? UpdatedAtUtc);

public sealed class CmsCollectionRequest
{
    public string? Slug { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? PluralName { get; set; }
    public string? Description { get; set; }
    public string? Icon { get; set; }
    public string? Group { get; set; }
    public List<CmsField> Fields { get; set; } = new();
    public CmsCollectionSettings? Settings { get; set; }
    /// <summary>Fields renamed in this change, old name → new name. Stored values move to the new name.</summary>
    public Dictionary<string, string>? Renames { get; set; }
    public string? Note { get; set; }
    /// <summary>The schema version the change is based on; refused when someone changed the schema in between.</summary>
    public int? ExpectedSchemaVersion { get; set; }
}

public sealed record CmsRenameDto(string From, string To);
public sealed record CmsTypeChangeDto(string Field, string From, string To);

public sealed record CmsSchemaChangesDto(
    List<string> Added, List<string> Removed, List<CmsRenameDto> Renamed, List<CmsTypeChangeDto> TypeChanged,
    List<string> NowRequired, int RecordsUpdated);

public sealed record CmsCollectionVersionDto(
    int Version, string? Note, string? AuthorEmail, DateTime CreatedAtUtc, JsonNode? Changes, List<CmsField>? Fields);

// ---------------------------------------------------------------- Records

/// <summary>What the user may do with a record. Actions in <see cref="NeedsApproval"/> are allowed only through an approval request.</summary>
public sealed record CmsRecordAccessDto(
    bool CanUpdate, bool CanDelete, bool CanPublish, bool CanCreate, IReadOnlyList<string> ReadOnlyFields, IReadOnlyList<string> HiddenFields,
    IReadOnlyList<string>? NeedsApproval = null);

public sealed record CmsLockDto(Guid UserId, string? UserEmail, DateTime ExpiresAtUtc, bool IsMine);

public sealed record CmsRelationDto(Guid Id, string Collection, string Title, string? Slug, string Status);

public sealed record CmsRecordDto(
    Guid Id, string Collection, string Title, string? Slug, string Status, int Revision,
    JsonObject Data, JsonObject? PublishedData,
    Guid? OwnerId, Guid? CreatedById, Guid? UpdatedById,
    DateTime CreatedAtUtc, DateTime? UpdatedAtUtc, DateTime? PublishedAtUtc, DateTime? ScheduledPublishAtUtc,
    DateTime? ExpiresAtUtc, DateTime? ArchivedAtUtc, int SortOrder, bool IsExpired,
    CmsRecordAccessDto? Access, CmsLockDto? Lock, Dictionary<string, CmsRelationDto>? Relations);

public sealed record CmsSearchHitDto(string Collection, string CollectionName, Guid Id, string Title, string Status, DateTime ChangedAtUtc);

public sealed record CmsRecordListDto(List<CmsRecordDto> Items, int Total, int Page, int PageSize, Dictionary<string, CmsRelationDto> Relations);

public sealed class CmsRecordListQuery
{
    public string? Q { get; set; }
    /// <summary>A <see cref="CmsFilter"/> as JSON.</summary>
    public string? Filter { get; set; }
    public string? Sort { get; set; }
    /// <summary>all (default, without archived), draft, published, changed, archived, scheduled, expired.</summary>
    public string? Status { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public sealed class CmsRecordWriteRequest
{
    public JsonObject? Data { get; set; }
    /// <summary>Publish right after saving.</summary>
    public bool Publish { get; set; }
    /// <summary>The revision the edit is based on; refused when the record changed in between.</summary>
    public int? BaseRevision { get; set; }
    public string? Note { get; set; }
    public DateTime? ScheduledPublishAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public Guid? OwnerId { get; set; }
    public int? SortOrder { get; set; }
}

public sealed class CmsRecordMetaRequest
{
    public DateTime? ScheduledPublishAt { get; set; }
    public bool ClearSchedule { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public bool ClearExpiry { get; set; }
    public Guid? OwnerId { get; set; }
    public int? SortOrder { get; set; }
}

public sealed class CmsNoteRequest
{
    public string? Note { get; set; }
}

public sealed class CmsBulkRequest
{
    public List<Guid> Ids { get; set; } = new();
    /// <summary>publish, unpublish, archive, unarchive, delete, set.</summary>
    public string Action { get; set; } = string.Empty;
    public string? Field { get; set; }
    public JsonNode? Value { get; set; }
}

public sealed record CmsBulkItemResult(Guid Id, bool Ok, string? Error);
public sealed record CmsBulkResultDto(int Succeeded, int Failed, List<CmsBulkItemResult> Results);

public sealed record CmsVersionDto(int Number, string Kind, string? Note, Guid? AuthorId, string? AuthorEmail, DateTime CreatedAtUtc, JsonObject? Data);

public sealed record CmsDiffEntry(string Path, string Change, JsonNode? Before, JsonNode? After);
public sealed record CmsCompareDto(string From, string To, List<CmsDiffEntry> Changes);

public sealed record CmsActivityDto(string Action, string? UserEmail, DateTime TimestampUtc, JsonNode? Details);

// ---------------------------------------------------------------- Public API

public sealed record CmsPublicRecordDto(Guid Id, string? Slug, string Title, JsonObject Data, DateTime? PublishedAtUtc, DateTime? UpdatedAtUtc);
public sealed record CmsPublicListDto(List<CmsPublicRecordDto> Items, int Total, int Page, int PageSize, Dictionary<string, CmsRelationDto> Relations);

// ---------------------------------------------------------------- Roles

public sealed record CmsRoleDto(
    Guid Id, string Key, string Name, string? Description, CmsPermissionDocument Permissions, bool IsSystem, bool Editable, int AssignedUsers);

public sealed class CmsRoleRequest
{
    public string? Key { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public CmsPermissionDocument Permissions { get; set; } = new();
}

public sealed record CmsRoleAssignmentDto(string Role, DateTime? ExpiresAtUtc, string? Reason, Guid? ApprovalId);

/// <summary>A user's access. <c>Roles</c> are the roles in effect now; <c>Assignments</c> are the explicit ones that haven't ended.</summary>
public sealed record CmsUserAccessDto(
    Guid UserId, string Email, string DisplayName, string AccountRole, List<string> Roles, bool Explicit, string? DefaultRole,
    List<CmsRoleAssignmentDto>? Assignments = null);

public sealed class CmsUserRolesRequest
{
    public List<string> Roles { get; set; } = new();
    /// <summary>End time per role key, for temporary roles. Roles not listed are permanent.</summary>
    public Dictionary<string, DateTime?>? ExpiresAt { get; set; }
    public string? Reason { get; set; }
}

// ---------------------------------------------------------------- Registry and modules

public sealed record CmsNavItemDto(string Label, string Path, string Icon, string Group, string Module, string? Keywords);

public sealed record CmsResourceDto(string Key, string Label, string Group, string Module, IReadOnlyList<string> Actions, IReadOnlyList<string> AllowedActions);

public sealed record CmsRegistryCollectionDto(string Slug, string Name, string PluralName, string? Icon, string? Group, IReadOnlyList<string> AllowedActions);

public sealed record CmsRegistryDto(
    string CoreVersion, string Environment, List<string> Roles, List<CmsNavItemDto> Navigation, List<CmsResourceDto> Resources,
    List<CmsRegistryCollectionDto> Collections, List<string> EnabledModules);

public sealed record CmsModuleDto(
    string Key, string Name, string Description, string Version, string RequiresCore, IReadOnlyDictionary<string, string> Dependencies,
    bool CanDisable, bool Enabled, bool Compatible, List<string> Problems, IReadOnlyList<CmsField> ConfigFields, JsonObject Config,
    IReadOnlyList<CmsResourceDefinition> Resources);

public sealed class CmsModuleUpdateRequest
{
    public bool? Enabled { get; set; }
    public JsonObject? Config { get; set; }
}

public sealed record CmsMigrationDto(string Id, string Description, DateTime AppliedAtUtc, string Mode);

// ---------------------------------------------------------------- Database access for queries

/// <summary>A query over the records of one collection.</summary>
public sealed class CmsRecordQuery
{
    public Guid CollectionId { get; init; }
    /// <summary>Query published data (public API) instead of the working data.</summary>
    public bool UsePublished { get; init; }
    public CmsResolvedFilter Filter { get; init; } = CmsResolvedFilter.True;
    public string? Search { get; init; }
    public List<string[]> SearchPaths { get; init; } = new();
    public CmsResolvedSort Sort { get; init; } = new() { System = "updatedAt", Descending = true };
    public int Skip { get; init; }
    public int Take { get; init; } = 25;
    /// <summary>Leave out records that expired before this moment.</summary>
    public DateTime? NotExpiredAt { get; init; }
    public Guid? ExcludeId { get; init; }
}

/// <summary>Runs record queries in the database: SQL over jsonb on PostgreSQL, in memory otherwise. Same results either way.</summary>
public interface ICmsRecordQueryExecutor
{
    Task<(List<CmsRecord> Items, int Total)> QueryAsync(CmsRecordQuery query, CancellationToken ct);
}

/// <summary>Differences between two JSON documents, path by path.</summary>
public static class CmsJsonDiff
{
    public static List<CmsDiffEntry> Compare(JsonNode? before, JsonNode? after, int limit = 500)
    {
        var result = new List<CmsDiffEntry>();
        Walk(before, after, string.Empty, result, limit);
        return result;
    }

    private static void Walk(JsonNode? a, JsonNode? b, string path, List<CmsDiffEntry> result, int limit)
    {
        if (result.Count >= limit) return;
        if (a is JsonObject oa && b is JsonObject ob)
        {
            foreach (var key in oa.Select(p => p.Key).Union(ob.Select(p => p.Key)).Distinct())
                Walk(oa[key], ob[key], path.Length == 0 ? key : $"{path}.{key}", result, limit);
            return;
        }
        if (a is JsonArray aa && b is JsonArray ab && aa.All(i => i is JsonObject) && ab.All(i => i is JsonObject))
        {
            for (var i = 0; i < Math.Max(aa.Count, ab.Count); i++)
                Walk(i < aa.Count ? aa[i] : null, i < ab.Count ? ab[i] : null, $"{path}.{i}", result, limit);
            return;
        }
        if (CmsJson.Equal(a, b)) return;
        var change = a is null ? "added" : b is null ? "removed" : "changed";
        result.Add(new CmsDiffEntry(path, change, a?.DeepClone(), b?.DeepClone()));
    }
}
