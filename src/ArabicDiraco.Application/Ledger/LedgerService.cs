using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Ledger;

/// <summary>
/// The general ledger of each legal entity: currencies, chart of accounts, periods and double-entry journal entries.
/// Permissions: <c>ledger.currencies</c>, and per entity <c>ledger:{key}</c> with read, create (drafts), update
/// (draft edits, accounts, opening and closing periods), publish (posting and reversing) and manage (reopening and
/// locking periods). Every amount is computed here; every change is audited.
/// </summary>
public sealed class LedgerService
{
    private const int MaxLines = 200;
    private const int StatementLimit = 500;

    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;

    public LedgerService(IApplicationDbContext db, CmsAccessService access)
    {
        _db = db;
        _access = access;
    }

    // ---------------------------------------------------------------- Currencies

    public static readonly IReadOnlyList<(string Code, string Name, int MinorUnits)> DefaultCurrencies = new[]
    {
        ("AED", "UAE dirham", 2), ("EUR", "Euro", 2), ("USD", "US dollar", 2), ("GBP", "Pound sterling", 2),
        ("SAR", "Saudi riyal", 2), ("KWD", "Kuwaiti dinar", 3), ("BHD", "Bahraini dinar", 3), ("JPY", "Japanese yen", 0)
    };

    /// <summary>Adds the default currencies that are missing. Runs at start-up; never changes existing rows.</summary>
    public static async Task EnsureCurrenciesAsync(IApplicationDbContext db, CancellationToken ct)
    {
        var existing = await db.LedgerCurrencies.IgnoreQueryFilters().Select(c => c.Code).ToListAsync(ct);
        var added = false;
        foreach (var (code, name, units) in DefaultCurrencies)
        {
            if (existing.Contains(code)) continue;
            db.LedgerCurrencies.Add(new LedgerCurrency { Code = code, Name = name, MinorUnits = units, IsActive = true });
            added = true;
        }
        if (added) await db.SaveChangesAsync(ct);
    }

    public async Task<LedgerCurrencyListDto> CurrenciesAsync(CancellationToken ct)
    {
        _access.RequireUserId();
        // Anyone who may read a ledger or the currency list sees the currencies (they are needed to read amounts).
        if (!await _access.CanAsync(LedgerResources.Currencies, CmsActions.Read, ct) && (await ReadableEntitiesAsync(ct)).Count == 0)
            await _access.RequireAsync(LedgerResources.Currencies, CmsActions.Read, ct);
        var used = await UsedCurrenciesAsync(ct);
        var items = await _db.LedgerCurrencies.AsNoTracking().OrderBy(c => c.Code).ToListAsync(ct);
        return new LedgerCurrencyListDto(items.Select(c => ToDto(c, used.Contains(c.Code))).ToList(),
            await _access.CanAsync(LedgerResources.Currencies, CmsActions.Create, ct),
            await _access.CanAsync(LedgerResources.Currencies, CmsActions.Update, ct));
    }

    public async Task<LedgerCurrencyDto> CreateCurrencyAsync(LedgerCurrencyInput input, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(LedgerResources.Currencies, CmsActions.Create, ct);
        var errors = new CmsValidationErrors();
        var code = (input.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (!System.Text.RegularExpressions.Regex.IsMatch(code, "^[A-Z]{3}$")) errors.AddOnce("code", "Use the three-letter ISO 4217 code, such as QAR.");
        else if (await _db.LedgerCurrencies.IgnoreQueryFilters().AnyAsync(c => c.Code == code, ct)) errors.AddOnce("code", "This currency already exists.");
        var name = Text(input.Name, 2, 80, errors, "name", true);
        var units = input.MinorUnits ?? 2;
        if (units is < 0 or > 4) errors.AddOnce("minorUnits", "Use 0 to 4 decimals.");
        if (errors.Count > 0) throw CmsException.Invalid("Check the currency.", errors);
        var currency = new LedgerCurrency { Code = code, Name = name!, MinorUnits = units, IsActive = input.IsActive ?? true };
        _db.LedgerCurrencies.Add(currency);
        CmsAudit.Add(_db, _access.Context, "ledger.currency.create", "ledger-currency", currency.Id.ToString(), new { code },
            after: new { code, name, units, currency.IsActive });
        await _db.SaveChangesAsync(ct);
        return ToDto(currency, false);
    }

    public async Task<LedgerCurrencyDto> UpdateCurrencyAsync(string code, LedgerCurrencyInput input, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(LedgerResources.Currencies, CmsActions.Update, ct);
        var currency = await _db.LedgerCurrencies.FirstOrDefaultAsync(c => c.Code == code.ToUpper(), ct) ?? throw CmsException.NotFound("The currency");
        var used = (await UsedCurrenciesAsync(ct)).Contains(currency.Code);
        var before = new { currency.Name, currency.MinorUnits, currency.IsActive };
        var errors = new CmsValidationErrors();
        if (input.Name is not null) currency.Name = Text(input.Name, 2, 80, errors, "name", true) ?? currency.Name;
        if (input.MinorUnits is { } units && units != currency.MinorUnits)
        {
            if (units is < 0 or > 4) errors.AddOnce("minorUnits", "Use 0 to 4 decimals.");
            else if (used) errors.AddOnce("minorUnits", "The decimals can't change once amounts or entities use this currency.");
            else currency.MinorUnits = units;
        }
        if (input.IsActive is { } active && active != currency.IsActive)
        {
            if (!active && await _db.LegalEntities.AnyAsync(e => e.FunctionalCurrency == currency.Code, ct))
                errors.AddOnce("isActive", "A legal entity keeps its books in this currency.");
            else currency.IsActive = active;
        }
        if (errors.Count > 0) throw CmsException.Invalid("Check the currency.", errors);
        CmsAudit.Add(_db, _access.Context, "ledger.currency.update", "ledger-currency", currency.Id.ToString(), new { code = currency.Code },
            before: before, after: new { currency.Name, currency.MinorUnits, currency.IsActive });
        await _db.SaveChangesAsync(ct);
        return ToDto(currency, used);
    }

    private async Task<HashSet<string>> UsedCurrenciesAsync(CancellationToken ct)
    {
        var used = new HashSet<string>(await _db.LedgerJournalLines.AsNoTracking().Select(l => l.Currency).Distinct().ToListAsync(ct), StringComparer.Ordinal);
        used.UnionWith(await _db.LegalEntities.AsNoTracking().Select(e => e.FunctionalCurrency).Distinct().ToListAsync(ct));
        used.UnionWith((await _db.LedgerAccounts.AsNoTracking().Where(a => a.Currency != null).Select(a => a.Currency!).Distinct().ToListAsync(ct)));
        return used;
    }

    private static LedgerCurrencyDto ToDto(LedgerCurrency c, bool used) => new(c.Id, c.Code, c.Name, c.MinorUnits, c.IsActive, used);

    // ---------------------------------------------------------------- Entities

    private async Task<List<LegalEntity>> ReadableEntitiesAsync(CancellationToken ct)
    {
        var result = new List<LegalEntity>();
        foreach (var e in await _db.LegalEntities.AsNoTracking().OrderBy(e => e.Name).ToListAsync(ct))
            if (await _access.CanRequestAsync(LedgerResources.Entity(e.Key), CmsActions.Read, ct)) result.Add(e);
        return result;
    }

    /// <summary>The legal entities whose ledger the user may read, with counts.</summary>
    public async Task<List<LedgerEntitySummaryDto>> EntitiesAsync(CancellationToken ct)
    {
        _access.RequireUserId();
        var entities = await ReadableEntitiesAsync(ct);
        if (entities.Count == 0 && !await _access.CanRequestAsync(LedgerResources.AllEntities, CmsActions.Read, ct))
            await _access.RequireAsync(LedgerResources.AllEntities, CmsActions.Read, ct);
        var units = await UnitsAsync(ct);
        var result = new List<LedgerEntitySummaryDto>();
        foreach (var e in entities)
        {
            var counts = await _db.LedgerJournalEntries.AsNoTracking().Where(j => j.LegalEntityId == e.Id)
                .GroupBy(j => j.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
            result.Add(new LedgerEntitySummaryDto(e.Key, e.Name, e.CountryCode, e.FunctionalCurrency, units.GetValueOrDefault(e.FunctionalCurrency, 2),
                e.Status, await _db.LedgerAccounts.CountAsync(a => a.LegalEntityId == e.Id, ct),
                counts.FirstOrDefault(c => c.Key == LedgerEntryStatuses.Draft)?.Count ?? 0,
                counts.FirstOrDefault(c => c.Key == LedgerEntryStatuses.Posted)?.Count ?? 0,
                await EntityAccessAsync(e, ct)));
        }
        return result;
    }

    public async Task<LedgerEntitySummaryDto> EntityAsync(string entityKey, CancellationToken ct) =>
        (await EntitiesAsync(ct)).FirstOrDefault(e => e.Key == entityKey) ?? throw CmsException.NotFound("The ledger");

    private async Task<LedgerEntityAccessDto> EntityAccessAsync(LegalEntity e, CancellationToken ct)
    {
        var resource = LedgerResources.Entity(e.Key);
        var canPost = await _access.CanAsync(resource, CmsActions.Publish, ct);
        return new LedgerEntityAccessDto(
            await _access.CanAsync(resource, CmsActions.Create, ct),
            await _access.CanAsync(resource, CmsActions.Update, ct),
            canPost,
            await _access.CanAsync(resource, CmsActions.Manage, ct),
            !canPost && await _access.CanRequestAsync(resource, CmsActions.Publish, ct));
    }

    /// <summary>
    /// Loads a legal entity whose ledger the user may do <paramref name="action"/> on. Ledgers the user can't read
    /// answer 404, like entities that don't exist.
    /// </summary>
    private async Task<LegalEntity> LoadEntityAsync(string key, string action, CancellationToken ct)
    {
        _access.RequireUserId();
        var entity = await _db.LegalEntities.AsNoTracking().FirstOrDefaultAsync(e => e.Key == key, ct);
        var resource = entity is null ? null : LedgerResources.Entity(entity.Key);
        if (entity is null || !await _access.CanRequestAsync(resource!, CmsActions.Read, ct)) throw CmsException.NotFound("The ledger");
        await _access.RequireAsync(resource!, action, ct);
        return entity;
    }

    private async Task<Dictionary<string, int>> UnitsAsync(CancellationToken ct) =>
        await _db.LedgerCurrencies.AsNoTracking().ToDictionaryAsync(c => c.Code, c => c.MinorUnits, StringComparer.Ordinal, ct);

    // ---------------------------------------------------------------- Accounts

    public async Task<List<LedgerAccountDto>> AccountsAsync(string entityKey, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Read, ct);
        var used = (await _db.LedgerJournalLines.AsNoTracking().Where(l => l.Entry.LegalEntityId == entity.Id).Select(l => l.AccountId).Distinct().ToListAsync(ct)).ToHashSet();
        return (await _db.LedgerAccounts.AsNoTracking().Where(a => a.LegalEntityId == entity.Id).OrderBy(a => a.Code).ToListAsync(ct))
            .Select(a => ToDto(a, used.Contains(a.Id))).ToList();
    }

    public async Task<LedgerAccountDto> CreateAccountAsync(string entityKey, LedgerAccountInput input, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Manage, ct);
        var account = new LedgerAccount { LegalEntityId = entity.Id, CreatedById = _access.Context.UserId, UpdatedById = _access.Context.UserId, IsActive = true };
        var errors = new CmsValidationErrors();
        await ApplyAccountAsync(entity, account, input, errors, isNew: true, used: false, ct);
        if (errors.Count > 0) throw CmsException.Invalid("Check the account.", errors);
        _db.LedgerAccounts.Add(account);
        CmsAudit.Add(_db, _access.Context, "ledger.account.create", "ledger-account", account.Id.ToString(), new { entity = entity.Key, account.Code },
            after: Snapshot(account));
        await _db.SaveChangesAsync(ct);
        return ToDto(account, false);
    }

    public async Task<LedgerAccountDto> UpdateAccountAsync(string entityKey, Guid id, LedgerAccountInput input, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Manage, ct);
        var account = await _db.LedgerAccounts.FirstOrDefaultAsync(a => a.Id == id && a.LegalEntityId == entity.Id, ct) ?? throw CmsException.NotFound("The account");
        var used = await _db.LedgerJournalLines.AnyAsync(l => l.AccountId == account.Id, ct);
        var before = Snapshot(account);
        var errors = new CmsValidationErrors();
        await ApplyAccountAsync(entity, account, input, errors, isNew: false, used, ct);
        if (errors.Count > 0) throw CmsException.Invalid("Check the account.", errors);
        account.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "ledger.account.update", "ledger-account", account.Id.ToString(), new { entity = entity.Key, account.Code },
            before: before, after: Snapshot(account));
        await _db.SaveChangesAsync(ct);
        return ToDto(account, used);
    }

    private async Task ApplyAccountAsync(LegalEntity entity, LedgerAccount account, LedgerAccountInput input, CmsValidationErrors errors,
        bool isNew, bool used, CancellationToken ct)
    {
        if (isNew || input.Code is not null)
        {
            var code = (input.Code ?? string.Empty).Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(code, "^[0-9A-Za-z][0-9A-Za-z.\\-]{0,19}$"))
                errors.AddOnce("code", "Use up to 20 letters, digits, dots and dashes, such as 1100.");
            else if (code != account.Code && used) errors.AddOnce("code", "The code can't change once the account has entries.");
            else if (code != account.Code && await _db.LedgerAccounts.AnyAsync(a => a.LegalEntityId == entity.Id && a.Code == code, ct))
                errors.AddOnce("code", "Another account of this entity uses this code.");
            else account.Code = code;
        }
        if (isNew || input.Name is not null) account.Name = Text(input.Name, 2, 120, errors, "name", true) ?? account.Name;
        if (isNew || input.Type is not null)
        {
            var type = (input.Type ?? string.Empty).Trim().ToLowerInvariant();
            if (!LedgerAccountTypes.All.Contains(type)) errors.AddOnce("type", "Choose asset, liability, equity, income or expense.");
            else if (type != account.Type && used) errors.AddOnce("type", "The type can't change once the account has entries.");
            else account.Type = type;
        }
        if (input.Currency is not null)
        {
            var currency = input.Currency.Trim().ToUpperInvariant();
            string? value = currency.Length == 0 ? null : currency;
            if (value is not null && !await _db.LedgerCurrencies.AnyAsync(c => c.Code == value && c.IsActive, ct))
                errors.AddOnce("currency", "Choose an active currency.");
            else if (value != account.Currency && used) errors.AddOnce("currency", "The currency can't change once the account has entries.");
            else account.Currency = value;
        }
        if (input.Description is not null) account.Description = Text(input.Description, 0, 500, errors, "description", false);
        if (input.IsActive is { } active) account.IsActive = active;
    }

    /// <summary>A small general-purpose chart of accounts, for an entity that has none yet.</summary>
    public static readonly IReadOnlyList<(string Code, string Name, string Type)> StarterChart = new[]
    {
        ("1000", "Cash and bank", LedgerAccountTypes.Asset),
        ("1100", "Accounts receivable", LedgerAccountTypes.Asset),
        ("1200", "Prepayments", LedgerAccountTypes.Asset),
        ("1500", "Fixed assets", LedgerAccountTypes.Asset),
        ("2000", "Accounts payable", LedgerAccountTypes.Liability),
        ("2100", "Accrued liabilities", LedgerAccountTypes.Liability),
        ("2200", "VAT payable", LedgerAccountTypes.Liability),
        ("2500", "Loans payable", LedgerAccountTypes.Liability),
        ("3000", "Share capital", LedgerAccountTypes.Equity),
        ("3100", "Retained earnings", LedgerAccountTypes.Equity),
        ("4000", "Revenue", LedgerAccountTypes.Income),
        ("4900", "Other income", LedgerAccountTypes.Income),
        ("5000", "Cost of sales", LedgerAccountTypes.Expense),
        ("6000", "Salaries", LedgerAccountTypes.Expense),
        ("6100", "Rent", LedgerAccountTypes.Expense),
        ("6200", "Professional fees", LedgerAccountTypes.Expense),
        ("6900", "Other operating expenses", LedgerAccountTypes.Expense),
        ("7000", "Bank charges", LedgerAccountTypes.Expense),
        ("7900", "Exchange differences", LedgerAccountTypes.Expense),
    };

    public async Task<List<LedgerAccountDto>> CreateStarterChartAsync(string entityKey, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Manage, ct);
        if (await _db.LedgerAccounts.AnyAsync(a => a.LegalEntityId == entity.Id, ct))
            throw CmsException.Conflict("CHART_EXISTS", "This entity already has accounts. Add accounts one by one instead.");
        foreach (var (code, name, type) in StarterChart)
            _db.LedgerAccounts.Add(new LedgerAccount
            {
                LegalEntityId = entity.Id, Code = code, Name = name, Type = type, IsActive = true,
                CreatedById = _access.Context.UserId, UpdatedById = _access.Context.UserId
            });
        CmsAudit.Add(_db, _access.Context, "ledger.account.starter", "legal-entity", entity.Id.ToString(),
            new { entity = entity.Key, accounts = StarterChart.Count });
        await _db.SaveChangesAsync(ct);
        return await AccountsAsync(entityKey, ct);
    }

    private static LedgerAccountDto ToDto(LedgerAccount a, bool used) => new(a.Id, a.Code, a.Name, a.Type, a.Currency, a.Description, a.IsActive, used);

    private static object Snapshot(LedgerAccount a) => new { a.Code, a.Name, a.Type, a.Currency, a.Description, a.IsActive };

    // ---------------------------------------------------------------- Periods

    public async Task<List<LedgerPeriodDto>> PeriodsAsync(string entityKey, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Read, ct);
        var periods = await _db.LedgerPeriods.AsNoTracking().Where(p => p.LegalEntityId == entity.Id)
            .OrderByDescending(p => p.Year).ThenByDescending(p => p.Month).ToListAsync(ct);
        var entries = await _db.LedgerJournalEntries.AsNoTracking().Where(e => e.LegalEntityId == entity.Id)
            .Select(e => new { e.EntryDate, e.Status }).ToListAsync(ct);
        return periods.Select(p => new LedgerPeriodDto(p.Id, p.Year, p.Month, p.Status, p.ClosedAtUtc,
            entries.Count(e => e.EntryDate.Year == p.Year && e.EntryDate.Month == p.Month && e.Status == LedgerEntryStatuses.Posted),
            entries.Count(e => e.EntryDate.Year == p.Year && e.EntryDate.Month == p.Month && e.Status == LedgerEntryStatuses.Draft))).ToList();
    }

    public async Task<LedgerPeriodDto> OpenPeriodAsync(string entityKey, LedgerPeriodInput input, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Update, ct);
        if (input.Year is < 2000 or > 2100 || input.Month is < 1 or > 12)
            throw CmsException.Invalid("Choose a month between 2000 and 2100.", new { year = "Check the year.", month = "Check the month." });
        if (await _db.LedgerPeriods.AnyAsync(p => p.LegalEntityId == entity.Id && p.Year == input.Year && p.Month == input.Month, ct))
            throw CmsException.Conflict("PERIOD_EXISTS", "This period already exists.");
        var period = new LedgerPeriod { LegalEntityId = entity.Id, Year = input.Year, Month = input.Month, Status = LedgerPeriodStatuses.Open };
        _db.LedgerPeriods.Add(period);
        CmsAudit.Add(_db, _access.Context, "ledger.period.open", "ledger-period", period.Id.ToString(), new { entity = entity.Key, period = Label(period) });
        await _db.SaveChangesAsync(ct);
        return (await PeriodsAsync(entityKey, ct)).First(p => p.Id == period.Id);
    }

    /// <summary>
    /// Moves a period: <c>closed</c> (update; no drafts may remain in it), <c>open</c> again (manage) or
    /// <c>locked</c> (manage; final, also in the database).
    /// </summary>
    public async Task<LedgerPeriodDto> SetPeriodStatusAsync(string entityKey, Guid id, string status, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Read, ct);
        var period = await _db.LedgerPeriods.FirstOrDefaultAsync(p => p.Id == id && p.LegalEntityId == entity.Id, ct) ?? throw CmsException.NotFound("The period");
        var to = (status ?? string.Empty).Trim().ToLowerInvariant();
        if (period.Status == LedgerPeriodStatuses.Locked) throw CmsException.Conflict("PERIOD_LOCKED", "A locked period is final.");
        if (to == period.Status) return (await PeriodsAsync(entityKey, ct)).First(p => p.Id == id);
        var resource = LedgerResources.Entity(entity.Key);
        switch (to)
        {
            case LedgerPeriodStatuses.Closed:
                await _access.RequireAsync(resource, CmsActions.Update, ct);
                if (await _db.LedgerJournalEntries.AnyAsync(e => e.LegalEntityId == entity.Id && e.Status == LedgerEntryStatuses.Draft &&
                        e.EntryDate.Year == period.Year && e.EntryDate.Month == period.Month, ct))
                    throw CmsException.Conflict("PERIOD_HAS_DRAFTS", "Post or delete the drafts dated in this period first.");
                period.ClosedAtUtc = DateTime.UtcNow;
                period.ClosedById = _access.Context.UserId;
                break;
            case LedgerPeriodStatuses.Open:
                await _access.RequireAsync(resource, CmsActions.Manage, ct);
                period.ClosedAtUtc = null;
                period.ClosedById = null;
                break;
            case LedgerPeriodStatuses.Locked:
                await _access.RequireAsync(resource, CmsActions.Manage, ct);
                if (period.Status != LedgerPeriodStatuses.Closed) throw CmsException.Invalid("Close the period before locking it.", new { status = "Close it first." });
                break;
            default:
                throw CmsException.Invalid("Choose open, closed or locked.", new { status = "Unknown status." });
        }
        var from = period.Status;
        period.Status = to;
        CmsAudit.Add(_db, _access.Context, "ledger.period." + (to == LedgerPeriodStatuses.Open ? "reopen" : to == LedgerPeriodStatuses.Closed ? "close" : "lock"),
            "ledger-period", period.Id.ToString(), new { entity = entity.Key, period = Label(period) }, before: new { status = from }, after: new { status = to });
        await _db.SaveChangesAsync(ct);
        return (await PeriodsAsync(entityKey, ct)).First(p => p.Id == id);
    }

    private static string Label(LedgerPeriod p) => $"{p.Year:D4}-{p.Month:D2}";

    // ---------------------------------------------------------------- Entries

    public async Task<LedgerEntryListDto> EntriesAsync(string entityKey, string? status, DateOnly? from, DateOnly? to, Guid? accountId,
        string? search, int page, int pageSize, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Read, ct);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize <= 0 ? 50 : pageSize, 1, 200);
        var query = _db.LedgerJournalEntries.AsNoTracking().Where(e => e.LegalEntityId == entity.Id);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(e => e.Status == status);
        if (from is { } f) query = query.Where(e => e.EntryDate >= f);
        if (to is { } t) query = query.Where(e => e.EntryDate <= t);
        if (accountId is { } a) query = query.Where(e => e.Lines.Any(l => l.AccountId == a));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = long.TryParse(s, out var number)
                ? query.Where(e => e.Number == number || e.Description.ToLower().Contains(s) || (e.Reference != null && e.Reference.ToLower().Contains(s)))
                : query.Where(e => e.Description.ToLower().Contains(s) || (e.Reference != null && e.Reference.ToLower().Contains(s)));
        }
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(e => e.Status == LedgerEntryStatuses.Draft).ThenByDescending(e => e.EntryDate).ThenByDescending(e => e.Number)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(e => new
            {
                e.Id, e.Number, e.EntryDate, e.Status, e.Description, e.Reference, e.SourceType, e.ReversalOfId, e.PostedAtUtc, e.TotalMinor,
                LineCount = e.Lines.Count, Debit = e.Lines.Sum(l => l.FunctionalDebitMinor), Credit = e.Lines.Sum(l => l.FunctionalCreditMinor)
            }).ToListAsync(ct);
        var ids = rows.Select(r => r.Id).ToList();
        var reversed = (await _db.LedgerJournalEntries.AsNoTracking()
            .Where(e => e.ReversalOfId != null && ids.Contains(e.ReversalOfId.Value) && e.Status == LedgerEntryStatuses.Posted)
            .Select(e => e.ReversalOfId!.Value).ToListAsync(ct)).ToHashSet();
        var units = (await UnitsAsync(ct)).GetValueOrDefault(entity.FunctionalCurrency, 2);
        return new LedgerEntryListDto(rows.Select(r => new LedgerEntrySummaryDto(r.Id, r.Number, r.EntryDate, r.Status, r.Description, r.Reference,
            r.SourceType, LedgerMoney.Format(Math.Max(r.Debit, r.Credit), units), r.LineCount, r.Debit == r.Credit && r.Debit > 0,
            r.ReversalOfId, reversed.Contains(r.Id), r.PostedAtUtc)).ToList(), total, page, pageSize);
    }

    public async Task<LedgerEntryDto> GetEntryAsync(string entityKey, Guid id, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Read, ct);
        var entry = await LoadEntryAsync(entity, id, track: false, ct);
        return await ToDtoAsync(entity, entry, ct);
    }

    public async Task<LedgerEntryDto> CreateEntryAsync(string entityKey, LedgerEntryInput input, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Create, ct);
        var entry = new LedgerJournalEntry
        {
            LegalEntityId = entity.Id, Status = LedgerEntryStatuses.Draft, SourceType = LedgerSources.Manual,
            CreatedById = _access.Context.UserId, UpdatedById = _access.Context.UserId
        };
        await ApplyEntryAsync(entity, entry, input, ct);
        _db.LedgerJournalEntries.Add(entry);
        CmsAudit.Add(_db, _access.Context, "ledger.entry.create", "ledger-entry", entry.Id.ToString(), new { entity = entity.Key, entry.Description },
            after: Snapshot(entry));
        await _db.SaveChangesAsync(ct);
        return await ToDtoAsync(entity, entry, ct);
    }

    /// <summary>Replaces a draft's date, texts and lines.</summary>
    public async Task<LedgerEntryDto> UpdateEntryAsync(string entityKey, Guid id, LedgerEntryInput input, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Update, ct);
        var entry = await LoadEntryAsync(entity, id, track: true, ct);
        RequireDraft(entry);
        var before = Snapshot(entry);
        var old = entry.Lines.ToList();
        await ApplyEntryAsync(entity, entry, input, ct, replacing: old);
        entry.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "ledger.entry.update", "ledger-entry", entry.Id.ToString(), new { entity = entity.Key, entry.Description },
            before: before, after: Snapshot(entry));
        await _db.SaveChangesAsync(ct);
        return await ToDtoAsync(entity, entry, ct);
    }

    public async Task DeleteEntryAsync(string entityKey, Guid id, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Update, ct);
        var entry = await LoadEntryAsync(entity, id, track: true, ct);
        RequireDraft(entry);
        CmsAudit.Add(_db, _access.Context, "ledger.entry.delete", "ledger-entry", entry.Id.ToString(), new { entity = entity.Key, entry.Description },
            before: Snapshot(entry));
        _db.LedgerJournalLines.RemoveRange(entry.Lines);
        _db.LedgerJournalEntries.Remove(entry);
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>For an approval request: checks the user may ask to post this draft and that it can be posted now.</summary>
    public async Task<CmsApprovalPlan> PlanPostAsync(string entityKey, Guid id, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Read, ct);
        var resource = LedgerResources.Entity(entity.Key);
        if (!await _access.CanRequestAsync(resource, CmsActions.Publish, ct)) throw CmsException.Forbidden();
        var entry = await LoadEntryAsync(entity, id, track: false, ct);
        RequireDraft(entry);
        var units = (await UnitsAsync(ct)).GetValueOrDefault(entity.FunctionalCurrency, 2);
        var problem = await PostingProblemAsync(entity, entry, ct);
        if (problem is not null) throw CmsException.Invalid(problem, new { entry = problem });
        var total = entry.Lines.Sum(l => l.FunctionalDebitMinor);
        return new CmsApprovalPlan(resource, CmsActions.Publish, $"Post the journal entry “{entry.Description}”",
            $"{entity.Name}, dated {entry.EntryDate:yyyy-MM-dd}, {LedgerMoney.Format(total, units)} {entity.FunctionalCurrency}, {entry.Lines.Count} lines.",
            null, Snapshot(entry));
    }

    public async Task<CmsApprovalPlan> PlanReverseAsync(string entityKey, Guid id, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Read, ct);
        var resource = LedgerResources.Entity(entity.Key);
        if (!await _access.CanRequestAsync(resource, CmsActions.Publish, ct)) throw CmsException.Forbidden();
        var entry = await LoadEntryAsync(entity, id, track: false, ct);
        await RequireReversibleAsync(entry, ct);
        return new CmsApprovalPlan(resource, CmsActions.Publish, $"Reverse journal entry #{entry.Number}",
            $"{entity.Name}: “{entry.Description}”. A new entry with debits and credits swapped is posted.", Snapshot(entry), null);
    }

    /// <summary>Posts a draft: checks it, gives it the next number and freezes it.</summary>
    public async Task<LedgerEntryDto> PostEntryAsync(string entityKey, Guid id, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Publish, ct);
        var entry = await LoadEntryAsync(entity, id, track: true, ct);
        RequireDraft(entry);
        await PostAsync(entity, entry, ct);
        return await ToDtoAsync(entity, entry, ct);
    }

    /// <summary>Posts a new entry that reverses a posted one, line by line, on the given date.</summary>
    public async Task<LedgerEntryDto> ReverseEntryAsync(string entityKey, Guid id, LedgerReverseInput input, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Publish, ct);
        var original = await LoadEntryAsync(entity, id, track: false, ct);
        await RequireReversibleAsync(original, ct);
        var errors = new CmsValidationErrors();
        var description = Text(input.Description, 0, 500, errors, "description", false) ?? $"Reversal of #{original.Number}: {original.Description}";
        if (errors.Count > 0) throw CmsException.Invalid("Check the reversal.", errors);
        var reversal = new LedgerJournalEntry
        {
            LegalEntityId = entity.Id, Status = LedgerEntryStatuses.Draft, EntryDate = input.EntryDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
            Description = CmsText.Truncate(description, 500), Reference = original.Reference, SourceType = LedgerSources.Reversal,
            SourceId = original.Id.ToString(), ReversalOfId = original.Id,
            CreatedById = _access.Context.UserId, UpdatedById = _access.Context.UserId
        };
        foreach (var l in original.Lines.OrderBy(l => l.LineNumber))
            reversal.Lines.Add(new LedgerJournalLine
            {
                LineNumber = l.LineNumber, AccountId = l.AccountId, Description = l.Description,
                DebitMinor = l.CreditMinor, CreditMinor = l.DebitMinor, Currency = l.Currency, ExchangeRate = l.ExchangeRate,
                RateSource = l.RateSource, RateDate = l.RateDate,
                FunctionalDebitMinor = l.FunctionalCreditMinor, FunctionalCreditMinor = l.FunctionalDebitMinor
            });
        _db.LedgerJournalEntries.Add(reversal);
        await _db.SaveChangesAsync(ct);
        try
        {
            await PostAsync(entity, reversal, ct);
        }
        catch
        {
            // Don't leave a half-made reversal behind: the draft goes, the original stays as it was.
            _db.LedgerJournalLines.RemoveRange(reversal.Lines);
            _db.LedgerJournalEntries.Remove(reversal);
            await _db.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        return await ToDtoAsync(entity, reversal, ct);
    }

    private async Task RequireReversibleAsync(LedgerJournalEntry entry, CancellationToken ct)
    {
        if (entry.Status != LedgerEntryStatuses.Posted) throw CmsException.Conflict("ENTRY_NOT_POSTED", "Only a posted entry can be reversed. Edit or delete the draft instead.");
        if (entry.ReversalOfId is not null) throw CmsException.Conflict("ENTRY_IS_REVERSAL", "This entry is itself a reversal. Post a new entry instead.");
        if (await _db.LedgerJournalEntries.AnyAsync(e => e.ReversalOfId == entry.Id && e.Status == LedgerEntryStatuses.Posted, ct))
            throw CmsException.Conflict("ENTRY_REVERSED", "This entry has already been reversed.");
    }

    /// <summary>What prevents posting, or null. Checked again inside <see cref="PostAsync"/>.</summary>
    private async Task<string?> PostingProblemAsync(LegalEntity entity, LedgerJournalEntry entry, CancellationToken ct)
    {
        if (entity.Status != "active") return "The legal entity is inactive.";
        if (entry.Lines.Count < 2) return "An entry needs at least two lines.";
        var accounts = await _db.LedgerAccounts.AsNoTracking().Where(a => a.LegalEntityId == entity.Id).ToDictionaryAsync(a => a.Id, ct);
        foreach (var l in entry.Lines.OrderBy(l => l.LineNumber))
        {
            if (!accounts.TryGetValue(l.AccountId, out var account)) return $"Line {l.LineNumber}: the account doesn't belong to this entity.";
            if (!account.IsActive) return $"Line {l.LineNumber}: account {account.Code} is inactive.";
            if (account.Currency is not null && account.Currency != l.Currency) return $"Line {l.LineNumber}: account {account.Code} only takes {account.Currency}.";
        }
        var debit = entry.Lines.Sum(l => l.FunctionalDebitMinor);
        var credit = entry.Lines.Sum(l => l.FunctionalCreditMinor);
        var units = (await UnitsAsync(ct)).GetValueOrDefault(entity.FunctionalCurrency, 2);
        if (debit != credit)
            return $"Debits and credits differ by {LedgerMoney.Format(Math.Abs(debit - credit), units)} {entity.FunctionalCurrency}. " +
                   "Add a line (for example on an exchange-differences account) to balance it.";
        if (debit <= 0) return "The entry has no amounts.";
        var currencies = entry.Lines.Select(l => l.Currency).Distinct().ToList();
        if (currencies.Count == 1 && entry.Lines.Sum(l => l.DebitMinor) != entry.Lines.Sum(l => l.CreditMinor))
            return "Debits and credits differ in the entry's currency.";
        var period = await _db.LedgerPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.LegalEntityId == entity.Id &&
            p.Year == entry.EntryDate.Year && p.Month == entry.EntryDate.Month, ct);
        if (period is not null && period.Status != LedgerPeriodStatuses.Open)
            return $"The period {Label(period)} is {period.Status}. Date the entry in an open period.";
        return null;
    }

    /// <summary>
    /// Posts a draft that is already saved with its lines. Opens the month's period if it doesn't exist yet, assigns the
    /// next entry number (retrying if another posting took it), and saves. The database checks the same rules again.
    /// </summary>
    private async Task PostAsync(LegalEntity entity, LedgerJournalEntry entry, CancellationToken ct)
    {
        if (await PostingProblemAsync(entity, entry, ct) is { } problem) throw CmsException.Invalid(problem, new { entry = problem });

        var period = await _db.LedgerPeriods.FirstOrDefaultAsync(p => p.LegalEntityId == entity.Id &&
            p.Year == entry.EntryDate.Year && p.Month == entry.EntryDate.Month, ct);
        if (period is null)
        {
            period = new LedgerPeriod { LegalEntityId = entity.Id, Year = entry.EntryDate.Year, Month = entry.EntryDate.Month, Status = LedgerPeriodStatuses.Open };
            _db.LedgerPeriods.Add(period);
            CmsAudit.Add(_db, _access.Context, "ledger.period.open", "ledger-period", period.Id.ToString(),
                new { entity = entity.Key, period = Label(period), automatic = true });
            await _db.SaveChangesAsync(ct);
        }

        var total = entry.Lines.Sum(l => l.FunctionalDebitMinor);
        entry.Status = LedgerEntryStatuses.Posted;
        entry.PeriodId = period.Id;
        entry.PostedAtUtc = DateTime.UtcNow;
        entry.PostedById = _access.Context.UserId;
        entry.TotalMinor = total;
        entry.UpdatedById = _access.Context.UserId;

        for (var attempt = 1; ; attempt++)
        {
            entry.Number = (await _db.LedgerJournalEntries.Where(e => e.LegalEntityId == entity.Id && e.Number != null).MaxAsync(e => e.Number, ct) ?? 0) + 1;
            var log = CmsAudit.Add(_db, _access.Context, entry.ReversalOfId is null ? "ledger.entry.post" : "ledger.entry.reverse", "ledger-entry", entry.Id.ToString(),
                new { entity = entity.Key, number = entry.Number, entry.Description, total, currency = entity.FunctionalCurrency, reversalOf = entry.ReversalOfId },
                after: Snapshot(entry));
            // Says the entry was posted in the ledger, never that money moved.
            var posted = entry.ReversalOfId is { } reversalOf
                ? Events.PlatformEvents.Stage(_db, "ledger.entry.reversed", 1, new
                {
                    entryId = entry.Id, legalEntity = entity.Key, number = entry.Number, entryDate = entry.EntryDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                    totalMinor = total, currency = entity.FunctionalCurrency, reversalOfEntryId = reversalOf
                }, _access.Context, idempotencyKey: $"ledger-entry:{entry.Id}")
                : Events.PlatformEvents.Stage(_db, "ledger.entry.posted", 1, new
                {
                    entryId = entry.Id, legalEntity = entity.Key, number = entry.Number, entryDate = entry.EntryDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                    totalMinor = total, currency = entity.FunctionalCurrency
                }, _access.Context, idempotencyKey: $"ledger-entry:{entry.Id}");
            try
            {
                await _db.SaveChangesAsync(ct);
                return;
            }
            catch (DbUpdateException) when (attempt < 3)
            {
                // Another entry took the number at the same moment: try the next one.
                _db.AuditLogs.Remove(log);
                _db.OutboxMessages.Remove(posted);
            }
        }
    }

    private static void RequireDraft(LedgerJournalEntry entry)
    {
        if (entry.Status != LedgerEntryStatuses.Draft)
            throw CmsException.Conflict("ENTRY_POSTED", "A posted entry can't be changed. Reverse it and post a corrected entry.");
    }

    private async Task<LedgerJournalEntry> LoadEntryAsync(LegalEntity entity, Guid id, bool track, CancellationToken ct)
    {
        var query = _db.LedgerJournalEntries.Include(e => e.Lines).Where(e => e.Id == id && e.LegalEntityId == entity.Id);
        if (!track) query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(ct) ?? throw CmsException.NotFound("The journal entry");
    }

    /// <summary>Validates the input and sets the draft's date, texts and lines, with functional amounts computed here.</summary>
    private async Task ApplyEntryAsync(LegalEntity entity, LedgerJournalEntry entry, LedgerEntryInput input, CancellationToken ct,
        List<LedgerJournalLine>? replacing = null)
    {
        var errors = new CmsValidationErrors();
        if (input.EntryDate is not { } date) errors.AddOnce("entryDate", "Choose the entry's date.");
        else if (date.Year is < 2000 or > 2100) errors.AddOnce("entryDate", "Choose a date between 2000 and 2100.");
        else
        {
            entry.EntryDate = date;
            var period = await _db.LedgerPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.LegalEntityId == entity.Id && p.Year == date.Year && p.Month == date.Month, ct);
            if (period is not null && period.Status != LedgerPeriodStatuses.Open)
                errors.AddOnce("entryDate", $"The period {Label(period)} is {period.Status}. Choose a date in an open period.");
        }
        entry.Description = Text(input.Description, 2, 500, errors, "description", true) ?? entry.Description;
        entry.Reference = input.Reference is null ? entry.Reference : Text(input.Reference, 0, 100, errors, "reference", false);

        var lines = input.Lines ?? new List<LedgerLineInput>();
        if (lines.Count == 0) errors.AddOnce("lines", "Add the entry's lines.");
        if (lines.Count > MaxLines) errors.AddOnce("lines", $"An entry has at most {MaxLines} lines.");

        var accounts = await _db.LedgerAccounts.AsNoTracking().Where(a => a.LegalEntityId == entity.Id).ToDictionaryAsync(a => a.Id, ct);
        var currencies = await _db.LedgerCurrencies.AsNoTracking().ToDictionaryAsync(c => c.Code, StringComparer.Ordinal, ct);
        var functionalUnits = currencies.TryGetValue(entity.FunctionalCurrency, out var fc) ? fc.MinorUnits : 2;
        var result = new List<LedgerJournalLine>();
        for (var i = 0; i < lines.Count && i < MaxLines; i++)
        {
            var input_ = lines[i];
            var path = $"lines.{i}";
            if (!accounts.TryGetValue(input_.AccountId, out var account)) { errors.AddOnce($"{path}.accountId", "Choose an account of this entity."); continue; }
            if (!account.IsActive) errors.AddOnce($"{path}.accountId", $"Account {account.Code} is inactive.");

            var code = string.IsNullOrWhiteSpace(input_.Currency) ? (account.Currency ?? entity.FunctionalCurrency) : input_.Currency.Trim().ToUpperInvariant();
            if (!currencies.TryGetValue(code, out var currency) || !currency.IsActive) { errors.AddOnce($"{path}.currency", "Choose an active currency."); continue; }
            if (account.Currency is not null && account.Currency != code) errors.AddOnce($"{path}.currency", $"Account {account.Code} only takes {account.Currency}.");

            var hasDebit = !string.IsNullOrWhiteSpace(input_.Debit);
            var hasCredit = !string.IsNullOrWhiteSpace(input_.Credit);
            if (hasDebit == hasCredit) { errors.AddOnce($"{path}.debit", "Fill in either a debit or a credit."); continue; }
            var amount = LedgerMoney.ParseMinor(hasDebit ? input_.Debit : input_.Credit, currency.MinorUnits, out var amountError);
            if (amount is null) { errors.AddOnce($"{path}.{(hasDebit ? "debit" : "credit")}", amountError!); continue; }
            if (amount <= 0) { errors.AddOnce($"{path}.{(hasDebit ? "debit" : "credit")}", "Enter an amount above zero."); continue; }

            decimal rate = 1m;
            string? rateSource = null;
            DateOnly? rateDate = null;
            if (code != entity.FunctionalCurrency)
            {
                var parsed = LedgerMoney.ParseRate(input_.ExchangeRate, out var rateError);
                if (parsed is null) { errors.AddOnce($"{path}.exchangeRate", $"Enter the {code} → {entity.FunctionalCurrency} rate. {rateError}"); continue; }
                rate = parsed.Value;
                rateSource = Text(input_.RateSource, 2, 100, errors, $"{path}.rateSource", true);
                rateDate = input_.RateDate ?? entry.EntryDate;
            }
            var converted = LedgerMoney.TryConvert(amount.Value, currency.MinorUnits, rate, functionalUnits);
            if (converted is not { } functional) { errors.AddOnce($"{path}.exchangeRate", $"The amount is too large in {entity.FunctionalCurrency}."); continue; }
            if (functional <= 0) { errors.AddOnce($"{path}.exchangeRate", "The amount rounds to zero in the functional currency."); continue; }

            result.Add(new LedgerJournalLine
            {
                LineNumber = i + 1, AccountId = account.Id, Description = Text(input_.Description, 0, 300, errors, $"{path}.description", false),
                DebitMinor = hasDebit ? amount.Value : 0, CreditMinor = hasDebit ? 0 : amount.Value, Currency = code,
                ExchangeRate = rate, RateSource = rateSource, RateDate = rateDate,
                FunctionalDebitMinor = hasDebit ? functional : 0, FunctionalCreditMinor = hasDebit ? 0 : functional
            });
        }
        if (errors.Count > 0) throw CmsException.Invalid("Check the journal entry.", errors);

        if (replacing is not null)
        {
            _db.LedgerJournalLines.RemoveRange(replacing);
            entry.Lines.Clear();
        }
        foreach (var line in result)
        {
            line.EntryId = entry.Id;
            entry.Lines.Add(line);
            if (replacing is not null) _db.LedgerJournalLines.Add(line);
        }
    }

    private async Task<LedgerEntryDto> ToDtoAsync(LegalEntity entity, LedgerJournalEntry e, CancellationToken ct)
    {
        var units = await UnitsAsync(ct);
        var fu = units.GetValueOrDefault(entity.FunctionalCurrency, 2);
        var accountIds = e.Lines.Select(l => l.AccountId).Distinct().ToList();
        var accounts = await _db.LedgerAccounts.AsNoTracking().Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, ct);
        var lines = e.Lines.OrderBy(l => l.LineNumber).Select(l =>
        {
            var lu = units.GetValueOrDefault(l.Currency, 2);
            var account = accounts.GetValueOrDefault(l.AccountId);
            return new LedgerLineDto(l.LineNumber, l.AccountId, account?.Code ?? "?", account?.Name ?? "Unknown account", l.Description,
                l.DebitMinor, l.CreditMinor, l.DebitMinor > 0 ? LedgerMoney.Format(l.DebitMinor, lu) : "", l.CreditMinor > 0 ? LedgerMoney.Format(l.CreditMinor, lu) : "",
                l.Currency, LedgerMoney.FormatRate(l.ExchangeRate), l.RateSource, l.RateDate, l.FunctionalDebitMinor, l.FunctionalCreditMinor,
                l.FunctionalDebitMinor > 0 ? LedgerMoney.Format(l.FunctionalDebitMinor, fu) : "", l.FunctionalCreditMinor > 0 ? LedgerMoney.Format(l.FunctionalCreditMinor, fu) : "");
        }).ToList();
        var debit = e.Lines.Sum(l => l.FunctionalDebitMinor);
        var credit = e.Lines.Sum(l => l.FunctionalCreditMinor);
        var totals = new LedgerEntryTotalsDto(debit, credit, LedgerMoney.Format(debit, fu), LedgerMoney.Format(credit, fu),
            LedgerMoney.Format(debit - credit, fu), debit == credit && debit > 0);

        long? reversalOfNumber = e.ReversalOfId is { } of
            ? await _db.LedgerJournalEntries.AsNoTracking().Where(x => x.Id == of).Select(x => x.Number).FirstOrDefaultAsync(ct)
            : null;
        var reversedBy = await _db.LedgerJournalEntries.AsNoTracking().Where(x => x.ReversalOfId == e.Id && x.Status == LedgerEntryStatuses.Posted)
            .Select(x => new { x.Id, x.Number }).FirstOrDefaultAsync(ct);
        var period = e.PeriodId is { } pid ? await _db.LedgerPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == pid, ct) : null;

        var resource = LedgerResources.Entity(entity.Key);
        var isDraft = e.Status == LedgerEntryStatuses.Draft;
        var canPublish = await _access.CanAsync(resource, CmsActions.Publish, ct);
        var askPublish = !canPublish && await _access.CanRequestAsync(resource, CmsActions.Publish, ct);
        var reversible = !isDraft && e.ReversalOfId is null && reversedBy is null;
        var needs = new List<string>();
        if (askPublish && (isDraft || reversible)) needs.Add(CmsActions.Publish);
        var access = new LedgerEntryAccessDto(isDraft && await _access.CanAsync(resource, CmsActions.Update, ct),
            isDraft && canPublish, reversible && canPublish, needs);

        return new LedgerEntryDto(e.Id, entity.Key, e.Number, e.EntryDate, e.Status, e.Description, e.Reference, e.SourceType, e.SourceId,
            e.ReversalOfId, reversalOfNumber, reversedBy?.Id, reversedBy?.Number, entity.FunctionalCurrency, lines, totals,
            period is null ? null : Label(period), e.PostedAtUtc, e.CreatedAtUtc, e.UpdatedAtUtc, access);
    }

    private static object Snapshot(LedgerJournalEntry e) => new
    {
        e.Number, entryDate = e.EntryDate.ToString("yyyy-MM-dd"), e.Status, e.Description, e.Reference, e.SourceType, e.SourceId, e.ReversalOfId,
        lines = e.Lines.OrderBy(l => l.LineNumber).Select(l => new
        {
            l.LineNumber, l.AccountId, l.DebitMinor, l.CreditMinor, l.Currency, rate = LedgerMoney.FormatRate(l.ExchangeRate), l.RateSource,
            l.FunctionalDebitMinor, l.FunctionalCreditMinor
        })
    };

    // ---------------------------------------------------------------- Reports

    /// <summary>
    /// Debits and credits per account of posted entries, in the functional currency, dated up to <paramref name="to"/>
    /// (and from <paramref name="from"/> when given). Totals must be equal; the response says whether they are.
    /// </summary>
    public async Task<LedgerTrialBalanceDto> TrialBalanceAsync(string entityKey, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Read, ct);
        var until = to ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var lines = _db.LedgerJournalLines.AsNoTracking()
            .Where(l => l.Entry.LegalEntityId == entity.Id && l.Entry.Status == LedgerEntryStatuses.Posted && l.Entry.EntryDate <= until);
        if (from is { } f) lines = lines.Where(l => l.Entry.EntryDate >= f);
        var sums = await lines.GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Debit = g.Sum(l => l.FunctionalDebitMinor), Credit = g.Sum(l => l.FunctionalCreditMinor) })
            .ToListAsync(ct);
        var entryCount = await lines.Select(l => l.EntryId).Distinct().CountAsync(ct);
        var accounts = await _db.LedgerAccounts.AsNoTracking().Where(a => a.LegalEntityId == entity.Id).ToDictionaryAsync(a => a.Id, ct);
        var fu = (await UnitsAsync(ct)).GetValueOrDefault(entity.FunctionalCurrency, 2);
        var rows = sums.Where(s => accounts.ContainsKey(s.AccountId)).Select(s =>
        {
            var a = accounts[s.AccountId];
            return new LedgerTrialBalanceRowDto(a.Id, a.Code, a.Name, a.Type, s.Debit, s.Credit, LedgerMoney.Format(s.Debit, fu),
                LedgerMoney.Format(s.Credit, fu), s.Debit - s.Credit, LedgerMoney.Format(s.Debit - s.Credit, fu));
        }).OrderBy(r => r.Code, StringComparer.Ordinal).ToList();
        var td = rows.Sum(r => r.DebitMinor);
        var tc = rows.Sum(r => r.CreditMinor);
        return new LedgerTrialBalanceDto(entity.Key, entity.FunctionalCurrency, from, until, rows, td, tc,
            LedgerMoney.Format(td, fu), LedgerMoney.Format(tc, fu), td == tc, entryCount);
    }

    /// <summary>Posted lines of one account with a running balance (debit minus credit) in the functional currency.</summary>
    public async Task<LedgerAccountStatementDto> AccountStatementAsync(string entityKey, Guid accountId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var entity = await LoadEntityAsync(entityKey, CmsActions.Read, ct);
        var account = await _db.LedgerAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == accountId && a.LegalEntityId == entity.Id, ct)
                      ?? throw CmsException.NotFound("The account");
        var until = to ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var posted = _db.LedgerJournalLines.AsNoTracking()
            .Where(l => l.AccountId == account.Id && l.Entry.Status == LedgerEntryStatuses.Posted && l.Entry.EntryDate <= until);
        long opening = 0;
        if (from is { } f)
        {
            opening = await posted.Where(l => l.Entry.EntryDate < f).SumAsync(l => l.FunctionalDebitMinor - l.FunctionalCreditMinor, ct);
            posted = posted.Where(l => l.Entry.EntryDate >= f);
        }
        var rows = await posted.OrderBy(l => l.Entry.EntryDate).ThenBy(l => l.Entry.Number).ThenBy(l => l.LineNumber)
            .Take(StatementLimit + 1)
            .Select(l => new
            {
                l.EntryId, Number = l.Entry.Number ?? 0, l.Entry.EntryDate, EntryDescription = l.Entry.Description, l.Description, l.Entry.Reference,
                l.FunctionalDebitMinor, l.FunctionalCreditMinor, l.DebitMinor, l.CreditMinor, l.Currency
            }).ToListAsync(ct);
        var truncated = rows.Count > StatementLimit;
        if (truncated) rows = rows.Take(StatementLimit).ToList();
        var units = await UnitsAsync(ct);
        var fu = units.GetValueOrDefault(entity.FunctionalCurrency, 2);
        var balance = opening;
        var result = new List<LedgerAccountLineDto>();
        foreach (var r in rows)
        {
            balance += r.FunctionalDebitMinor - r.FunctionalCreditMinor;
            var lu = units.GetValueOrDefault(r.Currency, 2);
            result.Add(new LedgerAccountLineDto(r.EntryId, r.Number, r.EntryDate, r.EntryDescription, r.Description, r.Reference,
                r.FunctionalDebitMinor > 0 ? LedgerMoney.Format(r.FunctionalDebitMinor, fu) : "",
                r.FunctionalCreditMinor > 0 ? LedgerMoney.Format(r.FunctionalCreditMinor, fu) : "",
                LedgerMoney.Format(balance, fu), balance,
                LedgerMoney.Format(r.DebitMinor > 0 ? r.DebitMinor : -r.CreditMinor, lu), r.Currency));
        }
        var used = await _db.LedgerJournalLines.AnyAsync(l => l.AccountId == account.Id, ct);
        return new LedgerAccountStatementDto(ToDto(account, used), entity.FunctionalCurrency, from, until, LedgerMoney.Format(opening, fu), opening,
            result, LedgerMoney.Format(balance, fu), balance, truncated);
    }

    private static string? Text(string? input, int min, int max, CmsValidationErrors errors, string field, bool required) =>
        Legal.LegalCodes.Text(input, min, max, errors, field, required);
}
