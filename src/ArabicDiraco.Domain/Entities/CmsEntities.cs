using ArabicDiraco.Domain.Common;

namespace ArabicDiraco.Domain.Entities;

// Website operating system ("CMS"): collections defined in the admin, their records, versions,
// locks, roles and module state. The JSON columns are jsonb on PostgreSQL.

/// <summary>A data structure created in the admin, such as "Insurance plans" or "Companies".</summary>
public class CmsCollection : BaseEntity
{
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string PluralName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Icon { get; set; }
    public string? Group { get; set; }

    /// <summary>Field definitions (see the field engine).</summary>
    public string FieldsJson { get; set; } = "[]";

    /// <summary>Collection settings: title field, drafts, public API, list columns, version limit.</summary>
    public string SettingsJson { get; set; } = "{}";

    /// <summary>Increases with every schema change; each change is kept in <see cref="CmsCollectionVersion"/>.</summary>
    public int SchemaVersion { get; set; } = 1;

    public bool IsSystem { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}

/// <summary>A schema version of a collection, with what changed compared to the previous one.</summary>
public class CmsCollectionVersion : BaseEntity
{
    public Guid CollectionId { get; set; }
    public int Version { get; set; }
    public string FieldsJson { get; set; } = "[]";
    public string SettingsJson { get; set; } = "{}";
    public string ChangesJson { get; set; } = "{}";
    public string? Note { get; set; }
    public Guid? AuthorId { get; set; }
    public string? AuthorEmail { get; set; }
}

public enum CmsRecordStatus
{
    Draft = 0,
    Published = 1,
    /// <summary>Published, with saved changes that are not published yet.</summary>
    Changed = 2,
    Archived = 3
}

/// <summary>A record of a collection. Editors work on <see cref="DataJson"/>; the public API serves <see cref="PublishedJson"/>.</summary>
public class CmsRecord : BaseEntity
{
    public Guid CollectionId { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? Slug { get; set; }

    public string DataJson { get; set; } = "{}";
    public string? PublishedJson { get; set; }
    public string TranslationsJson { get; set; } = "{}";

    public CmsRecordStatus Status { get; set; } = CmsRecordStatus.Draft;
    /// <summary>Increases with every saved change; used to refuse saves based on an outdated copy.</summary>
    public int Revision { get; set; } = 1;
    public int SchemaVersion { get; set; } = 1;
    public int SortOrder { get; set; }

    public Guid? OwnerId { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public DateTime? PublishedAtUtc { get; set; }
    public DateTime? ScheduledPublishAtUtc { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
    public DateTime? ArchivedAtUtc { get; set; }
}

/// <summary>An immutable snapshot of a resource (for now: records), used for history, compare and rollback.</summary>
public class CmsVersion : BaseEntity
{
    public string ResourceType { get; set; } = string.Empty;
    public Guid ResourceId { get; set; }
    public int Number { get; set; }
    public string DataJson { get; set; } = "{}";
    /// <summary>create, save, publish, unpublish, restore.</summary>
    public string Kind { get; set; } = "save";
    public string? Note { get; set; }
    public Guid? AuthorId { get; set; }
    public string? AuthorEmail { get; set; }
}

/// <summary>Who is editing a resource right now. Renewed by the editor; expires on its own.</summary>
public class CmsLock : BaseEntity
{
    public string ResourceType { get; set; } = string.Empty;
    public Guid ResourceId { get; set; }
    public Guid UserId { get; set; }
    public string? UserEmail { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
}

/// <summary>A role with a permission document. Built-in roles have <see cref="IsSystem"/> set.</summary>
public class CmsRole : BaseEntity
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string PermissionsJson { get; set; } = "{}";
    public bool IsSystem { get; set; }
}

public class CmsUserRole : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public Guid? AssignedById { get; set; }
    /// <summary>A temporary assignment ends at this time; the engine ignores it afterwards.</summary>
    public DateTime? ExpiresAtUtc { get; set; }
    public string? Reason { get; set; }
    /// <summary>The approval request that granted this assignment, if any.</summary>
    public Guid? ApprovalId { get; set; }
}

/// <summary>
/// Permissions one user lends to another until a date. They count only while the person who gave them still holds the
/// same access themselves.
/// </summary>
public class CmsAccessGrant : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid GrantedById { get; set; }
    /// <summary>A permission document with rules only (never "all").</summary>
    public string PermissionsJson { get; set; } = "{}";
    public string Reason { get; set; } = string.Empty;
    public DateTime StartsAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public Guid? RevokedById { get; set; }
}

/// <summary>A request to carry out an operation once someone else approves it.</summary>
public class CmsApprovalRequest : BaseEntity
{
    /// <summary>The registered operation, for example <c>cms.record.delete</c>.</summary>
    public string Operation { get; set; } = string.Empty;
    public string Resource { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    /// <summary>The operation's input, as JSON.</summary>
    public string InputJson { get; set; } = "{}";
    public string Title { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }
    /// <summary>policy (a rule requires approval), access (asks for a role), or proposal (made by an AI agent or automation).</summary>
    public string Kind { get; set; } = "policy";
    public string? Reason { get; set; }

    public Guid RequestedById { get; set; }
    public string? RequestedByEmail { get; set; }
    public string RequestedByActorType { get; set; } = "user";
    public string? RequestedByActorId { get; set; }

    /// <summary>pending, approved, rejected, cancelled, expired, executed or failed.</summary>
    public string Status { get; set; } = "pending";
    public Guid? DecidedById { get; set; }
    public string? DecidedByEmail { get; set; }
    public DateTime? DecidedAtUtc { get; set; }
    public string? DecisionNote { get; set; }
    public DateTime? ExecutedAtUtc { get; set; }
    public string? ResultJson { get; set; }
    public string? Error { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    /// <summary>Impact class of the operation when it was asked for: low, medium, high or critical.</summary>
    public string Impact { get; set; } = "medium";
    /// <summary>How many different people must approve before it runs, fixed when the request is made.</summary>
    public int RequiredApprovals { get; set; } = 1;
    /// <summary>Raised on every change, so two people deciding at the same moment can't both carry it out.</summary>
    public int Revision { get; set; }
}

/// <summary>One person's decision on an approval request. Requests with dual authorization collect several. Never changed or deleted.</summary>
public class CmsApprovalVote : BaseEntity
{
    public Guid ApprovalId { get; set; }
    public Guid UserId { get; set; }
    public string? UserEmail { get; set; }
    /// <summary>approve or reject.</summary>
    public string Decision { get; set; } = "approve";
    public string? Note { get; set; }
}

/// <summary>How many different people must approve operations of one impact class (execution governance policy).</summary>
public class CmsGovernanceRule : BaseEntity
{
    public string Impact { get; set; } = string.Empty;
    public int RequiredApprovers { get; set; } = 1;
    public Guid? UpdatedById { get; set; }
}

/// <summary>Stored state of a module from the module registry: enabled or not, and its configuration.</summary>
public class CmsModuleState : BaseEntity
{
    public string Key { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    public string ConfigJson { get; set; } = "{}";
    public string Version { get; set; } = string.Empty;
    public Guid? UpdatedById { get; set; }
}

/// <summary>A database migration that has been applied.</summary>
public class CmsSchemaMigration
{
    public string Id { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime AppliedAtUtc { get; set; } = DateTime.UtcNow;
    /// <summary>"sql" when statements ran on PostgreSQL; "model" when the database is created from the model (in-memory).</summary>
    public string Mode { get; set; } = "sql";
}
