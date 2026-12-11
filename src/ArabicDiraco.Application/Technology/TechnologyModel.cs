using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArabicDiraco.Application.Technology;

public static class TechnologyResources
{
    /// <summary>Projects in the technology registry: read, create, update, delete, publish (approve for integration), manage (licence acceptance).</summary>
    public const string Registry = "technology-registry";
    /// <summary>Software bills of materials: read, create (import).</summary>
    public const string Sbom = "technology-sbom";
}

public static class TechnologyClassifications
{
    public const string Evaluate = "evaluate", ApprovedIntegration = "approved_integration", ApprovedReference = "approved_reference", Rejected = "rejected";
    public static readonly IReadOnlyList<string> All = new[] { Evaluate, ApprovedIntegration, ApprovedReference, Rejected };
    /// <summary>Classifications that can be set directly; approval for integration only comes through an approval request.</summary>
    public static readonly IReadOnlyList<string> Direct = new[] { Evaluate, ApprovedReference, Rejected };
}

/// <summary>The integration lifecycle: Research → Licence review → Security review → Compatibility review → Technical proposal → Approval → Integration → Testing → Monitoring.</summary>
public static class TechnologyStages
{
    public const string Research = "research", LicenceReview = "licence_review", SecurityReview = "security_review",
        CompatibilityReview = "compatibility_review", TechnicalProposal = "technical_proposal", Approval = "approval",
        Integration = "integration", Testing = "testing", Monitoring = "monitoring";
    public static readonly IReadOnlyList<string> All = new[]
        { Research, LicenceReview, SecurityReview, CompatibilityReview, TechnicalProposal, Approval, Integration, Testing, Monitoring };
    /// <summary>Stages anyone with update can move between, before the approval.</summary>
    public static readonly IReadOnlyList<string> BeforeApproval = new[] { Research, LicenceReview, SecurityReview, CompatibilityReview, TechnicalProposal };
    /// <summary>Stages that need the project to be approved for integration.</summary>
    public static readonly IReadOnlyList<string> AfterApproval = new[] { Integration, Testing, Monitoring };
    public static int Index(string stage) => All is string[] a ? Array.IndexOf(a, stage) : All.ToList().IndexOf(stage);
}

public static class TechnologyCategories
{
    public static readonly IReadOnlyList<string> All = new[]
        { "cms", "automation", "ai", "analytics", "monitoring", "security", "identity", "finance", "documents", "search", "data", "business", "devtools", "other" };
}

public static class TechnologyDecisionKinds
{
    public const string Created = "created", Updated = "updated", Stage = "stage", Classification = "classification", Inspected = "inspected",
        LicenceAccepted = "licence_accepted", Approved = "approved", ApprovalReset = "approval_reset", Deleted = "deleted";
}

// ---------------------------------------------------------------- DTOs

public sealed record TechnologyAdvisoryDto(string Id, string Severity, DateTime? PublishedAtUtc, string Summary, string? Url);

public sealed record TechnologyLicenceDto(string? Expression, string Class, string ClassLabel, string Method, string Outcome, string Reason,
    bool Accepted, string? AcceptedByEmail, DateTime? AcceptedAtUtc);

public sealed record TechnologyPendingApprovalDto(Guid Id, string Operation, string Title, int ApprovalCount, int RequiredApprovals, string? RequestedByEmail);

public sealed record TechnologyProjectDto(
    Guid Id, string Key, string Name, string? RepositoryUrl, string? Language, string Category, string Purpose, string? IntegrationLocation,
    string Method, string Classification, string Stage, TechnologyLicenceDto Licence, string? LicenceNotes,
    string? Version, string? LatestRelease, DateTime? LatestReleaseAtUtc, DateTime? LastPushAtUtc, bool IsArchived, int? Stars,
    string MaintenanceStatus, string SecurityStatus, int AdvisoryCount, IReadOnlyList<TechnologyAdvisoryDto> Advisories, DateTime? InspectedAtUtc,
    string? Dependencies, string? UpgradePolicy, string? Owner, string? DecisionNotes,
    string? ApprovedByEmail, DateTime? ApprovedAtUtc, IReadOnlyList<TechnologyPendingApprovalDto> PendingApprovals,
    IReadOnlyList<string> Blockers, bool CanInspect, DateTime CreatedAtUtc, DateTime? UpdatedAtUtc);

public sealed record TechnologyProjectListDto(IReadOnlyList<TechnologyProjectDto> Items, TechnologyCountsDto Counts, bool CanCreate, bool CanUpdate, bool CanDelete, bool CanSubmit);

public sealed record TechnologyCountsDto(int Total, IReadOnlyDictionary<string, int> ByClassification, IReadOnlyDictionary<string, int> ByLicenceClass, int Attention);

public sealed record TechnologyDecisionDto(Guid Id, string Kind, string? FromStage, string? ToStage, string? FromClassification, string? ToClassification,
    string? Note, string? ActorEmail, string ActorType, Guid? ApprovalId, DateTime CreatedAtUtc);

public sealed record TechnologyCatalogDto(
    IReadOnlyList<string> Stages, IReadOnlyList<string> Classifications, IReadOnlyList<string> Methods, IReadOnlyList<string> Categories,
    IReadOnlyList<TechnologyLicenceClassDto> LicenceClasses, int PolicyVersion);

/// <summary>What the signed-in person may do in the registry. Submit means they may send for approval or ask for licence acceptance.</summary>
public sealed record TechnologyAccessDto(bool CanRead, bool CanCreate, bool CanUpdate, bool CanDelete, bool CanSubmit, bool CanReadSbom, bool CanImportSbom);

public sealed record TechnologyLicenceClassDto(string Key, string Label, IReadOnlyDictionary<string, string> Rules);

public sealed record TechnologyLicenceCheckDto(string Expression, string Class, string ClassLabel, IReadOnlyDictionary<string, string> Outcomes);

public sealed record SbomSnapshotDto(Guid Id, string Name, string? Commit, string? Branch, string SpecVersion, DateTime? GeneratedAtUtc,
    int ComponentCount, int AllowedCount, int ReviewCount, int OwnerCount, int ForbiddenCount, string? ImportedByEmail, DateTime CreatedAtUtc);

public sealed record SbomComponentDto(string Ecosystem, string Name, string? Version, string? Purl, string? LicenceExpression, string LicenceClass, string Method, string Outcome);

public sealed record SbomSnapshotDetailDto(SbomSnapshotDto Snapshot, IReadOnlyList<SbomComponentDto> Components, int Total, IReadOnlyDictionary<string, int> ByEcosystem);

// ---------------------------------------------------------------- Inputs

public sealed class TechnologyProjectInput
{
    public string? Key { get; set; }
    public string? Name { get; set; }
    public string? RepositoryUrl { get; set; }
    public string? Language { get; set; }
    public string? Category { get; set; }
    public string? Purpose { get; set; }
    public string? IntegrationLocation { get; set; }
    public string? Method { get; set; }
    public string? Classification { get; set; }
    public string? Stage { get; set; }
    public string? LicenceExpression { get; set; }
    public string? LicenceNotes { get; set; }
    public string? Version { get; set; }
    public string? Dependencies { get; set; }
    public string? UpgradePolicy { get; set; }
    public string? Owner { get; set; }
    public string? DecisionNotes { get; set; }
    /// <summary>Why a stage or classification changes; kept in the history.</summary>
    public string? Note { get; set; }
}

public sealed class TechnologySubmitInput
{
    public string? Reason { get; set; }
}

// ---------------------------------------------------------------- GitHub inspection

/// <summary>What a repository inspection found. Nothing from the repository is downloaded or run: only its public metadata is read.</summary>
public sealed record TechnologyInspection(
    string? Description, string? Language, string? LicenceSpdx, bool IsArchived, DateTime? LastPushAtUtc, int? Stars,
    string? LatestRelease, DateTime? LatestReleaseAtUtc, IReadOnlyList<TechnologyAdvisoryDto> Advisories, bool AdvisoriesRead = true);

/// <summary>Reads a repository's public metadata (licence, activity, releases, published advisories).</summary>
public interface ITechnologySourceInspector
{
    bool CanInspect(string? repositoryUrl);
    Task<TechnologyInspection> InspectAsync(string repositoryUrl, CancellationToken ct);
}

public sealed class TechnologyInspectionException : Exception
{
    public TechnologyInspectionException(string message) : base(message) { }
}

public static partial class GitHubRepositoryAddress
{
    [GeneratedRegex(@"^https://github\.com/(?<owner>[A-Za-z0-9](?:[A-Za-z0-9-]{0,38}))/(?<repo>[A-Za-z0-9._-]{1,100}?)(?:\.git)?/?$")]
    private static partial Regex Pattern();

    /// <summary>Accepts only https://github.com/owner/repo (optionally .git or a trailing slash); nothing else is ever fetched.</summary>
    public static bool TryParse(string? url, out string owner, out string repo)
    {
        owner = repo = string.Empty;
        if (string.IsNullOrWhiteSpace(url)) return false;
        var m = Pattern().Match(url.Trim());
        if (!m.Success) return false;
        owner = m.Groups["owner"].Value;
        repo = m.Groups["repo"].Value;
        return repo is not "." and not ".." && !repo.StartsWith('.');
    }

    public static string Canonical(string owner, string repo) => $"https://github.com/{owner}/{repo}";
}

/// <summary>Maintenance and security labels from inspection data, the same on every server.</summary>
public static class TechnologyHealth
{
    public static string Maintenance(bool archived, DateTime? lastPush, DateTime now) =>
        archived ? "archived"
        : lastPush is null ? "unknown"
        : (now - lastPush.Value).TotalDays > 365 ? "stale"
        : (now - lastPush.Value).TotalDays > 180 ? "slow"
        : "active";

    /// <summary>none_published, older_only (nothing in the last 12 months), recent_moderate or recent_high (high or critical in the last 12 months).</summary>
    public static string Security(IReadOnlyCollection<TechnologyAdvisoryDto> advisories, DateTime now, bool read = true)
    {
        if (!read) return "unknown";
        if (advisories.Count == 0) return "none_published";
        var recent = advisories.Where(a => a.PublishedAtUtc is { } p && (now - p).TotalDays <= 365).ToList();
        if (recent.Count == 0) return "older_only";
        return recent.Any(a => a.Severity is "high" or "critical") ? "recent_high" : "recent_moderate";
    }

    public static bool NeedsAttention(string maintenance, string security) =>
        maintenance is "archived" or "stale" || security == "recent_high";
}

// ---------------------------------------------------------------- CycloneDX

public sealed record CycloneDxComponent(string Ecosystem, string Name, string? Version, string? Purl, string? LicenceExpression, string Method);

public sealed record CycloneDxDocument(string SpecVersion, DateTime? Timestamp, string? Name, string? Commit, string? Branch, IReadOnlyList<CycloneDxComponent> Components);

/// <summary>
/// Reads CycloneDX JSON (1.4–1.7): components (nested ones too), their package URL, licences and scope. Components
/// with scope <c>excluded</c> or <c>optional</c> are build-time only and are checked as tools.
/// </summary>
public static class CycloneDxReader
{
    public const int MaxComponents = 20000;

    public static CycloneDxDocument Read(JsonDocument doc)
    {
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("bomFormat", out var format) || format.GetString() != "CycloneDX")
            throw new FormatException("This is not a CycloneDX JSON document.");
        var spec = root.TryGetProperty("specVersion", out var sv) ? sv.GetString() ?? "" : "";
        if (spec is not ("1.4" or "1.5" or "1.6" or "1.7")) throw new FormatException($"CycloneDX {spec} is not supported; use 1.4 to 1.7.");

        DateTime? timestamp = null;
        string? name = null, commit = null, branch = null;
        if (root.TryGetProperty("metadata", out var meta) && meta.ValueKind == JsonValueKind.Object)
        {
            if (meta.TryGetProperty("timestamp", out var ts) && ts.ValueKind == JsonValueKind.String && DateTime.TryParse(ts.GetString(), null,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var t)) timestamp = t;
            if (meta.TryGetProperty("component", out var mc) && mc.ValueKind == JsonValueKind.Object && mc.TryGetProperty("name", out var mn)) name = mn.GetString();
            if (meta.TryGetProperty("properties", out var props) && props.ValueKind == JsonValueKind.Array)
                foreach (var p in props.EnumerateArray())
                {
                    var key = p.TryGetProperty("name", out var pn) ? pn.GetString() : null;
                    var value = p.TryGetProperty("value", out var pv) ? pv.GetString() : null;
                    if (key == "diraco:commit") commit = value;
                    else if (key == "diraco:branch") branch = value;
                }
        }

        var components = new List<CycloneDxComponent>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (root.TryGetProperty("components", out var list) && list.ValueKind == JsonValueKind.Array) Collect(list, components, seen);
        return new CycloneDxDocument(spec, timestamp, name, commit, branch, components);
    }

    private static void Collect(JsonElement list, List<CycloneDxComponent> into, HashSet<string> seen)
    {
        foreach (var c in list.EnumerateArray())
        {
            if (c.ValueKind != JsonValueKind.Object) continue;
            if (into.Count >= MaxComponents) throw new FormatException($"The SBOM has more than {MaxComponents} components.");
            var type = Str(c, "type");
            var name = Str(c, "name");
            if (!string.IsNullOrWhiteSpace(name) && type is null or "library" or "framework" or "application" or "container" or "platform")
            {
                var group = Str(c, "group");
                var purl = Str(c, "purl");
                var ecosystem = Ecosystem(purl);
                var fullName = string.IsNullOrEmpty(group) ? name! : ecosystem == "npm" ? $"{group}/{name}" : $"{group}:{name}";
                var version = Str(c, "version");
                var key = purl ?? $"{ecosystem}:{fullName}@{version}";
                if (seen.Add(key))
                {
                    var scope = Str(c, "scope");
                    var method = scope is "excluded" or "optional" ? TechnologyMethods.Tool : TechnologyMethods.Library;
                    into.Add(new CycloneDxComponent(ecosystem, Limit(fullName, 300)!, Limit(version, 100), Limit(purl, 500), Limit(Licences(c), 500), method));
                }
            }
            if (c.TryGetProperty("components", out var nested) && nested.ValueKind == JsonValueKind.Array) Collect(nested, into, seen);
        }
    }

    private static string? Licences(JsonElement c)
    {
        if (!c.TryGetProperty("licenses", out var licences) || licences.ValueKind != JsonValueKind.Array) return null;
        var parts = new List<string>();
        foreach (var l in licences.EnumerateArray())
        {
            if (l.TryGetProperty("expression", out var expr) && expr.GetString() is { Length: > 0 } e) { parts.Add(e); continue; }
            if (!l.TryGetProperty("license", out var lic) || lic.ValueKind != JsonValueKind.Object) continue;
            var id = Str(lic, "id") ?? Str(lic, "name");
            if (!string.IsNullOrWhiteSpace(id)) parts.Add(id);
        }
        // CycloneDX doesn't say whether several entries are a choice or all apply. A licence gate must not miss a
        // copyleft licence, so all of them count (AND); a real dual licence is written as an expression with OR.
        return parts.Count switch { 0 => null, 1 => parts[0], _ => string.Join(" AND ", parts.Select(p => p.Contains(' ') && !p.StartsWith('(') ? $"({p})" : p)) };
    }

    public static string Ecosystem(string? purl)
    {
        if (purl is null || !purl.StartsWith("pkg:", StringComparison.Ordinal)) return "other";
        var slash = purl.IndexOf('/', 4);
        var type = slash < 0 ? purl[4..] : purl[4..slash];
        return type switch { "nuget" or "npm" or "pypi" or "golang" or "maven" or "cargo" or "gem" or "github" => type, _ => "other" };
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static string? Limit(string? value, int max) => value is null ? null : value.Length <= max ? value : value[..max];
}
