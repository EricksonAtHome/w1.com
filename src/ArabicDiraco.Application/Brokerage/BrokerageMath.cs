namespace ArabicDiraco.Application.Brokerage;

/// <summary>
/// The brokerage's arithmetic, in one place and without side effects: money in integer minor units, quantities and
/// prices as decimals, rounding half away from zero. Everything the screens show is computed from these rules on the
/// server; the browser never computes a balance.
/// </summary>
public static class BrokerageMath
{
    /// <summary>Every currency the simulated brokerage trades in has two decimals.</summary>
    public const int MinorUnits = 2;
    public const int MaxQuantityDecimals = 6;
    /// <summary>A market buy holds back this much more than the current price, so a small move up can still be paid.</summary>
    public const decimal MarketBuyBuffer = 0.05m;

    private static readonly decimal Scale = 100m;

    public static long ToMinor(decimal amount) => checked((long)decimal.Round(amount * Scale, 0, MidpointRounding.AwayFromZero));

    public static decimal FromMinor(long minor) => minor / Scale;

    /// <summary>The same number without trailing zeros (the database returns 6.00000000 for 6).</summary>
    public static decimal Clean(decimal value) =>
        decimal.Parse(value.ToString("0.############################", System.Globalization.CultureInfo.InvariantCulture), System.Globalization.CultureInfo.InvariantCulture);

    public static decimal? Clean(decimal? value) => value is { } v ? Clean(v) : null;

    /// <summary>A number for a message: no trailing zeros, invariant culture.</summary>
    public static string Plain(decimal value) => Clean(value).ToString(System.Globalization.CultureInfo.InvariantCulture);

    public static MoneyDto Money(long minor, string currency) => new(minor, currency, FromMinor(minor));

    /// <summary>The value of a quantity at a price, in minor units.</summary>
    public static long ValueMinor(decimal quantity, decimal price) => ToMinor(quantity * price);

    /// <summary>Commission on a value: basis points, rounded, never below the minimum.</summary>
    public static long Fee(long valueMinor, int basisPoints, long minimumMinor)
    {
        if (valueMinor <= 0) return 0;
        var fee = (long)decimal.Round(valueMinor * (decimal)basisPoints / 10_000m, 0, MidpointRounding.AwayFromZero);
        return Math.Max(fee, minimumMinor);
    }

    /// <summary>
    /// The fee of the next fill of an order: the fee of the total filled value afterwards, less what earlier fills
    /// already paid. The minimum is charged once per order, not once per partial fill.
    /// </summary>
    public static long FillFee(long filledValueBeforeMinor, long feesBeforeMinor, long fillValueMinor, int basisPoints, long minimumMinor) =>
        Math.Max(0, Fee(filledValueBeforeMinor + fillValueMinor, basisPoints, minimumMinor) - feesBeforeMinor);

    /// <summary>Whether a quantity uses no more decimals than allowed.</summary>
    public static bool HasAtMostDecimals(decimal value, int decimals) => decimal.Round(value, decimals) == value;

    /// <summary>A quantity rounded down to the allowed decimals.</summary>
    public static decimal FloorQuantity(decimal quantity, int decimals)
    {
        var factor = (decimal)Math.Pow(10, decimals);
        return Math.Floor(quantity * factor) / factor;
    }

    /// <summary>Whether a price is a whole number of ticks.</summary>
    public static bool OnTick(decimal price, decimal tick) => tick <= 0 || price % tick == 0;

    /// <summary>A price rounded to the nearest tick, never below one tick.</summary>
    public static decimal RoundToTick(decimal price, decimal tick)
    {
        if (tick <= 0) return price;
        var rounded = decimal.Round(price / tick, 0, MidpointRounding.AwayFromZero) * tick;
        return rounded < tick ? tick : rounded;
    }

    /// <summary>
    /// The highest price a buy can be filled at: the limit for limit orders, otherwise the reference price (the stop
    /// for stop orders, the current price for market orders) plus a buffer.
    /// </summary>
    public static decimal WorstBuyPrice(string type, decimal currentPrice, decimal? limitPrice, decimal? stopPrice) => type switch
    {
        OrderTypes.Limit or OrderTypes.StopLimit => limitPrice ?? currentPrice,
        OrderTypes.Stop => Math.Max(stopPrice ?? currentPrice, currentPrice) * (1 + MarketBuyBuffer),
        _ => currentPrice * (1 + MarketBuyBuffer)
    };

    /// <summary>The cash a buy of <paramref name="quantity"/> holds back: its worst value plus the fee on that value.</summary>
    public static long Reservation(decimal quantity, decimal worstPrice, long filledValueMinor, long feesMinor, int basisPoints, long minimumMinor)
    {
        if (quantity <= 0) return 0;
        var value = ValueMinor(quantity, worstPrice);
        return value + FillFee(filledValueMinor, feesMinor, value, basisPoints, minimumMinor);
    }

    /// <summary>The cost that leaves a position when part of it is sold: average cost, the rest of the cost stays.</summary>
    public static long CostOfSale(decimal positionQuantity, long positionCostMinor, decimal soldQuantity)
    {
        if (positionQuantity <= 0 || soldQuantity <= 0) return 0;
        if (soldQuantity >= positionQuantity) return positionCostMinor;
        return (long)decimal.Round(positionCostMinor * soldQuantity / positionQuantity, 0, MidpointRounding.AwayFromZero);
    }

    public static decimal AveragePrice(long valueMinor, decimal quantity) =>
        quantity <= 0 ? 0 : decimal.Round(FromMinor(valueMinor) / quantity, 6, MidpointRounding.AwayFromZero);

    // ------------------------------------------------------------------ order life

    private static readonly Dictionary<string, string[]> Transitions = new(StringComparer.Ordinal)
    {
        [OrderStatuses.New] = new[] { OrderStatuses.Accepted, OrderStatuses.Rejected },
        [OrderStatuses.Accepted] = new[] { OrderStatuses.Triggered, OrderStatuses.PartiallyFilled, OrderStatuses.Filled, OrderStatuses.Cancelled, OrderStatuses.Expired },
        [OrderStatuses.Triggered] = new[] { OrderStatuses.PartiallyFilled, OrderStatuses.Filled, OrderStatuses.Cancelled, OrderStatuses.Expired },
        [OrderStatuses.PartiallyFilled] = new[] { OrderStatuses.PartiallyFilled, OrderStatuses.Filled, OrderStatuses.Cancelled, OrderStatuses.Expired },
    };

    /// <summary>Whether an order may move from one status to the next. Final statuses never move.</summary>
    public static bool CanMove(string from, string to) => Transitions.TryGetValue(from, out var next) && Array.IndexOf(next, to) >= 0;

    /// <summary>Whether a stop order's stop price is reached: a buy stop at or above, a sell stop at or below.</summary>
    public static bool StopReached(string side, decimal stopPrice, decimal price) =>
        side == OrderSides.Buy ? price >= stopPrice : price <= stopPrice;

    /// <summary>Whether a limit order can trade at a price: a buy at or below the limit, a sell at or above.</summary>
    public static bool LimitReached(string side, decimal limitPrice, decimal price) =>
        side == OrderSides.Buy ? price <= limitPrice : price >= limitPrice;

    /// <summary>
    /// What a working order does at a price. Returns whether a stop is triggered now, and the price it trades at, or
    /// null when it doesn't trade. A marketable limit trades at the market price, which is never worse than the limit.
    /// </summary>
    public static (bool Trigger, decimal? TradePrice) Evaluate(string type, string status, string side, decimal price, decimal? limitPrice, decimal? stopPrice)
    {
        var triggered = status is OrderStatuses.Triggered or OrderStatuses.PartiallyFilled
            || type is OrderTypes.Market or OrderTypes.Limit;
        var triggerNow = false;
        if (!triggered && type is OrderTypes.Stop or OrderTypes.StopLimit && stopPrice is { } stop && StopReached(side, stop, price))
        {
            triggered = true;
            triggerNow = true;
        }
        if (!triggered) return (false, null);
        var limited = type is OrderTypes.Limit or OrderTypes.StopLimit;
        if (limited && limitPrice is { } limit && !LimitReached(side, limit, price)) return (triggerNow, null);
        return (triggerNow, price);
    }

    /// <summary>How much of the remaining quantity the simulated broker fills: all of it, or half for the partial behaviour.</summary>
    public static decimal SimulatedFillQuantity(string behaviour, decimal remaining, int quantityDecimals)
    {
        if (behaviour != SimulationBehaviours.Partial) return remaining;
        var half = FloorQuantity(remaining / 2, quantityDecimals);
        return half <= 0 ? remaining : half;
    }

    /// <summary>A stable seed from a text, so simulated prices are the same on every machine.</summary>
    public static int Seed(string text)
    {
        unchecked
        {
            var hash = (int)2166136261;
            foreach (var c in text) hash = (hash ^ c) * 16777619;
            return hash & 0x7fffffff;
        }
    }
}
