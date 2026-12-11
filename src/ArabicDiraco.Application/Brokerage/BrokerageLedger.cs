using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Brokerage;

/// <summary>
/// The client ledger: every movement of a customer's cash or securities is a balanced entry, written once and never
/// changed. A balance is the sum of the lines; nothing stores a balance that could drift from the entries. The
/// database checks the same rules again (balanced per book, currency and instrument; no negative cash or shares).
/// </summary>
public sealed class BrokerageLedger
{
    private readonly IApplicationDbContext _db;

    public BrokerageLedger(IApplicationDbContext db) => _db = db;

    public sealed record Line(Guid? AccountId, string? House, string Book, string Currency, long CashMinor, Guid? InstrumentId = null,
        decimal Quantity = 0, long CostMinor = 0);

    /// <summary>
    /// Adds a balanced entry to the unit of work. Returns null when an entry with the same idempotency key already
    /// exists, so a retried request never moves money twice. Throws on an unbalanced entry: that is a programming error.
    /// </summary>
    public async Task<BrokerageLedgerEntry?> AddAsync(string type, string description, string idempotencyKey, IReadOnlyList<Line> lines,
        Guid? accountId, Guid? orderId, Guid? executionId, Guid? createdBy, CancellationToken ct, Guid? reversalOf = null)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey)) throw new ArgumentException("An idempotency key is required.", nameof(idempotencyKey));
        if (_db.BrokerageLedgerEntries.Local.Any(e => e.IdempotencyKey == idempotencyKey)
            || await _db.BrokerageLedgerEntries.AnyAsync(e => e.IdempotencyKey == idempotencyKey, ct))
            return null;
        var problem = Imbalance(lines);
        if (problem is not null) throw new InvalidOperationException($"Unbalanced client ledger entry ({type}): {problem}");

        var entry = new BrokerageLedgerEntry
        {
            Type = type, Description = description.Length > 300 ? description[..300] : description, IdempotencyKey = idempotencyKey,
            AccountId = accountId, OrderId = orderId, ExecutionId = executionId, ReversalOfId = reversalOf,
            Mode = BrokerageModes.Simulation, CreatedById = createdBy
        };
        var number = 1;
        foreach (var line in lines.Where(l => l.CashMinor != 0 || l.Quantity != 0 || l.CostMinor != 0))
        {
            entry.Lines.Add(new BrokerageLedgerLine
            {
                LineNumber = number++, AccountId = line.AccountId, HouseAccount = line.House, Book = line.Book, Currency = line.Currency,
                CashMinor = line.Book == LedgerBooks.Cash ? line.CashMinor : 0, InstrumentId = line.InstrumentId,
                Quantity = line.Book == LedgerBooks.Securities ? line.Quantity : 0, CostMinor = line.Book == LedgerBooks.Securities ? line.CostMinor : 0
            });
        }
        if (entry.Lines.Count == 0) throw new InvalidOperationException("A client ledger entry needs at least one line.");
        _db.BrokerageLedgerEntries.Add(entry);
        return entry;
    }

    /// <summary>What is wrong with a set of lines, or null when they balance per book, currency and instrument.</summary>
    public static string? Imbalance(IReadOnlyList<Line> lines)
    {
        foreach (var line in lines)
        {
            if ((line.AccountId is null) == (line.House is null)) return "each line belongs to exactly one account or house account";
            if (line.Book == LedgerBooks.Cash && (line.Quantity != 0 || line.InstrumentId is not null)) return "a cash line has no instrument";
            if (line.Book == LedgerBooks.Securities && (line.InstrumentId is null || line.CashMinor != 0)) return "a securities line names an instrument and no cash";
            if (line.Book is not LedgerBooks.Cash and not LedgerBooks.Securities) return $"unknown book {line.Book}";
        }
        foreach (var group in lines.Where(l => l.Book == LedgerBooks.Cash).GroupBy(l => l.Currency))
            if (group.Sum(l => l.CashMinor) != 0) return $"cash in {group.Key} doesn't balance";
        foreach (var group in lines.Where(l => l.Book == LedgerBooks.Securities).GroupBy(l => (l.InstrumentId, l.Currency)))
        {
            if (group.Sum(l => l.Quantity) != 0) return "securities quantity doesn't balance";
            if (group.Sum(l => l.CostMinor) != 0) return "securities cost doesn't balance";
        }
        return null;
    }

    // ------------------------------------------------------------------ balances

    /// <summary>Cash per currency of an account, from the saved entries.</summary>
    public async Task<Dictionary<string, long>> CashAsync(Guid accountId, CancellationToken ct) =>
        await _db.BrokerageLedgerLines.AsNoTracking()
            .Where(l => l.AccountId == accountId && l.Book == LedgerBooks.Cash)
            .GroupBy(l => l.Currency)
            .Select(g => new { g.Key, Sum = g.Sum(l => l.CashMinor) })
            .ToDictionaryAsync(x => x.Key, x => x.Sum, ct);

    public async Task<long> CashAsync(Guid accountId, string currency, CancellationToken ct) =>
        await _db.BrokerageLedgerLines.AsNoTracking()
            .Where(l => l.AccountId == accountId && l.Book == LedgerBooks.Cash && l.Currency == currency)
            .SumAsync(l => l.CashMinor, ct);

    public sealed record Holding(Guid InstrumentId, decimal Quantity, long CostMinor, string Currency);

    /// <summary>Securities held by an account (quantity and cost), from the saved entries.</summary>
    public async Task<List<Holding>> HoldingsAsync(Guid accountId, CancellationToken ct)
    {
        var rows = await _db.BrokerageLedgerLines.AsNoTracking()
            .Where(l => l.AccountId == accountId && l.Book == LedgerBooks.Securities && l.InstrumentId != null)
            .GroupBy(l => new { l.InstrumentId, l.Currency })
            .Select(g => new { g.Key.InstrumentId, g.Key.Currency, Quantity = g.Sum(l => l.Quantity), Cost = g.Sum(l => l.CostMinor) })
            .ToListAsync(ct);
        return rows.Where(r => r.Quantity != 0).Select(r => new Holding(r.InstrumentId!.Value, r.Quantity, r.Cost, r.Currency)).ToList();
    }

    public async Task<Holding?> HoldingAsync(Guid accountId, Guid instrumentId, CancellationToken ct) =>
        (await HoldingsAsync(accountId, ct)).FirstOrDefault(h => h.InstrumentId == instrumentId);

    /// <summary>Net simulated cash put into an account (deposits less withdrawals), for the deposit limit.</summary>
    public async Task<long> NetDepositsAsync(Guid accountId, CancellationToken ct) =>
        await _db.BrokerageLedgerLines.AsNoTracking()
            .Where(l => l.AccountId == accountId && l.Book == LedgerBooks.Cash
                && (l.Entry.Type == BrokerageEntryTypes.Deposit || l.Entry.Type == BrokerageEntryTypes.Withdrawal))
            .SumAsync(l => l.CashMinor, ct);

    /// <summary>Cash held back by the account's open buy orders.</summary>
    public async Task<long> ReservedCashAsync(Guid accountId, CancellationToken ct) =>
        await _db.BrokerageOrders.AsNoTracking()
            .Where(o => o.AccountId == accountId && o.Side == OrderSides.Buy && OrderStatuses.Open.Contains(o.Status))
            .SumAsync(o => o.ReservedCashMinor, ct);

    /// <summary>Shares held back by the account's open sell orders, per instrument.</summary>
    public async Task<Dictionary<Guid, decimal>> ReservedSharesAsync(Guid accountId, CancellationToken ct) =>
        await _db.BrokerageOrders.AsNoTracking()
            .Where(o => o.AccountId == accountId && o.Side == OrderSides.Sell && OrderStatuses.Open.Contains(o.Status))
            .GroupBy(o => o.InstrumentId)
            .Select(g => new { g.Key, Sum = g.Sum(o => o.Quantity - o.FilledQuantity) })
            .ToDictionaryAsync(x => x.Key, x => x.Sum, ct);
}
