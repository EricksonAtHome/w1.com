using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Events;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Brokerage;

/// <summary>
/// Running the brokerage: the instrument list and simulated prices (<c>brokerage-instruments</c>), the settings and kill
/// switch (<c>brokerage-settings</c>), reconciliation of the client ledger against the broker's record and corrections
/// (<c>brokerage-reconciliation</c>). A correction moves a customer's cash, so it is carried out only through an
/// approval request that someone else approves.
/// </summary>
public sealed partial class BrokerageAdminService
{
    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;
    private readonly BrokerageMarket _market;
    private readonly BrokerageLedger _ledger;
    private readonly BrokerAdapters _adapters;
    private readonly BrokerageOrderService _orders;

    public BrokerageAdminService(IApplicationDbContext db, CmsAccessService access, BrokerageMarket market, BrokerageLedger ledger,
        BrokerAdapters adapters, BrokerageOrderService orders)
    {
        _db = db;
        _access = access;
        _market = market;
        _ledger = ledger;
        _adapters = adapters;
        _orders = orders;
    }

    [GeneratedRegex("^[A-Z0-9][A-Z0-9.\\-]{0,11}$")]
    private static partial Regex SymbolPattern();

    [GeneratedRegex("^[A-Z]{4}$")]
    private static partial Regex MicPattern();

    [GeneratedRegex("^[A-Z]{2}[A-Z0-9]{9}[0-9]$")]
    private static partial Regex IsinPattern();

    // ------------------------------------------------------------------ market data (anyone)

    public async Task<List<InstrumentDto>> InstrumentsAsync(string? query, bool includeDelisted, CancellationToken ct)
    {
        if (includeDelisted)
        {
            _access.RequireUserId();
            await _access.RequireAsync(BrokerageResources.Instruments, CmsActions.Read, ct);
        }
        var instruments = _db.BrokerageInstruments.AsNoTracking();
        if (!includeDelisted) instruments = instruments.Where(i => i.Status != InstrumentStatuses.Delisted);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim().ToLowerInvariant();
            instruments = instruments.Where(i => i.Symbol.ToLower().Contains(term) || i.Name.ToLower().Contains(term));
        }
        var rows = await instruments.OrderBy(i => i.Symbol).Take(500).ToListAsync(ct);
        var quotes = await _market.QuotesAsync(rows.Select(i => i.Id).ToList(), ct);
        return rows.Select(i => ToDto(i, quotes.GetValueOrDefault(i.Id))).ToList();
    }

    public async Task<InstrumentDetailDto> InstrumentAsync(string symbol, int days, CancellationToken ct)
    {
        var key = (symbol ?? string.Empty).Trim().ToUpperInvariant();
        var instrument = await _db.BrokerageInstruments.AsNoTracking().FirstOrDefaultAsync(i => i.Symbol == key && i.Status != InstrumentStatuses.Delisted, ct)
            ?? throw CmsException.NotFound("The instrument");
        var quote = await _market.QuoteAsync(instrument.Id, ct);
        var bars = await _market.BarsAsync(instrument.Id, days, ct);
        var year = await _market.BarsAsync(instrument.Id, BrokerageMarket.HistoryDays, ct);
        return new InstrumentDetailDto(ToDto(instrument, quote), bars, year.Count == 0 ? null : year.Max(b => b.High), year.Count == 0 ? null : year.Min(b => b.Low),
            year.Count == 0 ? null : (long)year.Average(b => b.Volume));
    }

    // ------------------------------------------------------------------ instruments (staff)

    public async Task<InstrumentDto> CreateInstrumentAsync(InstrumentInput input, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(BrokerageResources.Instruments, CmsActions.Create, ct);
        var errors = new CmsValidationErrors();
        var symbol = (input.Symbol ?? string.Empty).Trim().ToUpperInvariant();
        if (!SymbolPattern().IsMatch(symbol)) errors.AddOnce("symbol", "Use 1 to 12 capital letters, digits, dots or dashes.");
        var exchange = (input.Exchange ?? string.Empty).Trim().ToUpperInvariant();
        if (!MicPattern().IsMatch(exchange)) errors.AddOnce("exchange", "Use the four-letter market identifier code, such as XNAS.");
        else if (await _db.BrokerageInstruments.IgnoreQueryFilters().AnyAsync(i => i.Symbol == symbol, ct)) errors.AddOnce("symbol", "This symbol is already in the list.");
        var instrument = new BrokerageInstrument { Symbol = symbol, Exchange = exchange, CreatedById = _access.Context.UserId };
        Apply(instrument, input, errors, creating: true);
        var start = input.StartPrice ?? 0;
        if (start <= 0) errors.AddOnce("startPrice", "Give a starting price for the simulated history.");
        if (errors.Count > 0) throw CmsException.Invalid("Check the instrument.", errors);
        _db.BrokerageInstruments.Add(instrument);
        BrokerageMarket.AddHistory(_db, instrument, BrokerageMath.RoundToTick(start, instrument.PriceTick), DateOnly.FromDateTime(DateTime.UtcNow));
        CmsAudit.Add(_db, _access.Context, "brokerage.instrument.create", "brokerage-instrument", instrument.Id.ToString(), new { symbol },
            after: Snapshot(instrument));
        await _db.SaveChangesAsync(ct);
        return ToDto(instrument, await _market.QuoteAsync(instrument.Id, ct));
    }

    public async Task<InstrumentDto> UpdateInstrumentAsync(string symbol, InstrumentInput input, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(BrokerageResources.Instruments, CmsActions.Update, ct);
        var instrument = await LoadInstrumentAsync(symbol, ct);
        var before = Snapshot(instrument);
        var errors = new CmsValidationErrors();
        if (input.Symbol is not null && input.Symbol.Trim().ToUpperInvariant() != instrument.Symbol) errors.AddOnce("symbol", "The symbol can't change; add a new instrument instead.");
        if (input.Exchange is not null && input.Exchange.Trim().ToUpperInvariant() != instrument.Exchange) errors.AddOnce("exchange", "The exchange can't change.");
        var hadOrders = await _db.BrokerageOrders.AnyAsync(o => o.InstrumentId == instrument.Id, ct);
        if (hadOrders && input.Currency is not null && input.Currency.Trim().ToUpperInvariant() != instrument.Currency)
            errors.AddOnce("currency", "The currency can't change once the instrument was traded.");
        if (hadOrders && input.QuantityDecimals is { } d && d < instrument.QuantityDecimals)
            errors.AddOnce("quantityDecimals", "Fewer decimals would make existing positions invalid.");
        Apply(instrument, input, errors, creating: false);
        if (errors.Count > 0) throw CmsException.Invalid("Check the instrument.", errors);
        instrument.UpdatedById = _access.Context.UserId;
        CmsAudit.Add(_db, _access.Context, "brokerage.instrument.update", "brokerage-instrument", instrument.Id.ToString(), new { instrument.Symbol },
            before: before, after: Snapshot(instrument));
        await _db.SaveChangesAsync(ct);
        // Halting stops new fills; delisting closes nothing by itself, staff cancel the open orders.
        if (instrument.Status == InstrumentStatuses.Active) await _orders.EvaluateInstrumentAsync(instrument.Id, ct);
        return ToDto(instrument, await _market.QuoteAsync(instrument.Id, ct));
    }

    private void Apply(BrokerageInstrument instrument, InstrumentInput input, CmsValidationErrors errors, bool creating)
    {
        if (creating || input.Name is not null)
        {
            var name = (input.Name ?? string.Empty).Trim();
            if (name.Length is < 2 or > 120) errors.AddOnce("name", "Use 2 to 120 characters.");
            else instrument.Name = name;
        }
        if (creating || input.Kind is not null)
        {
            var kind = (input.Kind ?? InstrumentKinds.Stock).Trim().ToLowerInvariant();
            if (!InstrumentKinds.All.Contains(kind)) errors.AddOnce("kind", "Choose stock or ETF.");
            else instrument.Kind = kind;
        }
        if (creating || input.Currency is not null)
        {
            var currency = (input.Currency ?? "USD").Trim().ToUpperInvariant();
            if (currency != "USD") errors.AddOnce("currency", "The practice brokerage trades in USD only for now.");
            else instrument.Currency = currency;
        }
        if (input.Isin is not null)
        {
            var isin = input.Isin.Trim().ToUpperInvariant();
            if (isin.Length == 0) instrument.Isin = null;
            else if (!IsinPattern().IsMatch(isin)) errors.AddOnce("isin", "Use the 12-character ISIN.");
            else instrument.Isin = isin;
        }
        if (input.Sector is not null)
        {
            var sector = input.Sector.Trim();
            if (sector.Length > 60) errors.AddOnce("sector", "Use at most 60 characters.");
            else instrument.Sector = sector.Length == 0 ? null : sector;
        }
        if (input.QuantityDecimals is { } decimals)
        {
            if (decimals is < 0 or > BrokerageMath.MaxQuantityDecimals) errors.AddOnce("quantityDecimals", $"Use 0 (whole shares) to {BrokerageMath.MaxQuantityDecimals}.");
            else instrument.QuantityDecimals = decimals;
        }
        if (input.PriceTick is { } tick)
        {
            if (tick is <= 0 or > 1) errors.AddOnce("priceTick", "Use a step above 0 and at most 1, such as 0.01.");
            else instrument.PriceTick = tick;
        }
        if (input.Status is not null)
        {
            var status = input.Status.Trim().ToLowerInvariant();
            if (!InstrumentStatuses.All.Contains(status)) errors.AddOnce("status", "Choose active, halted or delisted.");
            else instrument.Status = status;
        }
        if (input.SimulationBehaviour is not null)
        {
            var behaviour = input.SimulationBehaviour.Trim().ToLowerInvariant();
            if (!SimulationBehaviours.All.Contains(behaviour)) errors.AddOnce("simulationBehaviour", "Choose fill, partial or reject.");
            else instrument.SimulationBehaviour = behaviour;
        }
    }

    /// <summary>Sets a simulated price by hand (to test limit and stop orders) and works the open orders at it.</summary>
    public async Task<InstrumentDto> SetPriceAsync(string symbol, SetPriceInput input, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(BrokerageResources.Instruments, CmsActions.Update, ct);
        var instrument = await LoadInstrumentAsync(symbol, ct);
        if (input.Price is not { } price || price <= 0) throw CmsException.Invalid("Check the price.", new { price = "Enter a price above zero." });
        if (!BrokerageMath.OnTick(price, instrument.PriceTick)) throw CmsException.Invalid("Check the price.", new { price = $"Use steps of {BrokerageMath.Plain(instrument.PriceTick)}." });
        var before = await _market.QuoteAsync(instrument.Id, ct);
        await _market.RecordPriceAsync(instrument, price, BrokerageMarket.ManualSource, _access.Context.UserId, ct);
        CmsAudit.Add(_db, _access.Context, "brokerage.price.set", "brokerage-instrument", instrument.Id.ToString(), new { instrument.Symbol },
            before: new { price = before?.Price }, after: new { price });
        await _db.SaveChangesAsync(ct);
        await _orders.EvaluateInstrumentAsync(instrument.Id, ct);
        return ToDto(instrument, await _market.QuoteAsync(instrument.Id, ct));
    }

    /// <summary>Moves every active instrument once, as the market worker does, and works the open orders.</summary>
    public async Task<int> StepMarketAsync(CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(BrokerageResources.Instruments, CmsActions.Update, ct);
        return await StepAsync(_db, _market, _orders, Random.Shared, ct);
    }

    /// <summary>One market step: new prices, expiry of old day orders, and the open orders worked at the new prices.</summary>
    public static async Task<int> StepAsync(IApplicationDbContext db, BrokerageMarket market, BrokerageOrderService orders, Random random, CancellationToken ct)
    {
        var moved = await market.StepAsync(random, ct);
        await db.SaveChangesAsync(ct);
        await orders.ExpireAsync(DateOnly.FromDateTime(DateTime.UtcNow), ct);
        var withOrders = await db.BrokerageOrders.AsNoTracking().Where(o => OrderStatuses.Open.Contains(o.Status)).Select(o => o.InstrumentId).Distinct().ToListAsync(ct);
        foreach (var id in withOrders) await orders.EvaluateInstrumentAsync(id, ct);
        return moved.Count;
    }

    // ------------------------------------------------------------------ settings

    public async Task<SettingsDto> SettingsAsync(CancellationToken ct)
    {
        _access.RequireUserId();
        if (!await _access.CanAsync(BrokerageResources.Settings, CmsActions.Read, ct) && !await AnyBrokerageReadAsync(ct))
            await _access.RequireAsync(BrokerageResources.Settings, CmsActions.Read, ct);
        return ToDto(await _orders.SettingsAsync(ct));
    }

    public async Task<SettingsDto> UpdateSettingsAsync(SettingsInput input, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(BrokerageResources.Settings, CmsActions.Manage, ct);
        var settings = await _db.BrokerageSettings.OrderBy(s => s.CreatedAtUtc).FirstOrDefaultAsync(ct) ?? throw CmsException.NotFound("The brokerage settings");
        if (input.Version is { } version && version != settings.Version)
            throw CmsException.Conflict("STALE_VERSION", "Someone else changed the settings. Reload and try again.");
        var before = Snapshot(settings);
        var errors = new CmsValidationErrors();
        if (input.TradingEnabled is { } enabled) settings.TradingEnabled = enabled;
        if (input.MaxOrderValue is { } maxOrder)
        {
            if (maxOrder is < 1 or > 10_000_000) errors.AddOnce("maxOrderValue", "Use 1 to 10,000,000.");
            else settings.MaxOrderValueMinor = BrokerageMath.ToMinor(maxOrder);
        }
        if (input.MaxOpenOrders is { } maxOpen)
        {
            if (maxOpen is < 1 or > 1000) errors.AddOnce("maxOpenOrders", "Use 1 to 1,000.");
            else settings.MaxOpenOrders = maxOpen;
        }
        if (input.MaxSimulatedDeposits is { } maxDeposits)
        {
            if (maxDeposits is < 0 or > 100_000_000) errors.AddOnce("maxSimulatedDeposits", "Use 0 to 100,000,000.");
            else settings.MaxSimulatedDepositsMinor = BrokerageMath.ToMinor(maxDeposits);
        }
        if (input.FeeBasisPoints is { } bps)
        {
            if (bps is < 0 or > 500) errors.AddOnce("feeBasisPoints", "Use 0 to 500 basis points (5%).");
            else settings.FeeBasisPoints = bps;
        }
        if (input.FeeMinimum is { } minimum)
        {
            if (minimum is < 0 or > 1000 || !BrokerageMath.HasAtMostDecimals(minimum, BrokerageMath.MinorUnits)) errors.AddOnce("feeMinimum", "Use 0 to 1,000 with at most two decimals.");
            else settings.FeeMinimumMinor = BrokerageMath.ToMinor(minimum);
        }
        if (errors.Count > 0) throw CmsException.Invalid("Check the settings.", errors);
        settings.UpdatedById = _access.Context.UserId;
        settings.Version++;
        CmsAudit.Add(_db, _access.Context, before.TradingEnabled != settings.TradingEnabled
                ? (settings.TradingEnabled ? "brokerage.trading.resume" : "brokerage.trading.pause") : "brokerage.settings.update",
            "brokerage-settings", settings.Id.ToString(), null, before: before, after: Snapshot(settings));
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw CmsException.Conflict("STALE_VERSION", "Someone else changed the settings. Reload and try again."); }
        return ToDto(settings);
    }

    // ------------------------------------------------------------------ overview

    public async Task<BrokerageOverviewDto> OverviewAsync(CancellationToken ct)
    {
        _access.RequireUserId();
        if (!await AnyBrokerageReadAsync(ct)) throw CmsException.Forbidden();
        var today = DateTime.UtcNow.Date;
        var settings = await _orders.SettingsAsync(ct);
        var executionsToday = _db.BrokerageExecutions.AsNoTracking().Where(x => x.ExecutedAtUtc >= today);
        var lastRun = await _db.BrokerageReconciliationRuns.AsNoTracking().OrderByDescending(r => r.CreatedAtUtc).Select(r => (DateTime?)r.CreatedAtUtc).FirstOrDefaultAsync(ct);
        return new BrokerageOverviewDto(
            await _db.BrokerageAccounts.CountAsync(ct),
            await _db.BrokerageAccounts.CountAsync(a => a.Status == AccountStatuses.Active, ct),
            await _db.BrokerageOrders.CountAsync(o => OrderStatuses.Open.Contains(o.Status), ct),
            await _db.BrokerageOrders.CountAsync(o => o.CreatedAtUtc >= today, ct),
            await executionsToday.CountAsync(ct),
            BrokerageMath.Money(await executionsToday.Where(x => x.Currency == settings.Currency).SumAsync(x => x.ValueMinor, ct), settings.Currency),
            await _db.BrokerageOrders.CountAsync(o => o.CreatedAtUtc >= today && o.Status == OrderStatuses.Rejected, ct),
            await _db.BrokerageReconciliationBreaks.CountAsync(b => b.Status == "open", ct),
            settings.TradingEnabled, BrokerageModes.Simulation, lastRun is { } l ? DateTime.SpecifyKind(l, DateTimeKind.Utc) : null);
    }

    /// <summary>What the signed-in staff member may do in the brokerage, so pages show only the actions the API allows.</summary>
    public async Task<BrokerageAccessDto> AccessAsync(CancellationToken ct)
    {
        _access.RequireUserId();
        async Task<bool> Can(string resource, string action) => await _access.CanAsync(resource, action, ct);
        var access = new BrokerageAccessDto(
            await Can(BrokerageResources.Accounts, CmsActions.Read), await Can(BrokerageResources.Accounts, CmsActions.Update),
            await Can(BrokerageResources.Orders, CmsActions.Read), await Can(BrokerageResources.Orders, CmsActions.Update),
            await Can(BrokerageResources.Instruments, CmsActions.Read), await Can(BrokerageResources.Instruments, CmsActions.Create),
            await Can(BrokerageResources.Instruments, CmsActions.Update),
            await Can(BrokerageResources.Reconciliation, CmsActions.Read), await Can(BrokerageResources.Reconciliation, CmsActions.Create),
            await Can(BrokerageResources.Reconciliation, CmsActions.Update),
            await _access.CanRequestAsync(BrokerageResources.Reconciliation, CmsActions.Publish, ct),
            await Can(BrokerageResources.Settings, CmsActions.Read), await Can(BrokerageResources.Settings, CmsActions.Manage));
        if (!access.Any) throw CmsException.Forbidden();
        return access;
    }

    private async Task<bool> AnyBrokerageReadAsync(CancellationToken ct)
    {
        foreach (var resource in new[] { BrokerageResources.Accounts, BrokerageResources.Orders, BrokerageResources.Instruments, BrokerageResources.Reconciliation, BrokerageResources.Settings })
            if (await _access.CanAsync(resource, CmsActions.Read, ct)) return true;
        return false;
    }

    // ------------------------------------------------------------------ reconciliation

    public async Task<ReconciliationDto> ReconciliationAsync(CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(BrokerageResources.Reconciliation, CmsActions.Read, ct);
        var runs = await _db.BrokerageReconciliationRuns.AsNoTracking().OrderByDescending(r => r.CreatedAtUtc).Take(20).ToListAsync(ct);
        var breaks = await _db.BrokerageReconciliationBreaks.AsNoTracking().Where(b => b.Status == "open").OrderByDescending(b => b.CreatedAtUtc).Take(200).ToListAsync(ct);
        return new ReconciliationDto(runs.Count == 0 ? null : ToDto(runs[0]), await ToDtosAsync(breaks, ct), runs.Select(ToDto).ToList());
    }

    /// <summary>
    /// Compares every account's cash and securities in the client ledger with what the broker holds for it. Each
    /// difference becomes an open break; the run itself changes no balance.
    /// </summary>
    public async Task<ReconciliationDto> RunReconciliationAsync(CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(BrokerageResources.Reconciliation, CmsActions.Create, ct);
        var adapter = _adapters.Default;
        var accounts = await _db.BrokerageAccounts.AsNoTracking().Select(a => new { a.Id, a.Number }).ToListAsync(ct);
        var snapshots = await adapter.SnapshotsAsync(accounts.Select(a => a.Number).ToList(), ct);
        var cash = await _db.BrokerageLedgerLines.AsNoTracking().Where(l => l.AccountId != null && l.Book == LedgerBooks.Cash)
            .GroupBy(l => new { l.AccountId, l.Currency }).Select(g => new { g.Key.AccountId, g.Key.Currency, Sum = g.Sum(l => l.CashMinor) }).ToListAsync(ct);
        var shares = await _db.BrokerageLedgerLines.AsNoTracking().Where(l => l.AccountId != null && l.Book == LedgerBooks.Securities)
            .GroupBy(l => new { l.AccountId, l.InstrumentId, l.Currency }).Select(g => new { g.Key.AccountId, g.Key.InstrumentId, g.Key.Currency, Sum = g.Sum(l => l.Quantity) }).ToListAsync(ct);
        var instruments = await _db.BrokerageInstruments.AsNoTracking().ToDictionaryAsync(i => i.Id, ct);
        var bySymbol = instruments.Values.ToDictionary(i => i.Symbol, i => i);

        var run = new BrokerageReconciliationRun { Adapter = adapter.Key, AccountsChecked = accounts.Count, StartedById = _access.Context.UserId };
        _db.BrokerageReconciliationRuns.Add(run);
        foreach (var account in accounts)
        {
            var snapshot = snapshots.GetValueOrDefault(account.Number) ?? new BrokerAccountSnapshot(new(), new());
            var ledgerCash = cash.Where(c => c.AccountId == account.Id).ToDictionary(c => c.Currency, c => c.Sum);
            foreach (var currency in ledgerCash.Keys.Union(snapshot.Cash.Keys))
            {
                var ours = ledgerCash.GetValueOrDefault(currency);
                var theirs = snapshot.Cash.GetValueOrDefault(currency);
                if (ours != theirs)
                    _db.BrokerageReconciliationBreaks.Add(new BrokerageReconciliationBreak
                    {
                        RunId = run.Id, AccountId = account.Id, Book = LedgerBooks.Cash, Currency = currency, LedgerCashMinor = ours, BrokerCashMinor = theirs
                    });
            }
            var ledgerShares = shares.Where(s => s.AccountId == account.Id && s.InstrumentId != null)
                .ToDictionary(s => instruments[s.InstrumentId!.Value].Symbol, s => (s.Sum, s.Currency));
            foreach (var symbol in ledgerShares.Keys.Union(snapshot.Positions.Keys))
            {
                var ours = ledgerShares.TryGetValue(symbol, out var o) ? o.Sum : 0;
                var theirs = snapshot.Positions.GetValueOrDefault(symbol);
                if (ours != theirs)
                    _db.BrokerageReconciliationBreaks.Add(new BrokerageReconciliationBreak
                    {
                        RunId = run.Id, AccountId = account.Id, Book = LedgerBooks.Securities,
                        Currency = ledgerShares.TryGetValue(symbol, out var c) ? c.Currency : bySymbol.GetValueOrDefault(symbol)?.Currency ?? "USD",
                        InstrumentId = bySymbol.GetValueOrDefault(symbol)?.Id, LedgerQuantity = ours, BrokerQuantity = theirs
                    });
            }
        }
        run.BreaksFound = _db.BrokerageReconciliationBreaks.Local.Count(b => b.RunId == run.Id);
        CmsAudit.Add(_db, _access.Context, "brokerage.reconciliation.run", "brokerage-reconciliation", run.Id.ToString(),
            new { run.AccountsChecked, run.BreaksFound });
        await _db.SaveChangesAsync(ct);
        return await ReconciliationAsync(ct);
    }

    public async Task<ReconciliationBreakDto> ResolveBreakAsync(Guid id, ResolveBreakInput input, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(BrokerageResources.Reconciliation, CmsActions.Update, ct);
        var item = await _db.BrokerageReconciliationBreaks.FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw CmsException.NotFound("The difference");
        if (item.Status != "open") throw CmsException.Conflict("ALREADY_RESOLVED", "This difference was already resolved.");
        var resolution = (input.Resolution ?? string.Empty).Trim();
        if (resolution.Length is < 5 or > 1000) throw CmsException.Invalid("Explain the resolution.", new { resolution = "Use 5 to 1,000 characters." });
        item.Status = "resolved";
        item.Resolution = resolution;
        item.ResolvedById = _access.Context.UserId;
        item.ResolvedAtUtc = DateTime.UtcNow;
        CmsAudit.Add(_db, _access.Context, "brokerage.reconciliation.resolve", "brokerage-reconciliation", item.Id.ToString(), new { item.Book, item.Currency },
            after: new { item.Status, item.Resolution });
        await _db.SaveChangesAsync(ct);
        return (await ToDtosAsync(new List<BrokerageReconciliationBreak> { item }, ct))[0];
    }

    // ------------------------------------------------------------------ corrections (through approval only)

    public sealed record CorrectionInput(Guid AccountId, long AmountMinor, string Currency, string Reason, Guid? BreakId);

    public static CorrectionInput ParseCorrection(System.Text.Json.Nodes.JsonObject input)
    {
        var errors = new CmsValidationErrors();
        Guid accountId = Guid.Empty;
        if (input["account"] is not System.Text.Json.Nodes.JsonValue av || !av.TryGetValue<string>(out var a) || !Guid.TryParse(a, out accountId))
            errors.AddOnce("account", "Name the account.");
        decimal amount = 0;
        if (input["amount"] is not System.Text.Json.Nodes.JsonValue mv || !(mv.TryGetValue<decimal>(out amount) || (mv.TryGetValue<string>(out var ms) && decimal.TryParse(ms, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out amount))))
            errors.AddOnce("amount", "Give the amount: positive adds cash, negative takes it away.");
        else if (amount == 0 || !BrokerageMath.HasAtMostDecimals(amount, BrokerageMath.MinorUnits) || Math.Abs(amount) > 1_000_000)
            errors.AddOnce("amount", "Use a non-zero amount up to 1,000,000 with at most two decimals.");
        var currency = input["currency"] is System.Text.Json.Nodes.JsonValue cv && cv.TryGetValue<string>(out var c) ? c.Trim().ToUpperInvariant() : "USD";
        var reason = input["reason"] is System.Text.Json.Nodes.JsonValue rv && rv.TryGetValue<string>(out var r) ? r.Trim() : string.Empty;
        if (reason.Length is < 10 or > 300) errors.AddOnce("reason", "Explain the correction in 10 to 300 characters.");
        Guid? breakId = input["break"] is System.Text.Json.Nodes.JsonValue bv && bv.TryGetValue<string>(out var b) && Guid.TryParse(b, out var bid) ? bid : null;
        if (errors.Count > 0) throw CmsException.Invalid("Check the correction.", errors);
        return new CorrectionInput(accountId, BrokerageMath.ToMinor(amount), currency, reason, breakId);
    }

    public async Task<CmsApprovalPlan> PlanCorrectionAsync(CorrectionInput input, CancellationToken ct)
    {
        _access.RequireUserId();
        if (!await _access.CanRequestAsync(BrokerageResources.Reconciliation, CmsActions.Publish, ct)) throw CmsException.Forbidden();
        var account = await _db.BrokerageAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == input.AccountId, ct) ?? throw CmsException.NotFound("The account");
        if (input.Currency != account.BaseCurrency) throw CmsException.Invalid("Check the correction.", new { currency = $"This account holds {account.BaseCurrency}." });
        var cash = await _ledger.CashAsync(account.Id, input.Currency, ct);
        if (cash + input.AmountMinor < 0) throw CmsException.Invalid("Check the correction.", new { amount = "The account's cash can't go below zero." });
        var sign = input.AmountMinor > 0 ? "+" : "−";
        return new CmsApprovalPlan(BrokerageResources.Reconciliation, CmsActions.Publish,
            $"Correct the cash of practice account {account.Number}",
            $"{sign}{BrokerageMath.FromMinor(Math.Abs(input.AmountMinor)):N2} {input.Currency}: {input.Reason}",
            new { cash = BrokerageMath.FromMinor(cash) }, new { cash = BrokerageMath.FromMinor(cash + input.AmountMinor) });
    }

    /// <summary>Posts a correction entry. Runs only inside an approved request.</summary>
    public async Task<(Guid EntryId, long Number)> ExecuteCorrectionAsync(CorrectionInput input, Guid requestId, CancellationToken ct)
    {
        await _access.RequireAsync(BrokerageResources.Reconciliation, CmsActions.Publish, ct);
        if (!_access.ApprovalCovers(BrokerageResources.Reconciliation, CmsActions.Publish))
            throw CmsAccessService.ApprovalRequired(BrokerageResources.Reconciliation, CmsActions.Publish);
        var account = await _db.BrokerageAccounts.FirstOrDefaultAsync(a => a.Id == input.AccountId, ct) ?? throw CmsException.NotFound("The account");
        var cash = await _ledger.CashAsync(account.Id, input.Currency, ct);
        if (cash + input.AmountMinor < 0) throw CmsException.Invalid("The account's cash can't go below zero.", new { amount = "Too large." });
        var key = $"correction:{requestId:N}";
        var entry = await _ledger.AddAsync(BrokerageEntryTypes.Correction, $"Correction: {input.Reason}", key, new List<BrokerageLedger.Line>
        {
            new(account.Id, null, LedgerBooks.Cash, input.Currency, input.AmountMinor),
            new(null, HouseAccounts.SimFunding, LedgerBooks.Cash, input.Currency, -input.AmountMinor),
        }, account.Id, null, null, _access.Context.UserId, ct);
        if (entry is null)
        {
            var existing = await _db.BrokerageLedgerEntries.AsNoTracking().FirstAsync(e => e.IdempotencyKey == key, ct);
            return (existing.Id, existing.Number);
        }
        account.Version++;
        if (input.BreakId is { } breakId && await _db.BrokerageReconciliationBreaks.FirstOrDefaultAsync(b => b.Id == breakId && b.Status == "open", ct) is { } item)
        {
            item.Status = "resolved";
            item.Resolution = $"Corrected through approval request {requestId}: {input.Reason}";
            item.ResolvedById = _access.Context.UserId;
            item.ResolvedAtUtc = DateTime.UtcNow;
        }
        CmsAudit.Add(_db, _access.Context, "brokerage.correction", "brokerage-account", account.Id.ToString(),
            new { account.Number, amountMinor = input.AmountMinor, input.Currency, input.Reason, request = requestId });
        PlatformEvents.Stage(_db, "brokerage.cash.moved", 1, new
        {
            accountId = account.Id, ledgerEntryId = entry.Id, type = BrokerageEntryTypes.Correction, currency = input.Currency, amountMinor = input.AmountMinor,
            mode = BrokerageModes.Simulation
        }, _access.Context, idempotencyKey: key);
        await _db.SaveChangesAsync(ct);
        return (entry.Id, entry.Number);
    }

    // ------------------------------------------------------------------ helpers

    private async Task<BrokerageInstrument> LoadInstrumentAsync(string symbol, CancellationToken ct)
    {
        var key = (symbol ?? string.Empty).Trim().ToUpperInvariant();
        return await _db.BrokerageInstruments.FirstOrDefaultAsync(i => i.Symbol == key, ct) ?? throw CmsException.NotFound("The instrument");
    }

    private async Task<List<ReconciliationBreakDto>> ToDtosAsync(List<BrokerageReconciliationBreak> items, CancellationToken ct)
    {
        var accountIds = items.Select(b => b.AccountId).Distinct().ToList();
        var numbers = await _db.BrokerageAccounts.AsNoTracking().Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.Number, ct);
        var instrumentIds = items.Where(b => b.InstrumentId != null).Select(b => b.InstrumentId!.Value).Distinct().ToList();
        var symbols = await _db.BrokerageInstruments.AsNoTracking().Where(i => instrumentIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Symbol, ct);
        return items.Select(b => new ReconciliationBreakDto(b.Id, b.RunId, b.AccountId, numbers.GetValueOrDefault(b.AccountId, "?"), b.Book, b.Currency,
            b.InstrumentId is { } iid ? symbols.GetValueOrDefault(iid) : null, BrokerageMath.Clean(b.LedgerQuantity), BrokerageMath.Clean(b.BrokerQuantity),
            BrokerageMath.Money(b.LedgerCashMinor, b.Currency), BrokerageMath.Money(b.BrokerCashMinor, b.Currency), b.Status, b.Resolution,
            DateTime.SpecifyKind(b.CreatedAtUtc, DateTimeKind.Utc), b.ResolvedAtUtc is { } r ? DateTime.SpecifyKind(r, DateTimeKind.Utc) : null)).ToList();
    }

    private static ReconciliationRunDto ToDto(BrokerageReconciliationRun r) =>
        new(r.Id, r.Adapter, r.AccountsChecked, r.BreaksFound, DateTime.SpecifyKind(r.CreatedAtUtc, DateTimeKind.Utc));

    public static InstrumentDto ToDto(BrokerageInstrument i, QuoteDto? quote) =>
        new(i.Id, i.Symbol, i.Name, i.Kind, i.Exchange, i.Currency, i.Isin, i.Sector, i.QuantityDecimals, BrokerageMath.Clean(i.PriceTick), i.Status, i.SimulationBehaviour, quote);

    private static SettingsDto ToDto(BrokerageSettings s) =>
        new(s.TradingEnabled, s.Currency, BrokerageMath.Money(s.MaxOrderValueMinor, s.Currency), s.MaxOpenOrders,
            BrokerageMath.Money(s.MaxSimulatedDepositsMinor, s.Currency), s.FeeBasisPoints, BrokerageMath.Money(s.FeeMinimumMinor, s.Currency),
            BrokerageModes.Simulation, s.UpdatedAtUtc is { } u ? DateTime.SpecifyKind(u, DateTimeKind.Utc) : null, s.Version);

    private static object Snapshot(BrokerageInstrument i) =>
        new { i.Symbol, i.Name, i.Kind, i.Exchange, i.Currency, i.Isin, i.Sector, i.QuantityDecimals, i.PriceTick, i.Status, i.SimulationBehaviour };

    private static SettingsSnapshot Snapshot(BrokerageSettings s) =>
        new SettingsSnapshot(s.TradingEnabled, s.MaxOrderValueMinor, s.MaxOpenOrders, s.MaxSimulatedDepositsMinor, s.FeeBasisPoints, s.FeeMinimumMinor);

    private sealed record SettingsSnapshot(bool TradingEnabled, long MaxOrderValueMinor, int MaxOpenOrders, long MaxSimulatedDepositsMinor, int FeeBasisPoints, long FeeMinimumMinor);
}
