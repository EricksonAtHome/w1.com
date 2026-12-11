using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Products;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Legal;

/// <summary>
/// The launch checklist of a product: what must be true before it can go live. Shared by the status change (which
/// refuses while an item fails) and the admin (which shows the list).
/// </summary>
public static class ProductLaunchRules
{
    public static bool IsSatisfied(RegulatoryRequirement r, DateTime now) =>
        r.Status == RegulatoryStatuses.NotApplicable ||
        (r.Status == RegulatoryStatuses.Approved && !IsExpired(r, now));

    public static bool IsExpired(RegulatoryRequirement r, DateTime now) =>
        r.Status == RegulatoryStatuses.Approved && r.ValidUntilUtc is { } until && until <= now;

    public static ProductReadinessDto Evaluate(Product product, LegalEntity? entity, IReadOnlyCollection<RegulatoryRequirement> requirements,
        IReadOnlyCollection<string> regulatedModules, DateTime now)
    {
        var items = new List<ProductReadinessItemDto>();

        var domainBlocker = ProductService.BlockedBecause(product, ProductStatuses.Active);
        var primary = product.Domains.FirstOrDefault(d => d.IsPrimary && d.Status == ProductDomainStatuses.Active);
        items.Add(new ProductReadinessItemDto("domain", "Active primary domain", domainBlocker is null,
            domainBlocker ?? (primary is null ? null : ProductHost.Display(primary.Host))));

        string? entityDetail;
        var entityOk = false;
        if (product.LegalEntityId is null || entity is null) entityDetail = "Choose the legal entity that operates the product.";
        else if (entity.Status != LegalEntityStatuses.Active) entityDetail = $"{entity.Name} is inactive. Choose an active legal entity.";
        else { entityOk = true; entityDetail = $"{entity.Name} ({entity.CountryCode})"; }
        items.Add(new ProductReadinessItemDto("legalEntity", "Operating legal entity", entityOk, entityDetail));

        var launch = requirements.Where(r => r.IsRequiredForLaunch).ToList();
        var missing = launch.Where(r => !IsSatisfied(r, now)).OrderBy(r => r.Jurisdiction).ThenBy(r => r.Title).ToList();
        string? registerDetail;
        if (launch.Count == 0) registerDetail = "No launch requirements recorded.";
        else if (missing.Count == 0) registerDetail = $"All {launch.Count} launch requirement(s) approved.";
        else
        {
            var names = string.Join("; ", missing.Take(3).Select(r => $"{r.Jurisdiction}: {r.Title}" + (IsExpired(r, now) ? " (approval expired)" : "")));
            registerDetail = $"{missing.Count} of {launch.Count} launch requirement(s) not approved yet: {names}" + (missing.Count > 3 ? "; …" : ".");
        }
        items.Add(new ProductReadinessItemDto("register", "Regulatory register", missing.Count == 0, registerDetail));

        if (regulatedModules.Count > 0)
        {
            var reviewed = requirements.Any(r => r.Category == RegulatoryCategories.LegalReview && r.Status == RegulatoryStatuses.Approved && !IsExpired(r, now));
            items.Add(new ProductReadinessItemDto("legalReview", "Legal review of regulated modules", reviewed,
                reviewed
                    ? "Approved."
                    : $"{string.Join(", ", regulatedModules)} offer(s) a regulated service. Record a legal review in the register and have it approved."));
        }

        return new ProductReadinessDto(items.All(i => i.Ok), items);
    }

    public static string? FirstBlocker(ProductReadinessDto readiness) => readiness.Items.FirstOrDefault(i => !i.Ok)?.Detail;
}

// ---------------------------------------------------------------- Legal entities

/// <summary>Legal entities of the group. Checked by the permission engine on <c>legal-entities</c>; every change is audited.</summary>
public sealed class LegalEntityService
{
    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;

    public LegalEntityService(IApplicationDbContext db, CmsAccessService access)
    {
        _db = db;
        _access = access;
    }

    public async Task<LegalEntityListDto> ListAsync(CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(LegalResources.Entities, CmsActions.Read, ct);
        var entities = await _db.LegalEntities.AsNoTracking().OrderBy(e => e.Name).ToListAsync(ct);
        var items = new List<LegalEntityDto>();
        foreach (var e in entities) items.Add(await ToDtoAsync(e, ct));
        return new LegalEntityListDto(items, await _access.CanAsync(LegalResources.Entities, CmsActions.Create, ct));
    }

    public async Task<LegalEntityDto> GetAsync(string key, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(LegalResources.Entities, CmsActions.Read, ct);
        var entity = await _db.LegalEntities.AsNoTracking().FirstOrDefaultAsync(e => e.Key == key, ct) ?? throw CmsException.NotFound("The legal entity");
        return await ToDtoAsync(entity, ct);
    }

    public async Task<LegalEntityDto> CreateAsync(LegalEntityInput input, CancellationToken ct)
    {
        var userId = _access.RequireUserId();
        await _access.RequireAsync(LegalResources.Entities, CmsActions.Create, ct);
        var errors = new CmsValidationErrors();
        var key = (input.Key ?? string.Empty).Trim().ToLowerInvariant();
        if (!LegalCodes.IsKey(key)) errors.AddOnce("key", "Use 3 to 32 lowercase letters, digits and dashes, starting with a letter.");
        else if (await _db.LegalEntities.IgnoreQueryFilters().AnyAsync(e => e.Key == key, ct)) errors.AddOnce("key", "Another legal entity already uses this identifier.");

        var entity = new LegalEntity { Key = key, Status = LegalEntityStatuses.Active, CreatedById = userId, UpdatedById = userId };
        await ApplyAsync(entity, input, errors, isNew: true, ct);
        if (errors.Count > 0) throw CmsException.Invalid("Check the legal entity.", errors);

        _db.LegalEntities.Add(entity);
        CmsAudit.Add(_db, _access.Context, "legal.entity.create", "legal-entity", entity.Id.ToString(), new { entity = key }, after: Snapshot(entity));
        await _db.SaveChangesAsync(ct);
        return await ToDtoAsync(entity, ct);
    }

    public async Task<LegalEntityDto> UpdateAsync(string key, LegalEntityInput input, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(LegalResources.Entities, CmsActions.Read, ct);
        var entity = await _db.LegalEntities.FirstOrDefaultAsync(e => e.Key == key, ct) ?? throw CmsException.NotFound("The legal entity");
        await _access.RequireAsync(LegalResources.Entities, CmsActions.Update, ct);
        if (input.Key is not null && !string.Equals(input.Key.Trim().ToLowerInvariant(), entity.Key, StringComparison.Ordinal))
            throw CmsException.Invalid("A legal entity's identifier can't change.", new { key = "Can't change." });

        var before = Snapshot(entity);
        var errors = new CmsValidationErrors();
        await ApplyAsync(entity, input, errors, isNew: false, ct);
        if (errors.Count > 0) throw CmsException.Invalid("Check the legal entity.", errors);

        entity.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "legal.entity.update", "legal-entity", entity.Id.ToString(), new { entity = entity.Key },
            before: before, after: Snapshot(entity));
        await _db.SaveChangesAsync(ct);
        return await ToDtoAsync(entity, ct);
    }

    private async Task ApplyAsync(LegalEntity entity, LegalEntityInput input, CmsValidationErrors errors, bool isNew, CancellationToken ct)
    {
        if (isNew || input.Name is not null) entity.Name = LegalCodes.Text(input.Name, 2, 80, errors, "name", true) ?? entity.Name;
        if (isNew || input.LegalName is not null) entity.LegalName = LegalCodes.Text(input.LegalName, 2, 200, errors, "legalName", true) ?? entity.LegalName;
        if (isNew || input.CountryCode is not null) entity.CountryCode = LegalCodes.Country(input.CountryCode, errors, "countryCode") ?? entity.CountryCode;
        if (input.RegistrationNumber is not null) entity.RegistrationNumber = LegalCodes.Text(input.RegistrationNumber, 0, 64, errors, "registrationNumber", false);
        if (input.TaxNumber is not null) entity.TaxNumber = LegalCodes.Text(input.TaxNumber, 0, 64, errors, "taxNumber", false);
        if (input.Address is not null) entity.Address = LegalCodes.Text(input.Address, 0, 500, errors, "address", false);
        if (isNew || input.TimeZone is not null) entity.TimeZone = LegalCodes.TimeZone(input.TimeZone ?? "UTC", errors, "timeZone") ?? entity.TimeZone;

        if (isNew || input.FiscalYearStartMonth is not null)
        {
            var month = input.FiscalYearStartMonth ?? 1;
            if (month is < 1 or > 12) errors.AddOnce("fiscalYearStartMonth", "Choose a month from 1 to 12.");
            else if (!isNew && month != entity.FiscalYearStartMonth && await HasJournalAsync(entity.Id, ct))
                errors.AddOnce("fiscalYearStartMonth", "The fiscal year can't change once the ledger has entries.");
            else entity.FiscalYearStartMonth = month;
        }

        if (isNew || input.FunctionalCurrency is not null)
        {
            var code = (input.FunctionalCurrency ?? string.Empty).Trim().ToUpperInvariant();
            if (!await _db.LedgerCurrencies.AnyAsync(c => c.Code == code && c.IsActive, ct))
                errors.AddOnce("functionalCurrency", "Choose an active currency from the ledger's currency list.");
            else if (!isNew && code != entity.FunctionalCurrency && await HasJournalAsync(entity.Id, ct))
                errors.AddOnce("functionalCurrency", "The currency can't change once the ledger has entries.");
            else entity.FunctionalCurrency = code;
        }

        if (input.Status is not null)
        {
            var status = input.Status.Trim().ToLowerInvariant();
            if (!LegalEntityStatuses.All.Contains(status)) errors.AddOnce("status", "Choose active or inactive.");
            else if (status == LegalEntityStatuses.Inactive && entity.Status != status &&
                     await _db.Products.AnyAsync(p => p.LegalEntityId == entity.Id &&
                         (p.Status == ProductStatuses.Active || p.Status == ProductStatuses.Maintenance), ct))
                errors.AddOnce("status", "Live products are operated by this entity. Move them to another entity or retire them first.");
            else entity.Status = status;
        }
    }

    private Task<bool> HasJournalAsync(Guid entityId, CancellationToken ct) => _db.LedgerJournalEntries.AnyAsync(e => e.LegalEntityId == entityId, ct);

    private async Task<LegalEntityDto> ToDtoAsync(LegalEntity e, CancellationToken ct)
    {
        var products = new List<LegalEntityProductDto>();
        foreach (var p in await _db.Products.AsNoTracking().Where(p => p.LegalEntityId == e.Id).OrderBy(p => p.Name)
                     .Select(p => new { p.Key, p.Name, p.Status }).ToListAsync(ct))
            if (await _access.CanRequestAsync(ProductResources.Product(p.Key), CmsActions.Read, ct))
                products.Add(new LegalEntityProductDto(p.Key, p.Name, p.Status));
        return new LegalEntityDto(e.Id, e.Key, e.Name, e.LegalName, e.CountryCode, e.RegistrationNumber, e.TaxNumber, e.Address,
            e.FunctionalCurrency, e.FiscalYearStartMonth, e.TimeZone, e.Status, await HasJournalAsync(e.Id, ct), products,
            e.CreatedAtUtc, e.UpdatedAtUtc,
            new LegalEntityAccessDto(
                await _access.CanAsync(LegalResources.Entities, CmsActions.Update, ct),
                await _access.CanRequestAsync(Ledger.LedgerResources.Entity(e.Key), CmsActions.Read, ct)));
    }

    private static object Snapshot(LegalEntity e) => new
    {
        e.Key, e.Name, e.LegalName, e.CountryCode, e.RegistrationNumber, e.TaxNumber, e.Address, e.FunctionalCurrency,
        e.FiscalYearStartMonth, e.TimeZone, e.Status
    };
}

// ---------------------------------------------------------------- Regulatory register

/// <summary>
/// The regulatory register per product and jurisdiction. Reading, recording and editing need <c>read</c>,
/// <c>create</c> and <c>update</c> on <c>regulatory:{product}</c>. Anything that weakens the launch gate (a decision,
/// making a launch item optional, deleting one) needs <c>manage</c>, must be done by a person (not an AI agent or an
/// automation), and must be done by someone other than whoever recorded or last changed the item.
/// </summary>
public sealed class RegulatoryService
{
    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;

    public RegulatoryService(IApplicationDbContext db, CmsAccessService access)
    {
        _db = db;
        _access = access;
    }

    public RegulatoryCatalogDto Catalog() => new(RegulatoryCategories.All, RegulatoryStatuses.All, RegulatoryStatuses.Decisions);

    /// <summary>Per product the user may read the register of: counts by status, for the overview page.</summary>
    public async Task<List<RegulatoryProductSummaryDto>> OverviewAsync(CancellationToken ct)
    {
        _access.RequireUserId();
        var now = DateTime.UtcNow;
        var soon = now.AddDays(60);
        var products = await _db.Products.AsNoTracking().OrderBy(p => p.Name).Select(p => new { p.Id, p.Key, p.Name, p.Status }).ToListAsync(ct);
        var result = new List<RegulatoryProductSummaryDto>();
        foreach (var p in products)
        {
            var resource = LegalResources.Regulatory(p.Key);
            if (!await _access.CanRequestAsync(resource, CmsActions.Read, ct)) continue;
            var reqs = await _db.RegulatoryRequirements.AsNoTracking().Where(r => r.ProductId == p.Id).ToListAsync(ct);
            result.Add(new RegulatoryProductSummaryDto(p.Key, p.Name, p.Status, reqs.Count,
                reqs.Count(r => r.IsRequiredForLaunch && !ProductLaunchRules.IsSatisfied(r, now)),
                reqs.Count(r => ProductLaunchRules.IsSatisfied(r, now)),
                reqs.Count(r => r.Status == RegulatoryStatuses.Open),
                reqs.Count(r => r.Status == RegulatoryStatuses.InReview),
                reqs.Count(r => r.Status == RegulatoryStatuses.Rejected),
                reqs.Count(r => ProductLaunchRules.IsExpired(r, now)),
                reqs.Count(r => r.Status == RegulatoryStatuses.Approved && r.ValidUntilUtc is { } u && u > now && u <= soon),
                await _access.CanAsync(resource, CmsActions.Create, ct)));
        }
        if (result.Count == 0 && !await _access.CanRequestAsync(LegalResources.AllRegulatory, CmsActions.Read, ct))
            await _access.RequireAsync(LegalResources.AllRegulatory, CmsActions.Read, ct);
        return result;
    }

    public async Task<RegulatoryListDto> ListAsync(string productKey, CancellationToken ct)
    {
        var product = await LoadProductAsync(productKey, CmsActions.Read, ct);
        var reqs = await _db.RegulatoryRequirements.AsNoTracking().Where(r => r.ProductId == product.Id)
            .OrderBy(r => r.Jurisdiction).ThenBy(r => r.Category).ThenBy(r => r.Title).ToListAsync(ct);
        var items = new List<RegulatoryRequirementDto>();
        foreach (var r in reqs) items.Add(await ToDtoAsync(r, product, ct));
        return new RegulatoryListDto(items, await _access.CanAsync(LegalResources.Regulatory(product.Key), CmsActions.Create, ct));
    }

    public async Task<RegulatoryRequirementDto> CreateAsync(string productKey, RegulatoryRequirementInput input, CancellationToken ct)
    {
        var product = await LoadProductAsync(productKey, CmsActions.Create, ct);
        var userId = _access.RequireUserId();
        var errors = new CmsValidationErrors();
        var r = new RegulatoryRequirement
        {
            ProductId = product.Id, Status = RegulatoryStatuses.Open, CreatedById = userId, UpdatedById = userId,
            IsRequiredForLaunch = input.IsRequiredForLaunch ?? true
        };
        Apply(r, input, errors, isNew: true);
        if (errors.Count > 0) throw CmsException.Invalid("Check the requirement.", errors);
        _db.RegulatoryRequirements.Add(r);
        CmsAudit.Add(_db, _access.Context, "legal.requirement.create", "regulatory-requirement", r.Id.ToString(),
            new { product = product.Key, r.Jurisdiction, r.Title }, after: Snapshot(r));
        await _db.SaveChangesAsync(ct);
        return await ToDtoAsync(r, product, ct);
    }

    public async Task<RegulatoryRequirementDto> UpdateAsync(string productKey, Guid id, RegulatoryRequirementInput input, CancellationToken ct)
    {
        var product = await LoadProductAsync(productKey, CmsActions.Update, ct);
        var r = await LoadAsync(product, id, ct);
        var userId = _access.RequireUserId();
        var before = Snapshot(r);
        var wasRequired = r.IsRequiredForLaunch;
        var errors = new CmsValidationErrors();
        Apply(r, input, errors, isNew: false);
        if (input.IsRequiredForLaunch is { } required) r.IsRequiredForLaunch = required;
        if (errors.Count > 0) throw CmsException.Invalid("Check the requirement.", errors);

        if (wasRequired && !r.IsRequiredForLaunch)
            await RequireSecondPersonAsync(product, r, "make a launch requirement optional", ct);

        var changed = !Equals(System.Text.Json.JsonSerializer.Serialize(before), System.Text.Json.JsonSerializer.Serialize(Snapshot(r)));
        if (!changed) return await ToDtoAsync(r, product, ct);
        if (RegulatoryStatuses.IsDecided(r.Status))
        {
            // A decided item that changes is reviewed again: the decision was about what it said before.
            r.Status = RegulatoryStatuses.InReview;
            ClearReview(r);
        }
        r.UpdatedById = userId;
        CmsAudit.Add(_db, _access.Context, "legal.requirement.update", "regulatory-requirement", r.Id.ToString(),
            new { product = product.Key, r.Jurisdiction, r.Title }, before: before, after: Snapshot(r));
        await _db.SaveChangesAsync(ct);
        return await ToDtoAsync(r, product, ct);
    }

    /// <summary>Records the review outcome: approved, rejected or not applicable.</summary>
    public async Task<RegulatoryRequirementDto> DecideAsync(string productKey, Guid id, RegulatoryDecisionInput input, CancellationToken ct)
    {
        var product = await LoadProductAsync(productKey, CmsActions.Read, ct);
        var r = await LoadAsync(product, id, ct);
        var decision = (input.Decision ?? string.Empty).Trim().ToLowerInvariant();
        var errors = new CmsValidationErrors();
        if (!RegulatoryStatuses.Decisions.Contains(decision)) errors.AddOnce("decision", "Choose approved, rejected or not applicable.");
        var note = LegalCodes.Text(input.Note, 0, 2000, errors, "note", false);
        if (decision is RegulatoryStatuses.Rejected or RegulatoryStatuses.NotApplicable && (note is null || note.Length < 3))
            errors.AddOnce("note", "Explain the decision.");
        var now = DateTime.UtcNow;
        if (input.ValidUntilUtc is { } until && until <= now) errors.AddOnce("validUntilUtc", "Choose a date in the future.");
        if (errors.Count > 0) throw CmsException.Invalid("Check the decision.", errors);
        if (RegulatoryStatuses.IsDecided(r.Status))
            throw CmsException.Conflict("ALREADY_DECIDED", "This item already has a decision. Reopen it first to decide again.");

        await RequireSecondPersonAsync(product, r, "decide on this item", ct);
        var before = Snapshot(r);
        r.Status = decision;
        r.ReviewedById = _access.Context.UserId;
        r.ReviewedByEmail = _access.Context.Email;
        r.ReviewedAtUtc = now;
        r.ReviewNote = note;
        if (decision == RegulatoryStatuses.Approved && input.ValidUntilUtc is { } validUntil) r.ValidUntilUtc = AsUtc(validUntil);
        CmsAudit.Add(_db, _access.Context, "legal.requirement.decide", "regulatory-requirement", r.Id.ToString(),
            new { product = product.Key, r.Jurisdiction, r.Title, decision, note }, before: before, after: Snapshot(r));
        await _db.SaveChangesAsync(ct);
        return await ToDtoAsync(r, product, ct);
    }

    /// <summary>Takes a decision back (for example when a licence is suspended). The item no longer counts as satisfied.</summary>
    public async Task<RegulatoryRequirementDto> ReopenAsync(string productKey, Guid id, string? reason, CancellationToken ct)
    {
        var product = await LoadProductAsync(productKey, CmsActions.Update, ct);
        var r = await LoadAsync(product, id, ct);
        if (!RegulatoryStatuses.IsDecided(r.Status)) return await ToDtoAsync(r, product, ct);
        var errors = new CmsValidationErrors();
        var why = LegalCodes.Text(reason, 3, 500, errors, "reason", true);
        if (errors.Count > 0) throw CmsException.Invalid("Say why the item is reopened.", errors);
        var before = Snapshot(r);
        r.Status = RegulatoryStatuses.InReview;
        ClearReview(r);
        r.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "legal.requirement.reopen", "regulatory-requirement", r.Id.ToString(),
            new { product = product.Key, r.Jurisdiction, r.Title, reason = why }, before: before, after: Snapshot(r));
        await _db.SaveChangesAsync(ct);
        return await ToDtoAsync(r, product, ct);
    }

    /// <summary>Deletes an item that never had a decision. Launch items count as weakening the gate: second person only.</summary>
    public async Task DeleteAsync(string productKey, Guid id, CancellationToken ct)
    {
        var product = await LoadProductAsync(productKey, CmsActions.Delete, ct);
        var r = await LoadAsync(product, id, ct);
        if (r.ReviewedAtUtc is not null || RegulatoryStatuses.IsDecided(r.Status))
            throw CmsException.Conflict("REQUIREMENT_DECIDED", "An item that had a decision stays in the register. Reopen it or mark it not applicable.");
        if (r.IsRequiredForLaunch) await RequireSecondPersonAsync(product, r, "delete a launch requirement", ct);
        CmsAudit.Add(_db, _access.Context, "legal.requirement.delete", "regulatory-requirement", r.Id.ToString(),
            new { product = product.Key, r.Jurisdiction, r.Title }, before: Snapshot(r));
        _db.RegulatoryRequirements.Remove(r);
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>Why the current user can't weaken the gate on this item, or null when they can.</summary>
    public string? SecondPersonBlocker(RegulatoryRequirement r)
    {
        var ctx = _access.Context;
        if (ctx.ActorType != CmsActorTypes.User) return "Only a person can take this decision, not an AI agent or an automation.";
        if (ctx.UserId is { } me && (r.CreatedById == me || r.UpdatedById == me))
            return "You recorded or last changed this item, so someone else has to decide on it.";
        return null;
    }

    private async Task RequireSecondPersonAsync(Product product, RegulatoryRequirement r, string what, CancellationToken ct)
    {
        await _access.RequireAsync(LegalResources.Regulatory(product.Key), CmsActions.Manage, ct);
        if (SecondPersonBlocker(r) is { } reason) throw CmsException.Forbidden($"You can't {what}: {reason}");
    }

    private static void ClearReview(RegulatoryRequirement r)
    {
        r.ReviewedById = null;
        r.ReviewedByEmail = null;
        r.ReviewedAtUtc = null;
        r.ReviewNote = null;
    }

    private static void Apply(RegulatoryRequirement r, RegulatoryRequirementInput input, CmsValidationErrors errors, bool isNew)
    {
        if (isNew || input.Jurisdiction is not null) r.Jurisdiction = LegalCodes.Jurisdiction(input.Jurisdiction, errors, "jurisdiction") ?? r.Jurisdiction;
        if (isNew || input.Category is not null)
        {
            var category = (input.Category ?? string.Empty).Trim().ToLowerInvariant();
            if (!RegulatoryCategories.All.Contains(category)) errors.AddOnce("category", "Choose licence, legal review, registration, policy or other.");
            else r.Category = category;
        }
        if (isNew || input.Title is not null) r.Title = LegalCodes.Text(input.Title, 3, 200, errors, "title", true) ?? r.Title;
        if (input.Description is not null) r.Description = LegalCodes.Text(input.Description, 0, 2000, errors, "description", false);
        if (input.Regulator is not null) r.Regulator = LegalCodes.Text(input.Regulator, 0, 200, errors, "regulator", false);
        if (input.Reference is not null) r.Reference = LegalCodes.Text(input.Reference, 0, 200, errors, "reference", false);
        if (input.EvidenceReference is not null) r.EvidenceReference = LegalCodes.Text(input.EvidenceReference, 0, 500, errors, "evidenceReference", false);
        if (input.ClearValidUntil == true) r.ValidUntilUtc = null;
        else if (input.ValidUntilUtc is { } until) r.ValidUntilUtc = AsUtc(until);
    }

    /// <summary>
    /// A product whose register the user may do <paramref name="action"/> on. Products whose register the user can't
    /// read answer 404, like products that don't exist.
    /// </summary>
    private async Task<Product> LoadProductAsync(string key, string action, CancellationToken ct)
    {
        _access.RequireUserId();
        var product = await _db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Key == key, ct);
        var resource = product is null ? null : LegalResources.Regulatory(product.Key);
        if (product is null || !await _access.CanRequestAsync(resource!, CmsActions.Read, ct)) throw CmsException.NotFound("The product");
        await _access.RequireAsync(resource!, action, ct);
        return product;
    }

    private async Task<RegulatoryRequirement> LoadAsync(Product product, Guid id, CancellationToken ct) =>
        await _db.RegulatoryRequirements.FirstOrDefaultAsync(r => r.Id == id && r.ProductId == product.Id, ct)
        ?? throw CmsException.NotFound("The requirement");

    private async Task<RegulatoryRequirementDto> ToDtoAsync(RegulatoryRequirement r, Product product, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var resource = LegalResources.Regulatory(product.Key);
        var canManage = await _access.CanAsync(resource, CmsActions.Manage, ct);
        var blocker = canManage ? SecondPersonBlocker(r) : null;
        var open = !RegulatoryStatuses.IsDecided(r.Status);
        var canDelete = await _access.CanAsync(resource, CmsActions.Delete, ct) && r.ReviewedAtUtc is null && open &&
                        (!r.IsRequiredForLaunch || (canManage && blocker is null));
        return new RegulatoryRequirementDto(r.Id, product.Key, product.Name, r.Jurisdiction, r.Category, r.Title, r.Description,
            r.Regulator, r.Reference, r.EvidenceReference, r.IsRequiredForLaunch, r.Status, ProductLaunchRules.IsSatisfied(r, now),
            ProductLaunchRules.IsExpired(r, now), r.ValidUntilUtc, r.ReviewedByEmail, r.ReviewedAtUtc, r.ReviewNote,
            r.CreatedAtUtc, r.UpdatedAtUtc,
            new RegulatoryAccessDto(await _access.CanAsync(resource, CmsActions.Update, ct), canManage && open && blocker is null, canDelete,
                canManage && open ? blocker : null));
    }

    /// <summary>A date without a zone ("2027-06-30") is read as UTC; one with a zone is converted.</summary>
    private static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private static object Snapshot(RegulatoryRequirement r) => new
    {
        r.Jurisdiction, r.Category, r.Title, r.Description, r.Regulator, r.Reference, r.EvidenceReference,
        r.IsRequiredForLaunch, r.Status, r.ValidUntilUtc, r.ReviewNote
    };
}
