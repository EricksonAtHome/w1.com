using FluentAssertions;
using ArabicDiraco.Application.Brokerage;
using Xunit;

namespace ArabicDiraco.UnitTests;

/// <summary>DIRACO Brokerage (simulation): money in minor units, fees, reservations, average cost, order life and the ledger balance rule.</summary>
public class BrokerageMathTests
{
    [Theory]
    [InlineData("0.005", 1)]
    [InlineData("-0.005", -1)]
    [InlineData("2500.50", 250050)]
    [InlineData("0.004", 0)]
    public void Amounts_become_minor_units_rounding_half_away_from_zero(string amount, long minor) =>
        BrokerageMath.ToMinor(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)).Should().Be(minor);

    [Fact]
    public void Values_and_fees_are_exact_and_the_minimum_fee_is_charged_once_per_order()
    {
        BrokerageMath.ValueMinor(2.5m, 210.00m).Should().Be(52_500);
        BrokerageMath.ValueMinor(0.0001m, 0.01m).Should().Be(0);
        BrokerageMath.Fee(200_000, 10, 100).Should().Be(200);
        BrokerageMath.Fee(52_500, 10, 100).Should().Be(100, "the minimum applies");
        BrokerageMath.Fee(0, 10, 100).Should().Be(0, "nothing traded, no fee");

        // Three partial fills of 250 each: one minimum fee in total, then 10 basis points once the order is big enough.
        var first = BrokerageMath.FillFee(0, 0, 25_000, 10, 100);
        var second = BrokerageMath.FillFee(25_000, first, 25_000, 10, 100);
        first.Should().Be(100);
        second.Should().Be(0);
        BrokerageMath.FillFee(50_000, first + second, 100_000_000, 10, 100).Should().Be(100_050 - 100);
    }

    [Fact]
    public void A_buy_holds_back_its_worst_value_and_fee()
    {
        BrokerageMath.WorstBuyPrice(OrderTypes.Market, 200m, null, null).Should().Be(210m);
        BrokerageMath.WorstBuyPrice(OrderTypes.Limit, 200m, 190m, null).Should().Be(190m);
        BrokerageMath.WorstBuyPrice(OrderTypes.StopLimit, 200m, 215m, 214m).Should().Be(215m);
        BrokerageMath.WorstBuyPrice(OrderTypes.Stop, 200m, null, 220m).Should().Be(231m, "the stop is above today's price");
        BrokerageMath.WorstBuyPrice(OrderTypes.Stop, 200m, null, 180m).Should().Be(210m);
        BrokerageMath.Reservation(10, 290m, 0, 0, 10, 100).Should().Be(290_290);
        BrokerageMath.Reservation(0, 290m, 0, 0, 10, 100).Should().Be(0);
        BrokerageMath.Reservation(5, 50m, 25_000, 100, 10, 100).Should().Be(25_000, "the minimum fee was already paid by the first fill");
    }

    [Fact]
    public void Selling_part_of_a_position_takes_out_its_average_cost()
    {
        BrokerageMath.CostOfSale(10, 200_200, 2.5m).Should().Be(50_050);
        BrokerageMath.CostOfSale(10, 200_200, 10).Should().Be(200_200);
        BrokerageMath.CostOfSale(10, 200_200, 12).Should().Be(200_200, "never more than the whole cost");
        BrokerageMath.CostOfSale(3, 100, 1).Should().Be(33);
        BrokerageMath.AveragePrice(200_200, 10).Should().Be(200.2m);
        BrokerageMath.AveragePrice(100, 0).Should().Be(0);
    }

    [Fact]
    public void Quantities_and_prices_follow_the_instrument_steps()
    {
        BrokerageMath.HasAtMostDecimals(1.2345m, 4).Should().BeTrue();
        BrokerageMath.HasAtMostDecimals(1.23456m, 4).Should().BeFalse();
        BrokerageMath.FloorQuantity(2.49999m, 4).Should().Be(2.4999m);
        BrokerageMath.FloorQuantity(7m / 3m, 0).Should().Be(2);
        BrokerageMath.OnTick(100.05m, 0.01m).Should().BeTrue();
        BrokerageMath.OnTick(99.999m, 0.01m).Should().BeFalse();
        BrokerageMath.RoundToTick(100.005m, 0.01m).Should().Be(100.01m);
        BrokerageMath.RoundToTick(0.001m, 0.01m).Should().Be(0.01m, "never below one tick");
        BrokerageMath.Clean(233.82000000m).ToString(System.Globalization.CultureInfo.InvariantCulture).Should().Be("233.82");
        BrokerageMath.Plain(50.000m).Should().Be("50");
    }

    [Fact]
    public void Orders_only_move_forward_and_final_orders_never_move()
    {
        BrokerageMath.CanMove(OrderStatuses.New, OrderStatuses.Accepted).Should().BeTrue();
        BrokerageMath.CanMove(OrderStatuses.Accepted, OrderStatuses.Triggered).Should().BeTrue();
        BrokerageMath.CanMove(OrderStatuses.PartiallyFilled, OrderStatuses.PartiallyFilled).Should().BeTrue();
        BrokerageMath.CanMove(OrderStatuses.Triggered, OrderStatuses.Accepted).Should().BeFalse();
        BrokerageMath.CanMove(OrderStatuses.New, OrderStatuses.Filled).Should().BeFalse("an order is accepted by the broker first");
        foreach (var final in OrderStatuses.Final)
            foreach (var to in OrderStatuses.All)
                BrokerageMath.CanMove(final, to).Should().BeFalse($"{final} is final");
    }

    [Theory]
    // type, status, side, price, limit, stop, expected trigger now, expected trade price (empty: no trade)
    [InlineData("market", "accepted", "buy", "100", null, null, false, "100")]
    [InlineData("limit", "accepted", "buy", "100", "99", null, false, null)]
    [InlineData("limit", "accepted", "buy", "98.5", "99", null, false, "98.5")]
    [InlineData("limit", "accepted", "sell", "101", "100", null, false, "101")]
    [InlineData("stop", "accepted", "sell", "265", null, "260", false, null)]
    [InlineData("stop", "accepted", "sell", "259", null, "260", true, "259")]
    [InlineData("stop", "accepted", "buy", "260", null, "260", true, "260")]
    [InlineData("stop_limit", "accepted", "buy", "272", "271", "270", true, null)]
    [InlineData("stop_limit", "triggered", "buy", "270.5", "271", "270", false, "270.5")]
    [InlineData("stop_limit", "triggered", "buy", "265", "271", "270", false, "265")]
    public void Working_orders_trigger_and_trade_at_the_right_prices(string type, string status, string side, string price, string? limit, string? stop,
        bool triggerNow, string? tradePrice)
    {
        static decimal? D(string? s) => s is null ? null : decimal.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
        var (trigger, trade) = BrokerageMath.Evaluate(type, status, side, D(price)!.Value, D(limit), D(stop));
        trigger.Should().Be(triggerNow);
        trade.Should().Be(D(tradePrice));
    }

    [Fact]
    public void The_simulated_broker_fills_half_in_partial_mode_and_the_last_unit_whole()
    {
        BrokerageMath.SimulatedFillQuantity(SimulationBehaviours.Fill, 10, 4).Should().Be(10);
        BrokerageMath.SimulatedFillQuantity(SimulationBehaviours.Partial, 10, 4).Should().Be(5);
        BrokerageMath.SimulatedFillQuantity(SimulationBehaviours.Partial, 1, 0).Should().Be(1, "half a share can't be filled when whole shares are required");
        BrokerageMath.SimulatedFillQuantity(SimulationBehaviours.Partial, 0.0001m, 4).Should().Be(0.0001m);
        BrokerageMath.Seed("AAPL").Should().Be(BrokerageMath.Seed("AAPL")).And.BeGreaterThanOrEqualTo(0);
        BrokerageMath.Seed("AAPL").Should().NotBe(BrokerageMath.Seed("MSFT"));
    }

    [Fact]
    public void Ledger_entries_balance_per_book_currency_and_instrument()
    {
        var account = Guid.NewGuid();
        var aapl = Guid.NewGuid();
        var msft = Guid.NewGuid();
        BrokerageLedger.Line Cash(Guid? acc, string? house, long minor, string currency = "USD") => new(acc, house, LedgerBooks.Cash, currency, minor);
        BrokerageLedger.Line Shares(Guid? acc, string? house, Guid instrument, decimal qty, long cost) =>
            new(acc, house, LedgerBooks.Securities, "USD", 0, instrument, qty, cost);

        // A buy: cash out to the street and the fee account, shares in at cost.
        BrokerageLedger.Imbalance(new[]
        {
            Cash(account, null, -200_200), Cash(null, HouseAccounts.SimStreet, 200_000), Cash(null, HouseAccounts.Fees, 200),
            Shares(account, null, aapl, 10, 200_200), Shares(null, HouseAccounts.SimStreet, aapl, -10, -200_200)
        }).Should().BeNull();

        BrokerageLedger.Imbalance(new[] { Cash(account, null, 500), Cash(null, HouseAccounts.SimFunding, -499) }).Should().Contain("USD");
        BrokerageLedger.Imbalance(new[] { Cash(account, null, 500), Cash(null, HouseAccounts.SimFunding, -500, "EUR") }).Should().NotBeNull("each currency balances on its own");
        BrokerageLedger.Imbalance(new[] { Shares(account, null, aapl, 1, 100), Shares(null, HouseAccounts.SimStreet, msft, -1, -100) })
            .Should().Contain("quantity", "each instrument balances on its own");
        BrokerageLedger.Imbalance(new[] { Shares(account, null, aapl, 1, 100), Shares(null, HouseAccounts.SimStreet, aapl, -1, -90) }).Should().Contain("cost");
        BrokerageLedger.Imbalance(new[] { Cash(account, HouseAccounts.SimFunding, 0) }).Should().Contain("exactly one");
        BrokerageLedger.Imbalance(new[] { Cash(null, null, 0) }).Should().Contain("exactly one");
        BrokerageLedger.Imbalance(new[] { new BrokerageLedger.Line(account, null, LedgerBooks.Cash, "USD", 0, aapl, 1) }).Should().Contain("no instrument");
        BrokerageLedger.Imbalance(new[] { new BrokerageLedger.Line(account, null, "gold", "USD", 0) }).Should().Contain("unknown book");
    }
}
