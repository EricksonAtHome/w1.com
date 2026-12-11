namespace ArabicDiraco.Application.Brokerage;

public static class BrokerageResources
{
    public const string Accounts = "brokerage-accounts";
    public const string Orders = "brokerage-orders";
    public const string Instruments = "brokerage-instruments";
    public const string Settings = "brokerage-settings";
    public const string Reconciliation = "brokerage-reconciliation";
}

public static class BrokerageModes
{
    /// <summary>The only mode: simulated cash, orders and fills. Live needs partners, licences and a reviewed migration.</summary>
    public const string Simulation = "simulation";
}

public static class InstrumentKinds
{
    public const string Stock = "stock", Etf = "etf";
    public static readonly string[] All = { Stock, Etf };
}

public static class InstrumentStatuses
{
    public const string Active = "active", Halted = "halted", Delisted = "delisted";
    public static readonly string[] All = { Active, Halted, Delisted };
}

public static class SimulationBehaviours
{
    public const string Fill = "fill", Partial = "partial", Reject = "reject";
    public static readonly string[] All = { Fill, Partial, Reject };
}

public static class AccountStatuses
{
    /// <summary>Restricted: may sell, cancel and withdraw, not buy or deposit.</summary>
    public const string Active = "active", Restricted = "restricted", Closed = "closed";
    public static readonly string[] All = { Active, Restricted, Closed };
}

public static class OrderSides
{
    public const string Buy = "buy", Sell = "sell";
    public static readonly string[] All = { Buy, Sell };
}

public static class OrderTypes
{
    public const string Market = "market", Limit = "limit", Stop = "stop", StopLimit = "stop_limit";
    public static readonly string[] All = { Market, Limit, Stop, StopLimit };
}

public static class TimeInForces
{
    public const string Day = "day", Gtc = "gtc";
    public static readonly string[] All = { Day, Gtc };
}

public static class OrderStatuses
{
    public const string New = "new", Accepted = "accepted", Triggered = "triggered", PartiallyFilled = "partially_filled",
        Filled = "filled", Cancelled = "cancelled", Rejected = "rejected", Expired = "expired";
    public static readonly string[] Open = { Accepted, Triggered, PartiallyFilled };
    public static readonly string[] Final = { Filled, Cancelled, Rejected, Expired };
    public static readonly string[] All = { New, Accepted, Triggered, PartiallyFilled, Filled, Cancelled, Rejected, Expired };
    public static bool IsOpen(string status) => Array.IndexOf(Open, status) >= 0;
}

public static class LedgerBooks
{
    public const string Cash = "cash", Securities = "securities";
}

public static class HouseAccounts
{
    /// <summary>Where simulated deposits come from and withdrawals go to.</summary>
    public const string SimFunding = "sim-funding";
    /// <summary>The other side of simulated trades (the market).</summary>
    public const string SimStreet = "sim-street";
    public const string Fees = "fees";
}

public static class BrokerageEntryTypes
{
    public const string Deposit = "deposit", Withdrawal = "withdrawal", Trade = "trade", Correction = "correction";
}

// ------------------------------------------------------------------ inputs

public sealed class CashMoveInput
{
    /// <summary>Amount as a decimal string or number in the account currency, e.g. 2500.00.</summary>
    public decimal? Amount { get; set; }
    public string? Currency { get; set; }
    /// <summary>The client's key for this request; the same key never moves cash twice.</summary>
    public string? IdempotencyKey { get; set; }
}

public sealed class PlaceOrderInput
{
    public string? Symbol { get; set; }
    public string? Side { get; set; }
    public string? Type { get; set; }
    public string? TimeInForce { get; set; }
    public decimal? Quantity { get; set; }
    /// <summary>Instead of a quantity, a cash amount to spend (buy) or receive (sell); turned into a quantity at the current price.</summary>
    public decimal? Notional { get; set; }
    public decimal? LimitPrice { get; set; }
    public decimal? StopPrice { get; set; }
    public string? ClientOrderId { get; set; }
}

public sealed class ModifyOrderInput
{
    public decimal? Quantity { get; set; }
    public decimal? LimitPrice { get; set; }
    public decimal? StopPrice { get; set; }
}

public sealed class InstrumentInput
{
    public string? Symbol { get; set; }
    public string? Name { get; set; }
    public string? Kind { get; set; }
    public string? Exchange { get; set; }
    public string? Currency { get; set; }
    public string? Isin { get; set; }
    public string? Sector { get; set; }
    public int? QuantityDecimals { get; set; }
    public decimal? PriceTick { get; set; }
    public string? Status { get; set; }
    public string? SimulationBehaviour { get; set; }
    /// <summary>Starting price for the simulated history of a new instrument.</summary>
    public decimal? StartPrice { get; set; }
}

public sealed class SetPriceInput
{
    public decimal? Price { get; set; }
}

public sealed class SettingsInput
{
    public bool? TradingEnabled { get; set; }
    public decimal? MaxOrderValue { get; set; }
    public int? MaxOpenOrders { get; set; }
    public decimal? MaxSimulatedDeposits { get; set; }
    public int? FeeBasisPoints { get; set; }
    public decimal? FeeMinimum { get; set; }
    public int? Version { get; set; }
}

public sealed class AccountStatusInput
{
    public string? Status { get; set; }
    public string? Reason { get; set; }
}

public sealed class ResolveBreakInput
{
    public string? Resolution { get; set; }
}

public sealed class OrderQuery
{
    public string? Status { get; set; }
    public string? Symbol { get; set; }
    public string? Account { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}

// ------------------------------------------------------------------ outputs

public sealed record MoneyDto(long Minor, string Currency, decimal Amount);

public sealed record InstrumentDto(Guid Id, string Symbol, string Name, string Kind, string Exchange, string Currency, string? Isin,
    string? Sector, int QuantityDecimals, decimal PriceTick, string Status, string SimulationBehaviour,
    QuoteDto? Quote);

public sealed record QuoteDto(decimal Price, decimal? PreviousClose, decimal? Change, decimal? ChangePercent, DateTime AtUtc, string Source);

public sealed record PriceBarDto(DateOnly Day, decimal Open, decimal High, decimal Low, decimal Close, long Volume);

public sealed record InstrumentDetailDto(InstrumentDto Instrument, List<PriceBarDto> Bars, decimal? High52w, decimal? Low52w, long? AverageVolume);

public sealed record AccountDto(Guid Id, string Number, string Mode, string BaseCurrency, string Status, string? StatusReason,
    DateTime OpenedAtUtc);

public sealed record CashBalanceDto(string Currency, MoneyDto Balance, MoneyDto Reserved, MoneyDto Available);

public sealed record PositionDto(Guid InstrumentId, string Symbol, string Name, string Currency, decimal Quantity, decimal Reserved,
    MoneyDto Cost, decimal AverageCost, decimal? Price, MoneyDto? MarketValue, MoneyDto? UnrealisedGain, decimal? UnrealisedGainPercent,
    decimal? DayChangePercent);

public sealed record PortfolioDto(AccountDto Account, List<CashBalanceDto> Cash, List<PositionDto> Positions, MoneyDto TotalValue,
    MoneyDto InvestedValue, MoneyDto BuyingPower, string Mode, string Notice);

public sealed record OrderDto(Guid Id, string ClientOrderId, string AccountNumber, string Symbol, string InstrumentName, string Side,
    string Type, string TimeInForce, decimal Quantity, decimal? LimitPrice, decimal? StopPrice, string Status, decimal FilledQuantity,
    decimal? AverageFillPrice, MoneyDto FilledValue, MoneyDto Fees, MoneyDto Reserved, string? RejectReason, DateOnly TradingDay,
    string PlacedBy, DateTime CreatedAtUtc, DateTime? ClosedAtUtc, bool CanCancel, bool CanModify, int Version);

/// <summary>An order as placed, or the earlier order with the same client order id when <c>Repeated</c>.</summary>
public sealed record PlacedOrder(OrderDto Order, bool Repeated);

public sealed record OrderEventDto(int Sequence, string? FromStatus, string ToStatus, string Kind, string? Reason, DateTime AtUtc);

public sealed record ExecutionDto(Guid Id, string ExecId, Guid OrderId, string Symbol, string Side, decimal Quantity, decimal Price,
    MoneyDto Value, MoneyDto Fee, string Venue, string PriceSource, DateTime ExecutedAtUtc, long LedgerEntryNumber);

public sealed record OrderDetailDto(OrderDto Order, List<OrderEventDto> Events, List<ExecutionDto> Executions);

public sealed record OrderPreviewDto(string Symbol, string Side, string Type, decimal Quantity, decimal Price, MoneyDto EstimatedValue,
    MoneyDto EstimatedFee, MoneyDto EstimatedTotal, MoneyDto BuyingPower, decimal? SellableQuantity, List<string> Problems);

public sealed record ActivityLineDto(long EntryNumber, string Type, string Description, DateTime AtUtc, string Book, string Currency,
    MoneyDto? Cash, string? Symbol, decimal? Quantity, MoneyDto? CashBalanceAfter);

public sealed record ActivityDto(List<ActivityLineDto> Items, int Total, int Page, int PageSize);

public sealed record PagedDto<T>(List<T> Items, int Total, int Page, int PageSize);

public sealed record SettingsDto(bool TradingEnabled, string Currency, MoneyDto MaxOrderValue, int MaxOpenOrders, MoneyDto MaxSimulatedDeposits,
    int FeeBasisPoints, MoneyDto FeeMinimum, string Mode, DateTime? UpdatedAtUtc, int Version);

public sealed record AdminAccountDto(AccountDto Account, Guid OwnerUserId, string? OwnerEmail, MoneyDto Cash, int Positions, int OpenOrders);

public sealed record AdminAccountDetailDto(AdminAccountDto Summary, PortfolioDto Portfolio, List<OrderDto> RecentOrders, ActivityDto Activity);

public sealed record ReconciliationBreakDto(Guid Id, Guid RunId, Guid AccountId, string AccountNumber, string Book, string Currency, string? Symbol,
    decimal LedgerQuantity, decimal BrokerQuantity, MoneyDto LedgerCash, MoneyDto BrokerCash, string Status, string? Resolution,
    DateTime CreatedAtUtc, DateTime? ResolvedAtUtc);

public sealed record ReconciliationRunDto(Guid Id, string Adapter, int AccountsChecked, int BreaksFound, DateTime CreatedAtUtc);

public sealed record ReconciliationDto(ReconciliationRunDto? LastRun, List<ReconciliationBreakDto> OpenBreaks, List<ReconciliationRunDto> Runs);

public sealed record BrokerageOverviewDto(int Accounts, int ActiveAccounts, int OpenOrders, int OrdersToday, int ExecutionsToday,
    MoneyDto TradedToday, int RejectedToday, int OpenBreaks, bool TradingEnabled, string Mode, DateTime? LastReconciliationUtc);

/// <summary>The brokerage actions the signed-in staff member may take. The API checks each action again.</summary>
public sealed record BrokerageAccessDto(bool ReadAccounts, bool UpdateAccounts, bool ReadOrders, bool CancelOrders,
    bool ReadInstruments, bool CreateInstruments, bool UpdateInstruments, bool ReadReconciliation, bool RunReconciliation,
    bool ResolveBreaks, bool RequestCorrections, bool ReadSettings, bool ManageSettings)
{
    public bool Any => ReadAccounts || ReadOrders || ReadInstruments || ReadReconciliation || ReadSettings;
}
