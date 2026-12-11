using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Events;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Brokerage;

/// <summary>
/// Practice accounts: one per signed-in user, opened by the user, with simulated cash only. The portfolio, buying power
/// and activity are computed from the client ledger on every request. Staff with <c>brokerage-accounts</c> can look at
/// any account and restrict or close it.
/// </summary>
public sealed class BrokerageAccountService
{
    public const string SimulationNotice = "Practice account: simulated money, simulated prices and simulated fills. No real money or securities move.";

    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;
    private readonly BrokerageMarket _market;
    private readonly BrokerageLedger _ledger;
    private readonly BrokerAdapters _adapters;
    private readonly BrokerageOrderService _orders;

    public BrokerageAccountService(IApplicationDbContext db, CmsAccessService access, BrokerageMarket market, BrokerageLedger ledger,
        BrokerAdapters adapters, BrokerageOrderService orders)
    {
        _db = db;
        _access = access;
        _market = market;
        _ledger = ledger;
        _adapters = adapters;
        _orders = orders;
    }

    // ------------------------------------------------------------------ customer

    public async Task<PortfolioDto> MyPortfolioAsync(CancellationToken ct) => await PortfolioAsync(await OwnAsync(ct), ct);

    /// <summary>Opens the user's practice account, or returns it when it exists.</summary>
    public async Task<PortfolioDto> OpenAsync(CancellationToken ct)
    {
        var userId = _access.RequireUserId();
        var existing = await _db.BrokerageAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.OwnerUserId == userId && a.Mode == BrokerageModes.Simulation, ct);
        if (existing is not null) return await PortfolioAsync(existing, ct);
        var settings = await _orders.SettingsAsync(ct);
        for (var attempt = 0; ; attempt++)
        {
            var count = await _db.BrokerageAccounts.IgnoreQueryFilters().CountAsync(ct);
            var account = new BrokerageAccount
            {
                Number = $"SIM-{count + 1 + attempt:D6}", OwnerUserId = userId, Mode = BrokerageModes.Simulation, BaseCurrency = settings.Currency
            };
            _db.BrokerageAccounts.Add(account);
            PlatformEvents.Stage(_db, "brokerage.account.opened", 1, new { accountId = account.Id, number = account.Number, mode = account.Mode, currency = account.BaseCurrency },
                _access.Context);
            try
            {
                await _db.SaveChangesAsync(ct);
                return await PortfolioAsync(account, ct);
            }
            catch (DbUpdateException) when (attempt < 3)
            {
                // Someone took the number, or this user opened an account at the same moment: look again.
                _db.BrokerageAccounts.Remove(account);
                foreach (var message in _db.OutboxMessages.Local.Where(m => m.Type == "brokerage.account.opened").ToList()) _db.OutboxMessages.Remove(message);
                existing = await _db.BrokerageAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.OwnerUserId == userId && a.Mode == BrokerageModes.Simulation, ct);
                if (existing is not null) return await PortfolioAsync(existing, ct);
            }
        }
    }

    public async Task<PortfolioDto> DepositAsync(CashMoveInput input, CancellationToken ct) =>
        await MoveCashAsync(await OwnAsync(ct), input, deposit: true, ct);

    public async Task<PortfolioDto> WithdrawAsync(CashMoveInput input, CancellationToken ct) =>
        await MoveCashAsync(await OwnAsync(ct), input, deposit: false, ct);

    public async Task<ActivityDto> MyActivityAsync(int page, int pageSize, CancellationToken ct) =>
        await ActivityAsync((await OwnAsync(ct)).Id, page, pageSize, ct);

    public async Task<List<ExecutionDto>> MyExecutionsAsync(CancellationToken ct)
    {
        var account = await OwnAsync(ct);
        return await _orders.ExecutionsAsync(_db.BrokerageExecutions.AsNoTracking().Where(x => x.AccountId == account.Id), ct);
    }

    private async Task<PortfolioDto> MoveCashAsync(BrokerageAccount account, CashMoveInput input, bool deposit, CancellationToken ct)
    {
        var errors = new CmsValidationErrors();
        var key = (input.IdempotencyKey ?? string.Empty).Trim();
        if (key.Length is < 8 or > 80) errors.AddOnce("idempotencyKey", "Send a request key of 8 to 80 characters.");
        var currency = string.IsNullOrWhiteSpace(input.Currency) ? account.BaseCurrency : input.Currency.Trim().ToUpperInvariant();
        if (currency != account.BaseCurrency) errors.AddOnce("currency", $"This account holds {account.BaseCurrency} only.");
        if (input.Amount is not { } amount || amount <= 0) errors.AddOnce("amount", "Enter an amount above zero.");
        else if (!BrokerageMath.HasAtMostDecimals(amount, BrokerageMath.MinorUnits)) errors.AddOnce("amount", "Use at most two decimals.");
        if (errors.Count > 0) throw CmsException.Invalid(deposit ? "Check the deposit." : "Check the withdrawal.", errors);
        var minor = BrokerageMath.ToMinor(input.Amount!.Value);
        var entryKey = $"cash:{account.Id:N}:{key}";
        // The same request key returns the result of the first request.
        if (await _db.BrokerageLedgerEntries.AsNoTracking().AnyAsync(e => e.IdempotencyKey == entryKey, ct)) return await PortfolioAsync(account, ct);

        if (account.Status == AccountStatuses.Closed) throw CmsException.Conflict("ACCOUNT_CLOSED", "This account is closed.");
        var settings = await _orders.SettingsAsync(ct);
        if (deposit)
        {
            if (account.Status == AccountStatuses.Restricted) throw CmsException.Conflict("ACCOUNT_RESTRICTED", "This account can't receive deposits now.");
            var net = await _ledger.NetDepositsAsync(account.Id, ct);
            if (net + minor > settings.MaxSimulatedDepositsMinor)
                throw CmsException.Invalid("Check the deposit.", new { amount = $"A practice account can hold up to {BrokerageMath.FromMinor(settings.MaxSimulatedDepositsMinor):N2} {currency} of practice money; {BrokerageMath.FromMinor(Math.Max(0, settings.MaxSimulatedDepositsMinor - net)):N2} is left." });
        }
        else
        {
            var available = await _ledger.CashAsync(account.Id, currency, ct) - await _ledger.ReservedCashAsync(account.Id, ct);
            if (minor > available)
                throw CmsException.Invalid("Check the withdrawal.", new { amount = $"You can withdraw up to {BrokerageMath.FromMinor(Math.Max(0, available)):N2} {currency}." });
        }

        var signed = deposit ? minor : -minor;
        var type = deposit ? BrokerageEntryTypes.Deposit : BrokerageEntryTypes.Withdrawal;
        var entry = await _ledger.AddAsync(type, deposit ? "Practice money added" : "Practice money withdrawn", entryKey, new List<BrokerageLedger.Line>
        {
            new(account.Id, null, LedgerBooks.Cash, currency, signed),
            new(null, HouseAccounts.SimFunding, LedgerBooks.Cash, currency, -signed),
        }, account.Id, null, null, _access.Context.UserId, ct);
        if (entry is null) return await PortfolioAsync(account, ct);
        await _adapters.Default.RecordCashAsync(entryKey, account.Number, currency, signed, ct);
        var tracked = await _db.BrokerageAccounts.FirstAsync(a => a.Id == account.Id, ct);
        tracked.Version++;
        PlatformEvents.Stage(_db, "brokerage.cash.moved", 1, new
        {
            accountId = account.Id, ledgerEntryId = entry.Id, type, currency, amountMinor = signed, mode = BrokerageModes.Simulation
        }, _access.Context, idempotencyKey: entryKey);
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw CmsException.Conflict("CONCURRENT_CHANGE", "The account changed at the same moment. Try again."); }
        return await PortfolioAsync(tracked, ct);
    }

    // ------------------------------------------------------------------ shared views

    public async Task<PortfolioDto> PortfolioAsync(BrokerageAccount account, CancellationToken ct)
    {
        var cash = await _ledger.CashAsync(account.Id, ct);
        if (!cash.ContainsKey(account.BaseCurrency)) cash[account.BaseCurrency] = 0;
        var reservedCash = await _ledger.ReservedCashAsync(account.Id, ct);
        var reservedShares = await _ledger.ReservedSharesAsync(account.Id, ct);
        var holdings = await _ledger.HoldingsAsync(account.Id, ct);
        var ids = holdings.Select(h => h.InstrumentId).ToList();
        var instruments = await _db.BrokerageInstruments.AsNoTracking().Where(i => ids.Contains(i.Id)).ToDictionaryAsync(i => i.Id, ct);
        var quotes = await _market.QuotesAsync(ids, ct);
        var positions = new List<PositionDto>();
        long invested = 0;
        foreach (var h in holdings.OrderBy(h => instruments[h.InstrumentId].Symbol))
        {
            var instrument = instruments[h.InstrumentId];
            var quote = quotes.GetValueOrDefault(h.InstrumentId);
            long? value = quote is null ? null : BrokerageMath.ValueMinor(h.Quantity, quote.Price);
            long? gain = value is { } v ? v - h.CostMinor : null;
            decimal? gainPercent = gain is { } g && h.CostMinor > 0 ? decimal.Round(g * 100m / h.CostMinor, 2, MidpointRounding.AwayFromZero) : null;
            invested += value ?? h.CostMinor;
            positions.Add(new PositionDto(h.InstrumentId, instrument.Symbol, instrument.Name, h.Currency, BrokerageMath.Clean(h.Quantity),
                BrokerageMath.Clean(reservedShares.GetValueOrDefault(h.InstrumentId)),
                BrokerageMath.Money(h.CostMinor, h.Currency), BrokerageMath.Clean(BrokerageMath.AveragePrice(h.CostMinor, h.Quantity)), quote?.Price,
                value is { } mv ? BrokerageMath.Money(mv, h.Currency) : null, gain is { } ug ? BrokerageMath.Money(ug, h.Currency) : null, gainPercent,
                quote?.ChangePercent));
        }
        var baseCash = cash[account.BaseCurrency];
        var balances = cash.OrderBy(c => c.Key == account.BaseCurrency ? 0 : 1).ThenBy(c => c.Key).Select(c =>
        {
            var reserved = c.Key == account.BaseCurrency ? reservedCash : 0;
            return new CashBalanceDto(c.Key, BrokerageMath.Money(c.Value, c.Key), BrokerageMath.Money(reserved, c.Key), BrokerageMath.Money(c.Value - reserved, c.Key));
        }).ToList();
        return new PortfolioDto(ToDto(account), balances, positions, BrokerageMath.Money(baseCash + invested, account.BaseCurrency),
            BrokerageMath.Money(invested, account.BaseCurrency), BrokerageMath.Money(baseCash - reservedCash, account.BaseCurrency), account.Mode, SimulationNotice);
    }

    /// <summary>The account's lines of the client ledger, newest first, with the cash balance after each entry.</summary>
    public async Task<ActivityDto> ActivityAsync(Guid accountId, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var lines = _db.BrokerageLedgerLines.AsNoTracking().Where(l => l.AccountId == accountId);
        var total = await lines.CountAsync(ct);
        var rows = await lines.OrderByDescending(l => l.Entry.Number).ThenBy(l => l.LineNumber).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(l => new
            {
                l.Entry.Number, l.Entry.Type, l.Entry.Description, l.Entry.CreatedAtUtc, l.Book, l.Currency, l.CashMinor, l.InstrumentId, l.Quantity
            }).ToListAsync(ct);
        if (rows.Count == 0) return new ActivityDto(new List<ActivityLineDto>(), total, page, pageSize);
        var newest = rows[0].Number;
        var totals = await _ledger.CashAsync(accountId, ct);
        var newer = await lines.Where(l => l.Book == LedgerBooks.Cash && l.Entry.Number > newest).GroupBy(l => l.Currency)
            .Select(g => new { g.Key, Sum = g.Sum(l => l.CashMinor) }).ToDictionaryAsync(x => x.Key, x => x.Sum, ct);
        var running = totals.ToDictionary(t => t.Key, t => t.Value - newer.GetValueOrDefault(t.Key));
        var ids = rows.Where(r => r.InstrumentId != null).Select(r => r.InstrumentId!.Value).Distinct().ToList();
        var symbols = await _db.BrokerageInstruments.AsNoTracking().Where(i => ids.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Symbol, ct);
        var items = new List<ActivityLineDto>();
        foreach (var r in rows)
        {
            if (r.Book == LedgerBooks.Cash)
            {
                var after = running.GetValueOrDefault(r.Currency);
                items.Add(new ActivityLineDto(r.Number, r.Type, r.Description, DateTime.SpecifyKind(r.CreatedAtUtc, DateTimeKind.Utc), r.Book, r.Currency,
                    BrokerageMath.Money(r.CashMinor, r.Currency), null, null, BrokerageMath.Money(after, r.Currency)));
                running[r.Currency] = after - r.CashMinor;
            }
            else
            {
                items.Add(new ActivityLineDto(r.Number, r.Type, r.Description, DateTime.SpecifyKind(r.CreatedAtUtc, DateTimeKind.Utc), r.Book, r.Currency,
                    null, r.InstrumentId is { } id ? symbols.GetValueOrDefault(id) : null, BrokerageMath.Clean(r.Quantity), null));
            }
        }
        return new ActivityDto(items, total, page, pageSize);
    }

    // ------------------------------------------------------------------ staff

    public async Task<PagedDto<AdminAccountDto>> AdminAccountsAsync(string? search, string? status, int page, int pageSize, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(BrokerageResources.Accounts, CmsActions.Read, ct);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var accounts = _db.BrokerageAccounts.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status)) accounts = accounts.Where(a => a.Status == status.Trim().ToLowerInvariant());
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var upper = term.ToUpperInvariant();
            var lower = term.ToLowerInvariant();
            var owners = await _db.Users.AsNoTracking().Where(u => u.Email.ToLower().Contains(lower)).Select(u => u.Id).Take(200).ToListAsync(ct);
            accounts = accounts.Where(a => a.Number.Contains(upper) || owners.Contains(a.OwnerUserId));
        }
        var total = await accounts.CountAsync(ct);
        var rows = await accounts.OrderByDescending(a => a.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedDto<AdminAccountDto>(await SummariesAsync(rows, ct), total, page, pageSize);
    }

    public async Task<AdminAccountDetailDto> AdminAccountAsync(Guid id, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(BrokerageResources.Accounts, CmsActions.Read, ct);
        var account = await _db.BrokerageAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw CmsException.NotFound("The account");
        var summary = (await SummariesAsync(new List<BrokerageAccount> { account }, ct))[0];
        var recent = await _db.BrokerageOrders.AsNoTracking().Where(o => o.AccountId == id).OrderByDescending(o => o.CreatedAtUtc).Take(20).ToListAsync(ct);
        return new AdminAccountDetailDto(summary, await PortfolioAsync(account, ct), await _orders.ToDtosAsync(recent, ct), await ActivityAsync(id, 1, 50, ct));
    }

    public async Task<AdminAccountDto> SetStatusAsync(Guid id, AccountStatusInput input, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(BrokerageResources.Accounts, CmsActions.Update, ct);
        var account = await _db.BrokerageAccounts.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw CmsException.NotFound("The account");
        var status = (input.Status ?? string.Empty).Trim().ToLowerInvariant();
        var reason = (input.Reason ?? string.Empty).Trim();
        var errors = new CmsValidationErrors();
        if (!AccountStatuses.All.Contains(status)) errors.AddOnce("status", "Choose active, restricted or closed.");
        if (reason.Length is < 3 or > 500) errors.AddOnce("reason", "Say why, in 3 to 500 characters.");
        if (errors.Count > 0) throw CmsException.Invalid("Check the change.", errors);
        if (account.Status == AccountStatuses.Closed && status != AccountStatuses.Closed)
            throw CmsException.Conflict("ACCOUNT_CLOSED", "A closed account stays closed. The customer can't reopen it either.");
        if (status == AccountStatuses.Closed)
        {
            if (await _db.BrokerageOrders.AnyAsync(o => o.AccountId == id && OrderStatuses.Open.Contains(o.Status), ct))
                errors.AddOnce("status", "Cancel the open orders first.");
            if ((await _ledger.HoldingsAsync(id, ct)).Count > 0) errors.AddOnce("status", "The account still holds securities.");
            if ((await _ledger.CashAsync(id, ct)).Values.Any(v => v != 0)) errors.AddOnce("status", "The account still holds cash.");
            if (errors.Count > 0) throw CmsException.Invalid("The account can't be closed yet.", errors);
        }
        var before = new { account.Status, account.StatusReason };
        account.Status = status;
        account.StatusReason = reason;
        account.UpdatedById = _access.Context.UserId;
        account.Version++;
        CmsAudit.Add(_db, _access.Context, "brokerage.account.status", "brokerage-account", account.Id.ToString(), new { account.Number },
            before: before, after: new { account.Status, account.StatusReason });
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw CmsException.Conflict("CONCURRENT_CHANGE", "The account changed at the same moment. Try again."); }
        return (await SummariesAsync(new List<BrokerageAccount> { account }, ct))[0];
    }

    private async Task<List<AdminAccountDto>> SummariesAsync(List<BrokerageAccount> accounts, CancellationToken ct)
    {
        var ids = accounts.Select(a => a.Id).ToList();
        var owners = accounts.Select(a => a.OwnerUserId).Distinct().ToList();
        var emails = await _db.Users.AsNoTracking().Where(u => owners.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email, ct);
        var cash = await _db.BrokerageLedgerLines.AsNoTracking().Where(l => l.AccountId != null && ids.Contains(l.AccountId.Value) && l.Book == LedgerBooks.Cash)
            .GroupBy(l => new { l.AccountId, l.Currency }).Select(g => new { g.Key.AccountId, g.Key.Currency, Sum = g.Sum(l => l.CashMinor) }).ToListAsync(ct);
        var positions = await _db.BrokerageLedgerLines.AsNoTracking().Where(l => l.AccountId != null && ids.Contains(l.AccountId.Value) && l.Book == LedgerBooks.Securities)
            .GroupBy(l => new { l.AccountId, l.InstrumentId }).Select(g => new { g.Key.AccountId, Quantity = g.Sum(l => l.Quantity) }).ToListAsync(ct);
        var open = await _db.BrokerageOrders.AsNoTracking().Where(o => ids.Contains(o.AccountId) && OrderStatuses.Open.Contains(o.Status))
            .GroupBy(o => o.AccountId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        return accounts.Select(a => new AdminAccountDto(ToDto(a), a.OwnerUserId, emails.GetValueOrDefault(a.OwnerUserId),
            BrokerageMath.Money(cash.Where(c => c.AccountId == a.Id && c.Currency == a.BaseCurrency).Sum(c => c.Sum), a.BaseCurrency),
            positions.Count(p => p.AccountId == a.Id && p.Quantity != 0), open.GetValueOrDefault(a.Id))).ToList();
    }

    private async Task<BrokerageAccount> OwnAsync(CancellationToken ct)
    {
        var userId = _access.RequireUserId();
        return await _db.BrokerageAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.OwnerUserId == userId && a.Mode == BrokerageModes.Simulation, ct)
            ?? throw CmsException.NotFound("Your practice account");
    }

    public static AccountDto ToDto(BrokerageAccount a) =>
        new(a.Id, a.Number, a.Mode, a.BaseCurrency, a.Status, a.StatusReason, DateTime.SpecifyKind(a.CreatedAtUtc, DateTimeKind.Utc));
}
