using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Brokerage;

/// <summary>An open order as the executing broker sees it.</summary>
public sealed record BrokerWorkingOrder(string BrokerOrderId, string AccountNumber, string Symbol, string Side, decimal Remaining,
    int QuantityDecimals, string Currency, string Behaviour);

public sealed record BrokerSubmitResult(bool Accepted, string? BrokerOrderId, string? RejectReason);

public sealed record BrokerFill(string ExecId, string Venue, DateTime ExecutedAtUtc);

/// <summary>What the broker says an account holds: cash per currency and shares per symbol.</summary>
public sealed record BrokerAccountSnapshot(Dictionary<string, long> Cash, Dictionary<string, decimal> Positions);

/// <summary>
/// The boundary to whoever executes, clears and holds the assets. DIRACO's order system talks to brokers only through
/// this interface, so a licensed partner can be added (or replaced) without touching orders, the client ledger or the
/// screens. Today the only adapter is <see cref="SimulatedBrokerAdapter"/>; a live adapter needs a partner agreement,
/// the licences in the regulatory register, owner approval and a reviewed migration (the database accepts simulation only).
/// </summary>
public interface IBrokerAdapter
{
    string Key { get; }
    /// <summary>False for the simulated broker: no real order, money or security moves.</summary>
    bool Live { get; }
    Task<BrokerSubmitResult> SubmitAsync(BrokerageOrder order, BrokerageInstrument instrument, string accountNumber, CancellationToken ct);
    Task CancelAsync(string brokerOrderId, CancellationToken ct);
    /// <summary>How much of an open order the venue fills now, at most the remaining quantity.</summary>
    decimal FillQuantity(BrokerWorkingOrder order);
    /// <summary>Records a fill on the broker's side and returns its execution id.</summary>
    Task<BrokerFill> RecordFillAsync(BrokerWorkingOrder order, decimal quantity, decimal price, long valueMinor, long feeMinor, CancellationToken ct);
    /// <summary>Records cash paid into (positive) or out of (negative) an account at the broker.</summary>
    Task RecordCashAsync(string reference, string accountNumber, string currency, long amountMinor, CancellationToken ct);
    /// <summary>What the broker holds for each of the given accounts, for reconciliation.</summary>
    Task<Dictionary<string, BrokerAccountSnapshot>> SnapshotsAsync(IReadOnlyCollection<string> accountNumbers, CancellationToken ct);
}

/// <summary>Finds the adapter of an order. Unknown keys are a configuration error.</summary>
public sealed class BrokerAdapters
{
    private readonly Dictionary<string, IBrokerAdapter> _adapters;

    public BrokerAdapters(IEnumerable<IBrokerAdapter> adapters) =>
        _adapters = adapters.ToDictionary(a => a.Key, StringComparer.Ordinal);

    public IBrokerAdapter Default => Get(SimulatedBrokerAdapter.AdapterKey);

    public IBrokerAdapter Get(string key) =>
        _adapters.TryGetValue(key, out var adapter) ? adapter : throw new InvalidOperationException($"No broker adapter '{key}' is registered.");

    public IReadOnlyCollection<IBrokerAdapter> All => _adapters.Values;
}

/// <summary>
/// A simulated executing broker. It keeps its own record of fills and cash in separate tables, the way a real broker
/// keeps its own books, so the client ledger can be reconciled against it. Per instrument, staff choose whether it
/// fills orders in full, fills half at a time, or rejects them, to test every path of the order system.
/// </summary>
public sealed class SimulatedBrokerAdapter : IBrokerAdapter
{
    public const string AdapterKey = "simulated";
    public const string Venue = "SIM";
    private readonly IApplicationDbContext _db;

    public SimulatedBrokerAdapter(IApplicationDbContext db) => _db = db;

    public string Key => AdapterKey;
    public bool Live => false;

    public Task<BrokerSubmitResult> SubmitAsync(BrokerageOrder order, BrokerageInstrument instrument, string accountNumber, CancellationToken ct) =>
        Task.FromResult(instrument.SimulationBehaviour == SimulationBehaviours.Reject
            ? new BrokerSubmitResult(false, null, "The simulated broker rejected the order (this instrument is set to reject orders).")
            : new BrokerSubmitResult(true, $"SIM-{order.Id:N}"[..24], null));

    public Task CancelAsync(string brokerOrderId, CancellationToken ct) => Task.CompletedTask;

    public decimal FillQuantity(BrokerWorkingOrder order) =>
        BrokerageMath.SimulatedFillQuantity(order.Behaviour, order.Remaining, order.QuantityDecimals);

    public Task<BrokerFill> RecordFillAsync(BrokerWorkingOrder order, decimal quantity, decimal price, long valueMinor, long feeMinor, CancellationToken ct)
    {
        var fill = new BrokerageSimulatedFill
        {
            ExecId = $"SIMX-{Guid.NewGuid():N}"[..29], BrokerOrderId = order.BrokerOrderId, AccountNumber = order.AccountNumber,
            Symbol = order.Symbol, Side = order.Side, Quantity = quantity, Price = price, ValueMinor = valueMinor, FeeMinor = feeMinor,
            Currency = order.Currency, ExecutedAtUtc = DateTime.UtcNow
        };
        _db.BrokerageSimulatedFills.Add(fill);
        return Task.FromResult(new BrokerFill(fill.ExecId, Venue, fill.ExecutedAtUtc));
    }

    public async Task RecordCashAsync(string reference, string accountNumber, string currency, long amountMinor, CancellationToken ct)
    {
        if (_db.BrokerageSimulatedCashMovements.Local.Any(m => m.Reference == reference)
            || await _db.BrokerageSimulatedCashMovements.AnyAsync(m => m.Reference == reference, ct))
            return;
        _db.BrokerageSimulatedCashMovements.Add(new BrokerageSimulatedCashMovement
        {
            Reference = reference, AccountNumber = accountNumber, Currency = currency, AmountMinor = amountMinor
        });
    }

    public async Task<Dictionary<string, BrokerAccountSnapshot>> SnapshotsAsync(IReadOnlyCollection<string> accountNumbers, CancellationToken ct)
    {
        var numbers = accountNumbers.ToList();
        var cash = await _db.BrokerageSimulatedCashMovements.AsNoTracking().Where(m => numbers.Contains(m.AccountNumber))
            .GroupBy(m => new { m.AccountNumber, m.Currency })
            .Select(g => new { g.Key.AccountNumber, g.Key.Currency, Sum = g.Sum(m => m.AmountMinor) }).ToListAsync(ct);
        var fills = await _db.BrokerageSimulatedFills.AsNoTracking().Where(f => numbers.Contains(f.AccountNumber))
            .Select(f => new { f.AccountNumber, f.Symbol, f.Side, f.Quantity, f.ValueMinor, f.FeeMinor, f.Currency }).ToListAsync(ct);
        var result = numbers.ToDictionary(n => n, _ => new BrokerAccountSnapshot(new Dictionary<string, long>(), new Dictionary<string, decimal>()));
        foreach (var c in cash) result[c.AccountNumber].Cash[c.Currency] = c.Sum;
        foreach (var f in fills)
        {
            var snapshot = result[f.AccountNumber];
            var buy = f.Side == OrderSides.Buy;
            snapshot.Cash[f.Currency] = snapshot.Cash.GetValueOrDefault(f.Currency) + (buy ? -(f.ValueMinor + f.FeeMinor) : f.ValueMinor - f.FeeMinor);
            snapshot.Positions[f.Symbol] = snapshot.Positions.GetValueOrDefault(f.Symbol) + (buy ? f.Quantity : -f.Quantity);
        }
        return result;
    }
}
