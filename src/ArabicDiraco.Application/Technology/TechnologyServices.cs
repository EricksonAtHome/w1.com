using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Legal;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Technology;

/// <summary>
/// The technology registry (open-source brief §13–14): projects DIRACO evaluates or uses, with licence policy, repository
/// health and the integration lifecycle. Reading and writing go through the permission engine on
/// <c>technology-registry</c>; approval for integration and licence acceptance only happen through approval requests
/// decided by someone else, so no one can approve their own proposal. Nothing from a repository is downloaded or run.
/// </summary>
public sealed class TechnologyRegistryService
{
    public const string ApproveOperationKey = "technology.approve";
    public const string LicenceOperationKey = "technology.licence.accept";
    /// <summary>An inspection older than this no longer counts as the security review for an approval.</summary>
    public const int InspectionValidDays = 90;

    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;
    private readonly IServiceProvider _services;
    private readonly ITechnologySourceInspector _inspector;
    private readonly TechnologyLicencePolicy _policy = TechnologyLicencePolicy.Default;

    public TechnologyRegistryService(IApplicationDbContext db, CmsAccessService access, IServiceProvider services, ITechnologySourceInspector inspector)
    {
        _db = db;
        _access = access;
        _services = services;
        _inspector = inspector;
    }

    public TechnologyCatalogDto Catalog() => new(TechnologyStages.All, TechnologyClassifications.All, TechnologyMethods.All, TechnologyCategories.All,
        _policy.Order.Select(k => new TechnologyLicenceClassDto(k, _policy.Labels[k], _policy.Rules[k])).ToList(), _policy.Version);

    public async Task<TechnologyAccessDto> AccessAsync(CancellationToken ct)
    {
        _access.RequireUserId();
        return new TechnologyAccessDto(
            await _access.CanAsync(TechnologyResources.Registry, CmsActions.Read, ct),
            await _access.CanAsync(TechnologyResources.Registry, CmsActions.Create, ct),
            await _access.CanAsync(TechnologyResources.Registry, CmsActions.Update, ct),
            await _access.CanAsync(TechnologyResources.Registry, CmsActions.Delete, ct),
            await _access.CanRequestAsync(TechnologyResources.Registry, CmsActions.Update, ct),
            await _access.CanAsync(TechnologyResources.Sbom, CmsActions.Read, ct),
            await _access.CanAsync(TechnologyResources.Sbom, CmsActions.Create, ct));
    }

    public async Task<TechnologyLicenceCheckDto> CheckLicenceAsync(string? expression, CancellationToken ct)
    {
        await _access.RequireAsync(TechnologyResources.Registry, CmsActions.Read, ct);
        var cls = _policy.Classify(expression);
        return new TechnologyLicenceCheckDto(string.IsNullOrWhiteSpace(expression) ? "NOASSERTION" : _policy.Normalize(expression!), cls, _policy.Labels[cls],
            TechnologyMethods.All.ToDictionary(m => m, m => _policy.Outcome(cls, m)));
    }

    public async Task<TechnologyProjectListDto> ListAsync(string? classification, string? licenceClass, string? stage, string? query, CancellationToken ct)
    {
        await _access.RequireAsync(TechnologyResources.Registry, CmsActions.Read, ct);
        var all = await _db.TechnologyProjects.AsNoTracking().OrderBy(p => p.Name).ToListAsync(ct);
        var pending = await PendingAsync(null, ct);
        var now = DateTime.UtcNow;
        var counts = new TechnologyCountsDto(all.Count,
            TechnologyClassifications.All.ToDictionary(c => c, c => all.Count(p => p.Classification == c)),
            _policy.Order.ToDictionary(c => c, c => all.Count(p => p.LicenceClass == c)),
            all.Count(p => TechnologyHealth.NeedsAttention(p.MaintenanceStatus, p.SecurityStatus)));

        IEnumerable<TechnologyProject> items = all;
        if (!string.IsNullOrWhiteSpace(classification)) items = items.Where(p => p.Classification == classification);
        if (!string.IsNullOrWhiteSpace(licenceClass)) items = items.Where(p => p.LicenceClass == licenceClass);
        if (!string.IsNullOrWhiteSpace(stage)) items = items.Where(p => p.Stage == stage);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim();
            items = items.Where(p => p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || p.Key.Contains(q, StringComparison.OrdinalIgnoreCase)
                                     || p.Purpose.Contains(q, StringComparison.OrdinalIgnoreCase) || (p.RepositoryUrl ?? "").Contains(q, StringComparison.OrdinalIgnoreCase));
        }
        return new TechnologyProjectListDto(items.Select(p => ToDto(p, pending, now)).ToList(), counts,
            await _access.CanAsync(TechnologyResources.Registry, CmsActions.Create, ct),
            await _access.CanAsync(TechnologyResources.Registry, CmsActions.Update, ct),
            await _access.CanAsync(TechnologyResources.Registry, CmsActions.Delete, ct),
            await _access.CanRequestAsync(TechnologyResources.Registry, CmsActions.Update, ct));
    }

    public async Task<TechnologyProjectDto> GetAsync(string key, CancellationToken ct)
    {
        await _access.RequireAsync(TechnologyResources.Registry, CmsActions.Read, ct);
        var project = await LoadAsync(key, track: false, ct);
        return ToDto(project, await PendingAsync(project.Key, ct), DateTime.UtcNow);
    }

    public async Task<IReadOnlyList<TechnologyDecisionDto>> HistoryAsync(string key, CancellationToken ct)
    {
        await _access.RequireAsync(TechnologyResources.Registry, CmsActions.Read, ct);
        var project = await LoadAsync(key, track: false, ct);
        return await _db.TechnologyDecisions.AsNoTracking().Where(d => d.ProjectId == project.Id).OrderByDescending(d => d.CreatedAtUtc)
            .Select(d => new TechnologyDecisionDto(d.Id, d.Kind, d.FromStage, d.ToStage, d.FromClassification, d.ToClassification, d.Note,
                d.ActorEmail, d.ActorType, d.ApprovalId, d.CreatedAtUtc))
            .ToListAsync(ct);
    }

    public async Task<TechnologyProjectDto> CreateAsync(TechnologyProjectInput input, CancellationToken ct)
    {
        var userId = _access.RequireUserId();
        await _access.RequireAsync(TechnologyResources.Registry, CmsActions.Create, ct);
        var errors = new CmsValidationErrors();
        var key = (input.Key ?? string.Empty).Trim().ToLowerInvariant();
        if (!TechnologyCodes.IsKey(key)) errors.AddOnce("key", "Use 2 to 64 lowercase letters, digits, dots and dashes, starting with a letter or digit.");
        else if (await _db.TechnologyProjects.IgnoreQueryFilters().AnyAsync(p => p.Key == key, ct)) errors.AddOnce("key", "Another project already uses this identifier.");

        var project = new TechnologyProject { Key = key, CreatedById = userId, UpdatedById = userId };
        Apply(project, input, errors, isNew: true);
        if (input.Classification is { Length: > 0 } c && c != TechnologyClassifications.Evaluate)
        {
            if (c == TechnologyClassifications.ApprovedIntegration) errors.AddOnce("classification", "Approval for integration needs someone else's approval: create the project, then send it for approval.");
            else if (TechnologyClassifications.Direct.Contains(c)) project.Classification = c;
            else errors.AddOnce("classification", "Unknown classification.");
        }
        if (input.Stage is { Length: > 0 } s)
        {
            if (TechnologyStages.BeforeApproval.Contains(s)) project.Stage = s;
            else errors.AddOnce("stage", "A new project starts before the approval stage.");
        }
        if (errors.Count > 0) throw CmsException.Invalid("Check the project.", errors);

        _db.TechnologyProjects.Add(project);
        AddDecision(project, TechnologyDecisionKinds.Created, null, project.Stage, null, project.Classification, input.Note);
        CmsAudit.Add(_db, _access.Context, "technology.project.create", "technology-project", project.Id.ToString(), new { project = key }, after: Snapshot(project));
        await _db.SaveChangesAsync(ct);
        return ToDto(project, PendingSet.Empty, DateTime.UtcNow);
    }

    public async Task<TechnologyProjectDto> UpdateAsync(string key, TechnologyProjectInput input, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(TechnologyResources.Registry, CmsActions.Read, ct);
        var project = await LoadAsync(key, track: true, ct);
        await _access.RequireAsync(TechnologyResources.Registry, CmsActions.Update, ct);
        if (input.Key is not null && !string.Equals(input.Key.Trim().ToLowerInvariant(), project.Key, StringComparison.Ordinal))
            throw CmsException.Invalid("A project's identifier can't change.", new { key = "Can't change." });

        var before = Snapshot(project);
        var (oldStage, oldClass, oldLicence, oldMethod) = (project.Stage, project.Classification, project.LicenceExpression, project.Method);
        var errors = new CmsValidationErrors();
        Apply(project, input, errors, isNew: false);

        // Classification: approval for integration only comes from an approved request.
        if (input.Classification is { Length: > 0 } c && c != project.Classification)
        {
            if (c == TechnologyClassifications.ApprovedIntegration) errors.AddOnce("classification", "Send the project for approval instead: someone else must approve it for integration.");
            else if (!TechnologyClassifications.Direct.Contains(c)) errors.AddOnce("classification", "Unknown classification.");
            else
            {
                project.Classification = c;
                if (oldClass == TechnologyClassifications.ApprovedIntegration) ClearApproval(project, TechnologyStages.LicenceReview);
            }
        }

        if (input.Stage is { Length: > 0 } s && s != project.Stage)
        {
            if (!TechnologyStages.All.Contains(s)) errors.AddOnce("stage", "Unknown stage.");
            else if (s == TechnologyStages.Approval) errors.AddOnce("stage", "Send the project for approval; it waits in the approval stage until someone decides.");
            else if (TechnologyStages.AfterApproval.Contains(s) && project.Classification != TechnologyClassifications.ApprovedIntegration)
                errors.AddOnce("stage", "Integration, testing and monitoring come after the project is approved for integration.");
            else if (TechnologyStages.BeforeApproval.Contains(s) && project.Classification == TechnologyClassifications.ApprovedIntegration)
                errors.AddOnce("stage", "Moving an approved project back means withdrawing its approval: set the classification to Evaluate first.");
            else project.Stage = s;
        }
        if (errors.Count > 0) throw CmsException.Invalid("Check the project.", errors);

        // Changing the licence or the way it is used after approval voids the approval: it must be checked again.
        var reset = project.Classification == TechnologyClassifications.ApprovedIntegration &&
                    (!string.Equals(oldLicence ?? "", project.LicenceExpression ?? "", StringComparison.Ordinal) || oldMethod != project.Method);
        if (reset)
        {
            ClearApproval(project, TechnologyStages.LicenceReview);
            AddDecision(project, TechnologyDecisionKinds.ApprovalReset, oldStage, project.Stage, oldClass, project.Classification,
                "The licence or the way it is used changed after approval; it needs a new licence check and approval.");
        }
        else
        {
            if (project.Classification != oldClass) AddDecision(project, TechnologyDecisionKinds.Classification, oldStage, project.Stage, oldClass, project.Classification, input.Note);
            else if (project.Stage != oldStage) AddDecision(project, TechnologyDecisionKinds.Stage, oldStage, project.Stage, null, null, input.Note);
            else AddDecision(project, TechnologyDecisionKinds.Updated, null, null, null, null, input.Note);
        }

        project.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "technology.project.update", "technology-project", project.Id.ToString(), new { project = project.Key },
            before: before, after: Snapshot(project));
        await _db.SaveChangesAsync(ct);
        return ToDto(project, await PendingAsync(project.Key, ct), DateTime.UtcNow);
    }

    public async Task DeleteAsync(string key, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(TechnologyResources.Registry, CmsActions.Read, ct);
        var project = await LoadAsync(key, track: true, ct);
        await _access.RequireAsync(TechnologyResources.Registry, CmsActions.Delete, ct);
        if (project.Classification == TechnologyClassifications.ApprovedIntegration)
            throw CmsException.Conflict("APPROVED_PROJECT", "This project is approved for integration. Withdraw the approval (classification Evaluate or Rejected) before removing it.");
        if ((await PendingAsync(project.Key, ct)).Requests.Count > 0)
            throw CmsException.Conflict("PENDING_APPROVAL", "An approval request for this project is still open. Cancel or decide it first.");
        project.IsDeleted = true;
        project.DeletedAtUtc = DateTime.UtcNow;
        AddDecision(project, TechnologyDecisionKinds.Deleted, project.Stage, null, project.Classification, null, null);
        CmsAudit.Add(_db, _access.Context, "technology.project.delete", "technology-project", project.Id.ToString(), new { project = project.Key }, before: Snapshot(project));
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>Reads the repository's public metadata (licence, activity, latest release, published advisories) and stores it.</summary>
    public async Task<TechnologyProjectDto> InspectAsync(string key, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(TechnologyResources.Registry, CmsActions.Read, ct);
        var project = await LoadAsync(key, track: true, ct);
        await _access.RequireAsync(TechnologyResources.Registry, CmsActions.Update, ct);
        if (!_inspector.CanInspect(project.RepositoryUrl))
            throw CmsException.Invalid("Only GitHub repositories (https://github.com/owner/repo) can be inspected.", new { repositoryUrl = "Not a GitHub repository address." });

        TechnologyInspection found;
        try
        {
            found = await _inspector.InspectAsync(project.RepositoryUrl!, ct);
        }
        catch (TechnologyInspectionException ex)
        {
            throw new CmsException(502, "INSPECTION_FAILED", ex.Message);
        }

        var before = Snapshot(project);
        var now = DateTime.UtcNow;
        var oldLicence = project.LicenceExpression;
        project.Language ??= found.Language;
        project.IsArchived = found.IsArchived;
        project.LastPushAtUtc = found.LastPushAtUtc;
        project.Stars = found.Stars;
        project.LatestRelease = found.LatestRelease;
        project.LatestReleaseAtUtc = found.LatestReleaseAtUtc;
        project.AdvisoryCount = found.Advisories.Count;
        project.AdvisoriesJson = JsonSerializer.Serialize(found.Advisories.OrderByDescending(a => a.PublishedAtUtc).Take(20).ToList());
        project.MaintenanceStatus = TechnologyHealth.Maintenance(found.IsArchived, found.LastPushAtUtc, now);
        project.SecurityStatus = TechnologyHealth.Security(found.Advisories, now, found.AdvisoriesRead);
        project.InspectedAtUtc = now;

        // GitHub's licence detection fills an empty licence; a recorded licence that differs is left for a person to decide.
        string note;
        if (found.LicenceSpdx is { Length: > 0 } spdx && spdx != "NOASSERTION" && string.IsNullOrWhiteSpace(project.LicenceExpression))
        {
            project.LicenceExpression = _policy.Normalize(spdx);
            project.LicenceClass = _policy.Classify(project.LicenceExpression);
            note = $"Licence detected by GitHub: {project.LicenceExpression}.";
        }
        else if (found.LicenceSpdx is { Length: > 0 } detected && detected != "NOASSERTION" && !string.Equals(_policy.Normalize(detected), project.LicenceExpression, StringComparison.OrdinalIgnoreCase))
            note = $"GitHub detects {detected}, the registry says {project.LicenceExpression}: check which is right.";
        else note = "Repository metadata refreshed.";
        note += $" Maintenance: {project.MaintenanceStatus}; advisories: {project.AdvisoryCount} ({project.SecurityStatus.Replace('_', ' ')}).";

        if (project.Classification == TechnologyClassifications.ApprovedIntegration && !string.Equals(oldLicence ?? "", project.LicenceExpression ?? "", StringComparison.Ordinal))
            ClearApproval(project, TechnologyStages.LicenceReview);

        AddDecision(project, TechnologyDecisionKinds.Inspected, null, null, null, null, note);
        CmsAudit.Add(_db, _access.Context, "technology.project.inspect", "technology-project", project.Id.ToString(), new { project = project.Key, source = "github" },
            before: before, after: Snapshot(project));
        await _db.SaveChangesAsync(ct);
        return ToDto(project, await PendingAsync(project.Key, ct), now);
    }

    /// <summary>Sends the project for approval for integration (high impact). Someone other than the requester must approve.</summary>
    public async Task<CmsApprovalDto> SubmitAsync(string key, TechnologySubmitInput input, CancellationToken ct) =>
        await _services.GetRequiredService<CmsApprovalService>().CreateAsync(new CmsApprovalCreateRequest
        {
            Operation = ApproveOperationKey,
            Input = new JsonObject { ["project"] = key },
            Reason = input.Reason
        }, ct);

    /// <summary>Asks the owner to accept the licence terms for this use (critical impact).</summary>
    public async Task<CmsApprovalDto> RequestLicenceAcceptanceAsync(string key, TechnologySubmitInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Reason))
            throw CmsException.Invalid("Say why this licence is acceptable for DIRACO.", new CmsValidationErrors { ["reason"] = "Say why this licence is acceptable." });
        return await _services.GetRequiredService<CmsApprovalService>().CreateAsync(new CmsApprovalCreateRequest
        {
            Operation = LicenceOperationKey,
            Input = new JsonObject { ["project"] = key },
            Reason = input.Reason
        }, ct);
    }

    internal async Task<CmsApprovalPlan> PlanApproveAsync(string key, CancellationToken ct)
    {
        await _access.RequireAsync(TechnologyResources.Registry, CmsActions.Read, ct);
        if (!await _access.CanRequestAsync(TechnologyResources.Registry, CmsActions.Update, ct)) throw CmsException.Forbidden();
        var project = await LoadAsync(key, track: false, ct);
        if (project.Classification == TechnologyClassifications.ApprovedIntegration) throw CmsException.Conflict("ALREADY_APPROVED", "This project is already approved for integration.");
        if ((await PendingAsync(project.Key, ct)).Any(ApproveOperationKey))
            throw CmsException.Conflict("PENDING_APPROVAL", "This project is already waiting for approval.");
        var blockers = Blockers(project, DateTime.UtcNow);
        if (blockers.Count > 0) throw CmsException.Invalid(blockers[0], new { blockers });
        var licence = _policy.Evaluate(project.LicenceExpression, project.Method);
        return new CmsApprovalPlan(TechnologyResources.Registry, CmsActions.Publish, $"Approve {project.Name} for integration",
            $"Used as a {project.Method}{(project.IntegrationLocation is { Length: > 0 } where ? $" in {where}" : "")}. Licence {licence.Expression} ({licence.ClassLabel}): {licence.Outcome}. " +
            $"Maintenance {project.MaintenanceStatus}, advisories {project.SecurityStatus.Replace('_', ' ')}.",
            new { classification = project.Classification, stage = project.Stage },
            new { classification = TechnologyClassifications.ApprovedIntegration, stage = TechnologyStages.Integration, project = project.Key, licence = licence.Expression, method = project.Method });
    }

    /// <summary>Runs only inside an approved <c>technology.approve</c> request, as the approver.</summary>
    internal async Task<object> ApproveAsync(string key, CmsApprovalRequest request, CancellationToken ct)
    {
        if (!_access.ApprovalCovers(TechnologyResources.Registry, CmsActions.Publish))
            throw CmsException.Forbidden("Approval for integration only happens through an approved request.");
        await _access.RequireAsync(TechnologyResources.Registry, CmsActions.Publish, ct);
        var project = await LoadAsync(key, track: true, ct);
        var blockers = Blockers(project, DateTime.UtcNow);
        if (blockers.Count > 0) throw CmsException.Invalid(blockers[0], new { blockers });
        var (oldStage, oldClass) = (project.Stage, project.Classification);
        var before = Snapshot(project);
        project.Classification = TechnologyClassifications.ApprovedIntegration;
        project.Stage = TechnologyStages.Integration;
        project.ApprovedById = request.DecidedById ?? _access.Context.UserId;
        project.ApprovedByEmail = request.DecidedByEmail ?? _access.Context.Email;
        project.ApprovedAtUtc = DateTime.UtcNow;
        project.ApprovalId = request.Id;
        project.UpdatedById = _access.Context.UserId;
        AddDecision(project, TechnologyDecisionKinds.Approved, oldStage, project.Stage, oldClass, project.Classification, request.DecisionNote ?? request.Reason, request.Id);
        CmsAudit.Add(_db, _access.Context, "technology.project.approve", "technology-project", project.Id.ToString(), new { project = project.Key, approval = request.Id },
            before: before, after: Snapshot(project));
        Events.PlatformEvents.Stage(_db, "technology.project.approved", 1,
            new { projectKey = project.Key, name = project.Name, approvalRequestId = request.Id }, _access.Context,
            correlationId: $"approval:{request.Id}", idempotencyKey: $"technology-approval:{request.Id}");
        await _db.SaveChangesAsync(ct);
        return new { project = project.Key, classification = project.Classification, stage = project.Stage };
    }

    internal async Task<CmsApprovalPlan> PlanLicenceAsync(string key, CancellationToken ct)
    {
        await _access.RequireAsync(TechnologyResources.Registry, CmsActions.Read, ct);
        if (!await _access.CanRequestAsync(TechnologyResources.Registry, CmsActions.Update, ct)) throw CmsException.Forbidden();
        var project = await LoadAsync(key, track: false, ct);
        var licence = _policy.Evaluate(project.LicenceExpression, project.Method);
        if (licence.Outcome == LicenceOutcomes.Forbidden) throw CmsException.Invalid(licence.Reason);
        if (licence.Outcome != LicenceOutcomes.Owner) throw CmsException.Invalid("This licence doesn't need the owner's acceptance for this use.");
        if (LicenceAccepted(project)) throw CmsException.Conflict("ALREADY_ACCEPTED", "The owner already accepted this licence for this use.");
        if ((await PendingAsync(project.Key, ct)).Any(LicenceOperationKey))
            throw CmsException.Conflict("PENDING_APPROVAL", "The licence acceptance is already waiting for a decision.");
        return new CmsApprovalPlan(TechnologyResources.Registry, CmsActions.Manage, $"Accept the {licence.Expression} licence of {project.Name}",
            $"{licence.ClassLabel} licence used as a {project.Method}. Accepting it is a licensing commitment for DIRACO: {licence.Reason}" +
            (project.LicenceNotes is { Length: > 0 } n ? $" Notes: {n}" : ""),
            null, new { project = project.Key, licence = licence.Expression, method = project.Method });
    }

    /// <summary>Runs only inside an approved <c>technology.licence.accept</c> request, as the approver.</summary>
    internal async Task<object> AcceptLicenceAsync(string key, CmsApprovalRequest request, CancellationToken ct)
    {
        if (!_access.ApprovalCovers(TechnologyResources.Registry, CmsActions.Manage))
            throw CmsException.Forbidden("A licence is only accepted through an approved request.");
        await _access.RequireAsync(TechnologyResources.Registry, CmsActions.Manage, ct);
        var project = await LoadAsync(key, track: true, ct);
        var planned = JsonNode.Parse(request.AfterJson ?? "{}");
        var expected = planned?["licence"]?.GetValue<string>();
        var licence = _policy.Evaluate(project.LicenceExpression, project.Method);
        if (!string.Equals(expected, licence.Expression, StringComparison.Ordinal) || planned?["method"]?.GetValue<string>() != project.Method)
            throw CmsException.Conflict("LICENCE_CHANGED", "The licence or its use changed since the request was made. Ask again.");
        var before = Snapshot(project);
        project.LicenceAcceptedExpression = licence.Expression;
        project.LicenceAcceptedMethod = project.Method;
        project.LicenceAcceptedById = request.DecidedById ?? _access.Context.UserId;
        project.LicenceAcceptedByEmail = request.DecidedByEmail ?? _access.Context.Email;
        project.LicenceAcceptedAtUtc = DateTime.UtcNow;
        project.LicenceAcceptanceApprovalId = request.Id;
        project.UpdatedById = _access.Context.UserId;
        AddDecision(project, TechnologyDecisionKinds.LicenceAccepted, null, null, null, null,
            $"{licence.Expression} accepted for use as a {project.Method}." + (request.Reason is { Length: > 0 } r ? $" {r}" : ""), request.Id);
        CmsAudit.Add(_db, _access.Context, "technology.licence.accept", "technology-project", project.Id.ToString(),
            new { project = project.Key, licence = licence.Expression, method = project.Method, approval = request.Id }, before: before, after: Snapshot(project));
        await _db.SaveChangesAsync(ct);
        return new { project = project.Key, licence = licence.Expression, method = project.Method };
    }

    // ------------------------------------------------------------ rules

    private bool LicenceAccepted(TechnologyProject p) =>
        p.LicenceAcceptedExpression is not null &&
        string.Equals(p.LicenceAcceptedExpression, _policy.Evaluate(p.LicenceExpression, p.Method).Expression, StringComparison.Ordinal) &&
        p.LicenceAcceptedMethod == p.Method;

    /// <summary>What stops the project from being approved for integration now; empty when it can be sent.</summary>
    public IReadOnlyList<string> Blockers(TechnologyProject p, DateTime now)
    {
        var list = new List<string>();
        if (p.Classification == TechnologyClassifications.ApprovedIntegration) return list;
        if (p.Method == TechnologyMethods.Reference)
            list.Add("Reference projects aren't integrated. Classify it as approved as a reference, or choose how it would be used.");
        if (p.Stage != TechnologyStages.TechnicalProposal)
            list.Add("Finish the licence, security and compatibility reviews and move it to Technical proposal first.");
        var licence = _policy.Evaluate(p.LicenceExpression, p.Method);
        if (licence.Outcome == LicenceOutcomes.Forbidden) list.Add(licence.Reason);
        else if (licence.Outcome == LicenceOutcomes.Owner && !LicenceAccepted(p)) list.Add($"{licence.Reason} Ask for the owner's licence acceptance.");
        else if (licence.Outcome == LicenceOutcomes.Review && string.IsNullOrWhiteSpace(p.LicenceNotes)) list.Add($"{licence.Reason} Write the result of that check in the licence notes.");
        if (p.IsArchived) list.Add("The repository is archived: nobody maintains it any more.");
        if (GitHubRepositoryAddress.TryParse(p.RepositoryUrl, out _, out _))
        {
            if (p.InspectedAtUtc is null || (now - p.InspectedAtUtc.Value).TotalDays > InspectionValidDays)
                list.Add($"Inspect the repository (licence, activity, advisories); the last inspection must be less than {InspectionValidDays} days old.");
            else if (p.SecurityStatus == "unknown" && string.IsNullOrWhiteSpace(p.DecisionNotes))
                list.Add("The repository's security advisories couldn't be read: write the security review in the decision notes.");
            else if (p.SecurityStatus == "recent_high" && string.IsNullOrWhiteSpace(p.DecisionNotes))
                list.Add("The repository had a high or critical advisory in the last 12 months: say in the decision notes why the version used is safe.");
        }
        else if (string.IsNullOrWhiteSpace(p.DecisionNotes))
            list.Add("This repository can't be inspected automatically: write the security review in the decision notes.");
        return list;
    }

    private void ClearApproval(TechnologyProject p, string stage)
    {
        p.Classification = TechnologyClassifications.Evaluate;
        p.Stage = stage;
        p.ApprovedById = null;
        p.ApprovedByEmail = null;
        p.ApprovedAtUtc = null;
        p.ApprovalId = null;
    }

    private void Apply(TechnologyProject p, TechnologyProjectInput input, CmsValidationErrors errors, bool isNew)
    {
        if (isNew || input.Name is not null) p.Name = LegalCodes.Text(input.Name, 2, 120, errors, "name", true) ?? p.Name;
        if (isNew || input.Purpose is not null) p.Purpose = LegalCodes.Text(input.Purpose, 3, 1000, errors, "purpose", true) ?? p.Purpose;
        if (isNew || input.RepositoryUrl is not null)
        {
            var url = (input.RepositoryUrl ?? "").Trim();
            if (url.Length == 0) p.RepositoryUrl = null;
            else if (GitHubRepositoryAddress.TryParse(url, out var owner, out var repo)) p.RepositoryUrl = GitHubRepositoryAddress.Canonical(owner, repo);
            else if (url.Length <= 300 && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(uri.UserInfo))
                p.RepositoryUrl = uri.ToString();
            else errors.AddOnce("repositoryUrl", "Use an https address, for example https://github.com/owner/repo.");
        }
        if (input.Category is not null)
        {
            if (TechnologyCategories.All.Contains(input.Category)) p.Category = input.Category;
            else errors.AddOnce("category", "Unknown category.");
        }
        if (input.Method is not null)
        {
            if (TechnologyMethods.IsValid(input.Method)) p.Method = input.Method;
            else errors.AddOnce("method", "Choose library, service, tool or reference.");
        }
        if (isNew || input.LicenceExpression is not null)
        {
            var expr = (input.LicenceExpression ?? "").Trim();
            if (expr.Length > 200) errors.AddOnce("licenceExpression", "Use at most 200 characters.");
            else
            {
                p.LicenceExpression = expr.Length == 0 ? null : _policy.Normalize(expr);
                p.LicenceClass = _policy.Classify(p.LicenceExpression);
            }
        }
        if (input.Language is not null) p.Language = LegalCodes.Text(input.Language, 1, 40, errors, "language", false);
        if (input.IntegrationLocation is not null) p.IntegrationLocation = LegalCodes.Text(input.IntegrationLocation, 1, 300, errors, "integrationLocation", false);
        if (input.LicenceNotes is not null) p.LicenceNotes = LegalCodes.Text(input.LicenceNotes, 1, 1000, errors, "licenceNotes", false);
        if (input.Version is not null) p.Version = LegalCodes.Text(input.Version, 1, 64, errors, "version", false);
        if (input.Dependencies is not null) p.Dependencies = LegalCodes.Text(input.Dependencies, 1, 1000, errors, "dependencies", false);
        if (input.UpgradePolicy is not null) p.UpgradePolicy = LegalCodes.Text(input.UpgradePolicy, 1, 500, errors, "upgradePolicy", false);
        if (input.Owner is not null) p.Owner = LegalCodes.Text(input.Owner, 1, 120, errors, "owner", false);
        if (input.DecisionNotes is not null) p.DecisionNotes = LegalCodes.Text(input.DecisionNotes, 1, 2000, errors, "decisionNotes", false);
        if (input.Note is { Length: > 1000 }) errors.AddOnce("note", "Use at most 1000 characters.");
    }

    private void AddDecision(TechnologyProject p, string kind, string? fromStage, string? toStage, string? fromClass, string? toClass, string? note, Guid? approvalId = null) =>
        _db.TechnologyDecisions.Add(new TechnologyDecision
        {
            ProjectId = p.Id, Kind = kind, FromStage = fromStage, ToStage = toStage, FromClassification = fromClass, ToClassification = toClass,
            Note = string.IsNullOrWhiteSpace(note) ? null : CmsText.Truncate(note.Trim(), 1000),
            ActorId = _access.Context.UserId, ActorEmail = _access.Context.Email, ActorType = _access.Context.ActorType, ApprovalId = approvalId
        });

    private async Task<TechnologyProject> LoadAsync(string key, bool track, CancellationToken ct)
    {
        var query = track ? _db.TechnologyProjects : _db.TechnologyProjects.AsNoTracking();
        return await query.FirstOrDefaultAsync(p => p.Key == key, ct) ?? throw CmsException.NotFound("The project");
    }

    private sealed record PendingSet(IReadOnlyList<CmsApprovalRequest> Requests, IReadOnlyDictionary<Guid, int> Votes)
    {
        public static readonly PendingSet Empty = new(Array.Empty<CmsApprovalRequest>(), new Dictionary<Guid, int>());
        public bool Any(string operation) => Requests.Any(r => r.Operation == operation);
    }

    private async Task<PendingSet> PendingAsync(string? key, CancellationToken ct)
    {
        // Few requests are ever pending for these two operations; the input is jsonb on PostgreSQL, so it is matched here.
        var requests = (await _db.CmsApprovalRequests.AsNoTracking()
                .Where(a => a.Status == CmsApprovalStatuses.Pending && (a.Operation == ApproveOperationKey || a.Operation == LicenceOperationKey))
                .ToListAsync(ct))
            .Where(a => key is null || ProjectOf(a) == key).ToList();
        if (requests.Count == 0) return PendingSet.Empty;
        var ids = requests.Select(r => r.Id).ToList();
        var votes = await _db.CmsApprovalVotes.AsNoTracking().Where(v => ids.Contains(v.ApprovalId) && v.Decision == "approve")
            .GroupBy(v => v.ApprovalId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        return new PendingSet(requests, votes.ToDictionary(v => v.Key, v => v.Count));
    }

    /// <summary>The project key a request of these operations is about.</summary>
    private static string? ProjectOf(CmsApprovalRequest request)
    {
        try
        {
            return JsonNode.Parse(request.InputJson) is JsonObject o && o["project"] is JsonValue v && v.TryGetValue<string>(out var k) ? k : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private TechnologyProjectDto ToDto(TechnologyProject p, PendingSet pending, DateTime now)
    {
        var licence = _policy.Evaluate(p.LicenceExpression, p.Method);
        var accepted = LicenceAccepted(p);
        var advisories = string.IsNullOrEmpty(p.AdvisoriesJson)
            ? new List<TechnologyAdvisoryDto>()
            : JsonSerializer.Deserialize<List<TechnologyAdvisoryDto>>(p.AdvisoriesJson) ?? new List<TechnologyAdvisoryDto>();
        var mine = pending.Requests.Where(a => ProjectOf(a) == p.Key)
            .Select(a => new TechnologyPendingApprovalDto(a.Id, a.Operation, a.Title, pending.Votes.TryGetValue(a.Id, out var n) ? n : 0, a.RequiredApprovals, a.RequestedByEmail)).ToList();
        var stage = mine.Any(a => a.Operation == ApproveOperationKey) ? TechnologyStages.Approval : p.Stage;
        return new TechnologyProjectDto(p.Id, p.Key, p.Name, p.RepositoryUrl, p.Language, p.Category, p.Purpose, p.IntegrationLocation,
            p.Method, p.Classification, stage,
            new TechnologyLicenceDto(p.LicenceExpression, licence.LicenceClass, licence.ClassLabel, licence.Method, licence.Outcome, licence.Reason,
                accepted, accepted ? p.LicenceAcceptedByEmail : null, accepted ? p.LicenceAcceptedAtUtc : null),
            p.LicenceNotes, p.Version, p.LatestRelease, p.LatestReleaseAtUtc, p.LastPushAtUtc, p.IsArchived, p.Stars,
            p.MaintenanceStatus, p.SecurityStatus, p.AdvisoryCount, advisories, p.InspectedAtUtc,
            p.Dependencies, p.UpgradePolicy, p.Owner, p.DecisionNotes, p.ApprovedByEmail, p.ApprovedAtUtc, mine,
            Blockers(p, now), _inspector.CanInspect(p.RepositoryUrl), p.CreatedAtUtc, p.UpdatedAtUtc);
    }

    private static object Snapshot(TechnologyProject p) => new
    {
        p.Key, p.Name, p.RepositoryUrl, p.Category, p.Method, p.Classification, p.Stage, p.LicenceExpression, p.LicenceClass, p.LicenceNotes,
        p.Version, p.MaintenanceStatus, p.SecurityStatus, p.AdvisoryCount, p.Owner, p.LicenceAcceptedExpression, p.LicenceAcceptedMethod, p.ApprovedByEmail
    };
}

public static partial class TechnologyCodes
{
    [System.Text.RegularExpressions.GeneratedRegex("^[a-z0-9][a-z0-9.-]{1,63}$")]
    private static partial System.Text.RegularExpressions.Regex KeyPattern();
    public static bool IsKey(string key) => KeyPattern().IsMatch(key) && !key.Contains("..");
}

// ---------------------------------------------------------------- SBOM

/// <summary>Imports CycloneDX SBOMs and checks every component's licence against the policy. Snapshots are never edited.</summary>
public sealed class SbomService
{
    public const int MaxBytes = 15 * 1024 * 1024;
    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;
    private readonly TechnologyLicencePolicy _policy = TechnologyLicencePolicy.Default;

    public SbomService(IApplicationDbContext db, CmsAccessService access)
    {
        _db = db;
        _access = access;
    }

    public async Task<SbomSnapshotDto> ImportAsync(Stream body, string? name, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(TechnologyResources.Sbom, CmsActions.Create, ct);
        CycloneDxDocument bom;
        try
        {
            using var limited = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = await body.ReadAsync(buffer, ct)) > 0)
            {
                if (limited.Length + read > MaxBytes) throw CmsException.Invalid($"The SBOM is larger than {MaxBytes / 1024 / 1024} MB.");
                limited.Write(buffer, 0, read);
            }
            limited.Position = 0;
            using var doc = await JsonDocument.ParseAsync(limited, new JsonDocumentOptions { MaxDepth = 64 }, ct);
            bom = CycloneDxReader.Read(doc);
        }
        catch (JsonException)
        {
            throw CmsException.Invalid("The file is not valid JSON.");
        }
        catch (FormatException ex)
        {
            throw CmsException.Invalid(ex.Message);
        }
        if (bom.Components.Count == 0) throw CmsException.Invalid("The SBOM lists no components.");

        var label = (name ?? bom.Name ?? "SBOM").Trim();
        var snapshot = new SbomSnapshot
        {
            Name = CmsText.Truncate(label.Length == 0 ? "SBOM" : label, 120), SpecVersion = bom.SpecVersion, GeneratedAtUtc = bom.Timestamp,
            Commit = bom.Commit is { Length: > 0 } c && c.Length <= 64 && c.All(char.IsAsciiHexDigit) ? c : null,
            Branch = bom.Branch is { Length: > 0 and <= 200 } b ? b : null,
            ImportedById = _access.Context.UserId, ImportedByEmail = _access.Context.Email
        };
        foreach (var component in bom.Components)
        {
            var evaluation = _policy.Evaluate(component.LicenceExpression, component.Method);
            _db.SbomComponents.Add(new SbomComponent
            {
                SnapshotId = snapshot.Id, Ecosystem = component.Ecosystem, Name = component.Name, Version = component.Version, Purl = component.Purl,
                LicenceExpression = component.LicenceExpression is null ? null : CmsText.Truncate(evaluation.Expression, 500),
                LicenceClass = evaluation.LicenceClass, Method = component.Method, Outcome = evaluation.Outcome
            });
            switch (evaluation.Outcome)
            {
                case LicenceOutcomes.Allowed: snapshot.AllowedCount++; break;
                case LicenceOutcomes.Review: snapshot.ReviewCount++; break;
                case LicenceOutcomes.Owner: snapshot.OwnerCount++; break;
                default: snapshot.ForbiddenCount++; break;
            }
        }
        snapshot.ComponentCount = bom.Components.Count;
        _db.SbomSnapshots.Add(snapshot);
        CmsAudit.Add(_db, _access.Context, "technology.sbom.import", "sbom", snapshot.Id.ToString(),
            new { snapshot.Name, snapshot.Commit, snapshot.ComponentCount, snapshot.ForbiddenCount, snapshot.OwnerCount, snapshot.ReviewCount });
        await _db.SaveChangesAsync(ct);
        return ToDto(snapshot);
    }

    public async Task<IReadOnlyList<SbomSnapshotDto>> ListAsync(CancellationToken ct)
    {
        await _access.RequireAsync(TechnologyResources.Sbom, CmsActions.Read, ct);
        var list = await _db.SbomSnapshots.AsNoTracking().OrderByDescending(s => s.CreatedAtUtc).Take(50).ToListAsync(ct);
        return list.Select(ToDto).ToList();
    }

    public async Task<SbomSnapshotDetailDto> GetAsync(Guid id, string? outcome, string? ecosystem, string? query, int page, int pageSize, CancellationToken ct)
    {
        await _access.RequireAsync(TechnologyResources.Sbom, CmsActions.Read, ct);
        var snapshot = await _db.SbomSnapshots.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw CmsException.NotFound("The SBOM");
        var components = _db.SbomComponents.AsNoTracking().Where(c => c.SnapshotId == id);
        var byEcosystem = await components.GroupBy(c => c.Ecosystem).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        if (!string.IsNullOrWhiteSpace(outcome)) components = components.Where(c => c.Outcome == outcome);
        if (!string.IsNullOrWhiteSpace(ecosystem)) components = components.Where(c => c.Ecosystem == ecosystem);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim().ToLowerInvariant();
            components = components.Where(c => c.Name.ToLower().Contains(q) || (c.LicenceExpression != null && c.LicenceExpression.ToLower().Contains(q)));
        }
        var total = await components.CountAsync(ct);
        pageSize = Math.Clamp(pageSize <= 0 ? 100 : pageSize, 1, 500);
        page = Math.Max(1, page);
        var rows = await components
            .OrderByDescending(c => c.Outcome == LicenceOutcomes.Forbidden).ThenByDescending(c => c.Outcome == LicenceOutcomes.Owner)
            .ThenByDescending(c => c.Outcome == LicenceOutcomes.Review).ThenBy(c => c.Ecosystem).ThenBy(c => c.Name)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(c => new SbomComponentDto(c.Ecosystem, c.Name, c.Version, c.Purl, c.LicenceExpression, c.LicenceClass, c.Method, c.Outcome))
            .ToListAsync(ct);
        return new SbomSnapshotDetailDto(ToDto(snapshot), rows, total, byEcosystem.ToDictionary(x => x.Key, x => x.Count));
    }

    private static SbomSnapshotDto ToDto(SbomSnapshot s) => new(s.Id, s.Name, s.Commit, s.Branch, s.SpecVersion, s.GeneratedAtUtc, s.ComponentCount,
        s.AllowedCount, s.ReviewCount, s.OwnerCount, s.ForbiddenCount, s.ImportedByEmail, s.CreatedAtUtc);
}

// ---------------------------------------------------------------- module and approval operations

/// <summary>Technology registry and software bills of materials (open-source brief §13–14).</summary>
public sealed class TechnologyPlatformModule : ICmsModule
{
    public const string ModuleKey = "technology";

    public CmsModuleDefinition Definition { get; } = new()
    {
        Key = ModuleKey,
        Name = "Technology registry and SBOM",
        Description = "Open-source projects with licence policy, repository health and an integration lifecycle that needs approval, plus the software bill of materials of every build.",
        Version = "1.0.0",
        CanDisable = false,
        Dependencies = new Dictionary<string, string> { ["core"] = "1.0.0", ["security"] = "1.0.0" },
        Resources = new[]
        {
            new CmsResourceDefinition
            {
                Key = TechnologyResources.Registry, Label = "Technology registry", Group = "Developers",
                Actions = new[] { CmsActions.Read, CmsActions.Create, CmsActions.Update, CmsActions.Delete, CmsActions.Publish, CmsActions.Manage }
            },
            new CmsResourceDefinition
            {
                Key = TechnologyResources.Sbom, Label = "Software bills of materials", Group = "Developers",
                Actions = new[] { CmsActions.Read, CmsActions.Create }
            }
        },
        Navigation = new[]
        {
            new CmsNavItem
            {
                Label = "Technology registry", Path = "/technology", Icon = "package", Group = "developers",
                Resource = TechnologyResources.Registry, Action = CmsActions.Read,
                Keywords = "open source github licence license sbom dependencies supply chain agpl mit apache"
            }
        }
    };
}

/// <summary>Approves a project for integration, once someone else approved the request.</summary>
public sealed class TechnologyApproveApprovalOperation : ICmsApprovalOperation
{
    public string Key => TechnologyRegistryService.ApproveOperationKey;
    public string Label => "Approve an open-source project for integration";
    public string Impact => CmsImpact.High;
    public bool RunsAsApprover => true;

    public Task<CmsApprovalPlan> PrepareAsync(IServiceProvider services, JsonObject input, CancellationToken ct) =>
        services.GetRequiredService<TechnologyRegistryService>().PlanApproveAsync(CmsApprovalOperations.RequiredString(input, "project", 64), ct);

    public async Task<object?> ExecuteAsync(IServiceProvider services, CmsApprovalRequest request, JsonObject input, CancellationToken ct) =>
        await services.GetRequiredService<TechnologyRegistryService>().ApproveAsync(CmsApprovalOperations.RequiredString(input, "project", 64), request, ct);
}

/// <summary>Accepts a copyleft, source-available or commercial licence for one use. A licensing commitment, so critical.</summary>
public sealed class TechnologyLicenceApprovalOperation : ICmsApprovalOperation
{
    public string Key => TechnologyRegistryService.LicenceOperationKey;
    public string Label => "Accept the licence terms of an open-source project";
    public string Impact => CmsImpact.Critical;
    public bool RunsAsApprover => true;

    public Task<CmsApprovalPlan> PrepareAsync(IServiceProvider services, JsonObject input, CancellationToken ct) =>
        services.GetRequiredService<TechnologyRegistryService>().PlanLicenceAsync(CmsApprovalOperations.RequiredString(input, "project", 64), ct);

    public async Task<object?> ExecuteAsync(IServiceProvider services, CmsApprovalRequest request, JsonObject input, CancellationToken ct) =>
        await services.GetRequiredService<TechnologyRegistryService>().AcceptLicenceAsync(CmsApprovalOperations.RequiredString(input, "project", 64), request, ct);
}
