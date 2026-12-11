using ArabicDiraco.Domain.Common;

namespace ArabicDiraco.Domain.Entities;

/// <summary>A tradable instrument (stock or ETF) in the brokerage's own list.</summary>
public class BrokerageInstrument : BaseEntity
{
    public string Symbol { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    /// <summary>stock or etf.</summary>
    public string Kind { get; set; } = "stock";
    /// <summary>Market identifier code, e.g. XNAS.</summary>
    public string Exchange { get; set; } = string.Empty;
    public string Currency { get; set; } = "USD";
    public string? Isin { get; set; }
    public string? Sector { get; set; }
    /// <summary>Decimal places allowed in a quantity: 0 for whole shares only, up to 6 for fractional shares.</summary>
    public int QuantityDecimals { get; set; }
    /// <summary>Smallest price step, e.g. 0.01.</summary>
    public decimal PriceTick { get; set; } = 0.01m;
    /// <summary>active, halted or delisted.</summary>
    public string Status { get; set; } = "active";
    /// <summary>How the simulated broker treats orders: fill, partial (fills half) or reject.</summary>
    public string SimulationBehaviour { get; set; } = "fill";
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}

/// <summary>A daily price bar. Append-only per day and source; today's bar may still move.</summary>
public class BrokeragePriceBar : BaseEntity
{
    public Guid InstrumentId { get; set; }
    public DateOnly Day { get; set; }
    public decimal Open { get; set; }
    public decimal High { get; set; }
    public decimal Low { get; set; }
    public decimal Close { get; set; }
    public long Volume { get; set; }
    /// <summary>Where the price came from, e.g. simulated.</summary>
    public string Source { get; set; } = "simulated";
}

/// <summary>A price observation used for execution and valuation. Append-only.</summary>
public class BrokeragePriceTick : BaseEntity
{
    public Guid InstrumentId { get; set; }
    public decimal Price { get; set; }
    public DateTime AtUtc { get; set; }
    public string Source { get; set; } = "simulated";
    /// <summary>Who set the price by hand (staff testing limit and stop orders), if anyone.</summary>
    public Guid? SetById { get; set; }
}

/// <summary>A customer's brokerage account. Only simulation accounts exist; the database refuses anything else.</summary>
public class BrokerageAccount : BaseEntity
{
    /// <summary>Readable number, e.g. SIM-000001.</summary>
    public string Number { get; set; } = string.Empty;
    public Guid OwnerUserId { get; set; }
    /// <summary>simulation. Live accounts need partners, licences and a reviewed migration.</summary>
    public string Mode { get; set; } = "simulation";
    public string BaseCurrency { get; set; } = "USD";
    /// <summary>active, restricted (may only sell and withdraw) or closed.</summary>
    public string Status { get; set; } = "active";
    public string? StatusReason { get; set; }
    public Guid? UpdatedById { get; set; }
    /// <summary>Concurrency token, bumped by every movement of the account's cash or securities.</summary>
    public int Version { get; set; }
}

/// <summary>An entry of the client ledger: cash and securities, double entry, never changed after it is written.</summary>
public class BrokerageLedgerEntry : BaseEntity
{
    /// <summary>Running number, assigned on insert by the database sequence.</summary>
    public long Number { get; set; }
    /// <summary>deposit, withdrawal, trade or correction.</summary>
    public string Type { get; set; } = "deposit";
    public string Description { get; set; } = string.Empty;
    /// <summary>Unique: the same request or execution posts once.</summary>
    public string IdempotencyKey { get; set; } = string.Empty;
    public Guid? AccountId { get; set; }
    public Guid? OrderId { get; set; }
    public Guid? ExecutionId { get; set; }
    /// <summary>The entry this one reverses, for corrections.</summary>
    public Guid? ReversalOfId { get; set; }
    public string Mode { get; set; } = "simulation";
    public Guid? CreatedById { get; set; }
    public ICollection<BrokerageLedgerLine> Lines { get; set; } = new List<BrokerageLedgerLine>();
}

/// <summary>
/// A line of a client ledger entry. Holder is a customer account (AccountId) or a house account (HouseAccount).
/// Book cash: CashMinor in Currency. Book securities: Quantity of InstrumentId, with its CostMinor in Currency.
/// </summary>
public class BrokerageLedgerLine : BaseEntity
{
    public Guid EntryId { get; set; }
    public BrokerageLedgerEntry Entry { get; set; } = null!;
    public int LineNumber { get; set; }
    public Guid? AccountId { get; set; }
    /// <summary>House account code: sim-funding, sim-street or fees.</summary>
    public string? HouseAccount { get; set; }
    /// <summary>cash or securities.</summary>
    public string Book { get; set; } = "cash";
    public string Currency { get; set; } = "USD";
    /// <summary>Signed amount in minor units (cash book); 0 on securities lines.</summary>
    public long CashMinor { get; set; }
    public Guid? InstrumentId { get; set; }
    /// <summary>Signed quantity (securities book); 0 on cash lines.</summary>
    public decimal Quantity { get; set; }
    /// <summary>Signed cost in minor units that moves with the quantity (securities book).</summary>
    public long CostMinor { get; set; }
}

/// <summary>A customer order. Changes of status are recorded as order events.</summary>
public class BrokerageOrder : BaseEntity
{
    public Guid AccountId { get; set; }
    public Guid InstrumentId { get; set; }
    /// <summary>The customer's id for the order, unique per account: placing it twice returns the first order.</summary>
    public string ClientOrderId { get; set; } = string.Empty;
    /// <summary>buy or sell.</summary>
    public string Side { get; set; } = "buy";
    /// <summary>market, limit, stop or stop_limit.</summary>
    public string Type { get; set; } = "market";
    /// <summary>day or gtc.</summary>
    public string TimeInForce { get; set; } = "day";
    public decimal Quantity { get; set; }
    public decimal? LimitPrice { get; set; }
    public decimal? StopPrice { get; set; }
    /// <summary>new, accepted, triggered, partially_filled, filled, cancelled, rejected or expired.</summary>
    public string Status { get; set; } = "new";
    public decimal FilledQuantity { get; set; }
    /// <summary>Total value of the fills in minor units.</summary>
    public long FilledValueMinor { get; set; }
    public long FeesMinor { get; set; }
    /// <summary>Cash held back for an open buy: the most it can still cost, fees included.</summary>
    public long ReservedCashMinor { get; set; }
    public string? RejectReason { get; set; }
    /// <summary>The simulated trading day the order belongs to (for day orders).</summary>
    public DateOnly TradingDay { get; set; }
    public string Adapter { get; set; } = "simulated";
    public string? BrokerOrderId { get; set; }
    /// <summary>customer or staff.</summary>
    public string PlacedBy { get; set; } = "customer";
    public Guid? CreatedById { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    /// <summary>Concurrency token: a fill and a cancel can't both win.</summary>
    public int Version { get; set; }
}

/// <summary>One step in an order's life. Append-only.</summary>
public class BrokerageOrderEvent : BaseEntity
{
    public Guid OrderId { get; set; }
    public int Sequence { get; set; }
    public string? FromStatus { get; set; }
    public string ToStatus { get; set; } = string.Empty;
    /// <summary>placed, accepted, rejected, triggered, fill, modified, cancelled or expired.</summary>
    public string Kind { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public string? DataJson { get; set; }
    public Guid? ActorUserId { get; set; }
}

/// <summary>A fill reported by the broker adapter. Never changed.</summary>
public class BrokerageExecution : BaseEntity
{
    public Guid OrderId { get; set; }
    public Guid AccountId { get; set; }
    public Guid InstrumentId { get; set; }
    /// <summary>The adapter's execution id; unique, so a fill is booked once.</summary>
    public string ExecId { get; set; } = string.Empty;
    public string Side { get; set; } = "buy";
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public long ValueMinor { get; set; }
    public long FeeMinor { get; set; }
    public string Currency { get; set; } = "USD";
    public string Venue { get; set; } = "SIM";
    public string PriceSource { get; set; } = "simulated";
    public DateTime ExecutedAtUtc { get; set; }
    public Guid LedgerEntryId { get; set; }
}

/// <summary>The simulated broker's own record of a fill, kept apart from the client ledger so the two can be reconciled.</summary>
public class BrokerageSimulatedFill : BaseEntity
{
    public string ExecId { get; set; } = string.Empty;
    public string BrokerOrderId { get; set; } = string.Empty;
    /// <summary>The account's number, as a broker knows its sub-accounts.</summary>
    public string AccountNumber { get; set; } = string.Empty;
    public string Symbol { get; set; } = string.Empty;
    public string Side { get; set; } = "buy";
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public long ValueMinor { get; set; }
    public long FeeMinor { get; set; }
    public string Currency { get; set; } = "USD";
    public DateTime ExecutedAtUtc { get; set; }
}

/// <summary>Cash moved into or out of a simulated account as the simulated broker records it.</summary>
public class BrokerageSimulatedCashMovement : BaseEntity
{
    public string Reference { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
    public string Currency { get; set; } = "USD";
    /// <summary>Signed: positive in, negative out.</summary>
    public long AmountMinor { get; set; }
}

/// <summary>Brokerage-wide settings: one row. Changes are audited.</summary>
public class BrokerageSettings : BaseEntity
{
    /// <summary>Kill switch: when off, no new orders are accepted.</summary>
    public bool TradingEnabled { get; set; } = true;
    public string Currency { get; set; } = "USD";
    public long MaxOrderValueMinor { get; set; } = 5_000_000;
    public int MaxOpenOrders { get; set; } = 50;
    /// <summary>How much simulated cash one account may hold from simulated deposits in total.</summary>
    public long MaxSimulatedDepositsMinor { get; set; } = 10_000_000;
    /// <summary>Simulated commission in basis points of the trade value, with a minimum.</summary>
    public int FeeBasisPoints { get; set; } = 10;
    public long FeeMinimumMinor { get; set; } = 100;
    public Guid? UpdatedById { get; set; }
    public int Version { get; set; }
}

/// <summary>One reconciliation run: client ledger against the broker's record.</summary>
public class BrokerageReconciliationRun : BaseEntity
{
    public string Adapter { get; set; } = "simulated";
    public int AccountsChecked { get; set; }
    public int BreaksFound { get; set; }
    public Guid? StartedById { get; set; }
}

/// <summary>A difference found by a reconciliation run.</summary>
public class BrokerageReconciliationBreak : BaseEntity
{
    public Guid RunId { get; set; }
    public Guid AccountId { get; set; }
    /// <summary>cash or securities.</summary>
    public string Book { get; set; } = "cash";
    public string Currency { get; set; } = "USD";
    public Guid? InstrumentId { get; set; }
    public decimal LedgerQuantity { get; set; }
    public decimal BrokerQuantity { get; set; }
    public long LedgerCashMinor { get; set; }
    public long BrokerCashMinor { get; set; }
    /// <summary>open or resolved.</summary>
    public string Status { get; set; } = "open";
    public string? Resolution { get; set; }
    public Guid? ResolvedById { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
}
