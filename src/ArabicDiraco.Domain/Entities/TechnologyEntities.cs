using ArabicDiraco.Domain.Common;

namespace ArabicDiraco.Domain.Entities;

/// <summary>
/// An open-source (or commercial) project DIRACO evaluates, uses or decided against: its repository, licence,
/// maintenance and advisory data, how it would be used, and where it is in the integration lifecycle. Approving a
/// project for integration always needs someone else's approval; copyleft, source-available and commercial licences
/// also need the owner to accept the licence terms first.
/// </summary>
public class TechnologyProject : BaseEntity
{
    /// <summary>Lowercase identifier, for example <c>opentelemetry-collector</c>. Never changes.</summary>
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    /// <summary>Canonical repository address, for example https://github.com/owner/repo. Only GitHub repositories can be inspected.</summary>
    public string? RepositoryUrl { get; set; }
    /// <summary>Main programming language, for example Go or TypeScript.</summary>
    public string? Language { get; set; }
    /// <summary>cms, automation, ai, analytics, monitoring, security, identity, finance, documents, search, data, business, devtools or other.</summary>
    public string Category { get; set; } = "other";
    /// <summary>The problem in DIRACO it solves.</summary>
    public string Purpose { get; set; } = string.Empty;
    /// <summary>Where it is or would be used: an app, a service, a CI job.</summary>
    public string? IntegrationLocation { get; set; }
    /// <summary>library, service, tool or reference: decides what the licence allows.</summary>
    public string Method { get; set; } = "reference";
    /// <summary>evaluate, approved_integration, approved_reference or rejected.</summary>
    public string Classification { get; set; } = "evaluate";
    /// <summary>research, licence_review, security_review, compatibility_review, technical_proposal, approval, integration, testing or monitoring.</summary>
    public string Stage { get; set; } = "research";

    /// <summary>SPDX licence expression, for example <c>MIT</c> or <c>AGPL-3.0-only</c>.</summary>
    public string? LicenceExpression { get; set; }
    /// <summary>Class from the licence policy: permissive, weak-copyleft, strong-copyleft, network-copyleft, source-available, commercial or unknown.</summary>
    public string LicenceClass { get; set; } = "unknown";
    /// <summary>Anything the licence expression doesn't say, for example "the ee/ folder is commercial".</summary>
    public string? LicenceNotes { get; set; }

    /// <summary>The version DIRACO uses or would pin.</summary>
    public string? Version { get; set; }
    public string? LatestRelease { get; set; }
    public DateTime? LatestReleaseAtUtc { get; set; }
    public DateTime? LastPushAtUtc { get; set; }
    public bool IsArchived { get; set; }
    public int? Stars { get; set; }
    /// <summary>unknown, active, slow, stale or archived; worked out at inspection.</summary>
    public string MaintenanceStatus { get; set; } = "unknown";
    /// <summary>unknown, none_published, older_only, recent_moderate or recent_high; worked out at inspection.</summary>
    public string SecurityStatus { get; set; } = "unknown";
    public int AdvisoryCount { get; set; }
    /// <summary>The most recent published advisories at the last inspection (identifier, severity, date, summary), as JSON.</summary>
    public string? AdvisoriesJson { get; set; }
    public DateTime? InspectedAtUtc { get; set; }

    public string? Dependencies { get; set; }
    public string? UpgradePolicy { get; set; }
    /// <summary>Internal owner: a team or person responsible for upgrades.</summary>
    public string? Owner { get; set; }
    /// <summary>Why the current classification was chosen.</summary>
    public string? DecisionNotes { get; set; }

    /// <summary>The licence expression the owner accepted. If the licence changes later, the acceptance no longer counts.</summary>
    public string? LicenceAcceptedExpression { get; set; }
    public string? LicenceAcceptedMethod { get; set; }
    public Guid? LicenceAcceptedById { get; set; }
    public string? LicenceAcceptedByEmail { get; set; }
    public DateTime? LicenceAcceptedAtUtc { get; set; }
    public Guid? LicenceAcceptanceApprovalId { get; set; }

    public Guid? ApprovedById { get; set; }
    public string? ApprovedByEmail { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public Guid? ApprovalId { get; set; }

    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}

/// <summary>
/// One step in a technology project's history: created, edited, moved to a stage, classified, inspected, licence
/// accepted or approved. Rows are never changed or removed (a database trigger refuses it).
/// </summary>
public class TechnologyDecision : BaseEntity
{
    public Guid ProjectId { get; set; }
    /// <summary>created, updated, stage, classification, inspected, licence_accepted or approved.</summary>
    public string Kind { get; set; } = string.Empty;
    public string? FromStage { get; set; }
    public string? ToStage { get; set; }
    public string? FromClassification { get; set; }
    public string? ToClassification { get; set; }
    public string? Note { get; set; }
    public Guid? ActorId { get; set; }
    public string? ActorEmail { get; set; }
    /// <summary>user, ai, automation or system.</summary>
    public string ActorType { get; set; } = "user";
    public Guid? ApprovalId { get; set; }
}

/// <summary>
/// A software bill of materials imported from CI (CycloneDX JSON): every dependency that ships with a build, with its
/// licence checked against the licence policy. Snapshots are kept as they were imported.
/// </summary>
public class SbomSnapshot : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Commit { get; set; }
    public string? Branch { get; set; }
    /// <summary>CycloneDX spec version of the imported file, for example 1.5.</summary>
    public string SpecVersion { get; set; } = string.Empty;
    public DateTime? GeneratedAtUtc { get; set; }
    public int ComponentCount { get; set; }
    public int AllowedCount { get; set; }
    public int ReviewCount { get; set; }
    public int OwnerCount { get; set; }
    public int ForbiddenCount { get; set; }
    public Guid? ImportedById { get; set; }
    public string? ImportedByEmail { get; set; }
}

/// <summary>One dependency in an SBOM snapshot.</summary>
public class SbomComponent : BaseEntity
{
    public Guid SnapshotId { get; set; }
    /// <summary>Package ecosystem from the package URL: nuget, npm, pypi, golang, maven or other.</summary>
    public string Ecosystem { get; set; } = "other";
    public string Name { get; set; } = string.Empty;
    public string? Version { get; set; }
    public string? Purl { get; set; }
    public string? LicenceExpression { get; set; }
    public string LicenceClass { get; set; } = "unknown";
    /// <summary>library, or tool for build-only dependencies (CycloneDX scope "excluded" or "optional").</summary>
    public string Method { get; set; } = "library";
    /// <summary>allowed, review, owner or forbidden under the licence policy.</summary>
    public string Outcome { get; set; } = "review";
}
