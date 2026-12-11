using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Infrastructure.Persistence;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

/// <summary>
/// DIRACO Brokerage (simulation) over HTTP: practice accounts with idempotent simulated cash, market, limit and stop
/// orders through the simulated broker, risk checks, the client ledger behind every balance, reconciliation with a
/// correction that needs a second person, who may see what, and the database guards on PostgreSQL.
/// </summary>
public class BrokerageIntegrationTests : PlatformApiTestBase
{
    public BrokerageIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    private static string Suffix() => Guid.NewGuid().ToString("N")[..8];

    /// <summary>A new signed-in user with their own practice account, so tests don't share balances.</summary>
    private async Task<HttpClient> Investor(decimal deposit = 0)
    {
        var suffix = Suffix();
        var email = $"inv_{suffix}@diraco.com";
        var register = await Post(Factory.CreateClient(), "/api/v1/auth/register", new { email, username = $"inv_{suffix}", password = "P@ssword1234!", displayName = $"Investor {suffix}" });
        register.Status.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Created);
        var client = Factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "P@ssword1234!" });
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        var token = (await login.Content.ReadFromJsonAsync<JsonObject>())!["accessToken"]!.GetValue<string>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        (await Post(client, "/api/v1/brokerage/me/open")).Status.Should().Be(HttpStatusCode.OK);
        if (deposit > 0)
            (await Post(client, "/api/v1/brokerage/me/deposits", new { amount = deposit, idempotencyKey = $"seed-{Suffix()}" })).Status.Should().Be(HttpStatusCode.OK);
        return client;
    }

    private static decimal Amount(JsonNode money) => money["amount"]!.GetValue<decimal>();
    private static long Minor(JsonNode money) => money["minor"]!.GetValue<long>();

    private static async Task<decimal> Price(HttpClient admin, string symbol, decimal price)
    {
        var r = await Post(admin, $"/api/v1/brokerage/admin/instruments/{symbol}/price", new { price });
        r.Status.Should().Be(HttpStatusCode.OK, r.Body?.ToJsonString());
        r.Json["quote"]!["price"]!.GetValue<decimal>().Should().Be(price);
        return price;
    }

    private static async Task<JsonNode> Order(HttpClient client, object body, HttpStatusCode expected = HttpStatusCode.Created)
    {
        var r = await Post(client, "/api/v1/brokerage/me/orders", body);
        r.Status.Should().Be(expected, r.Body?.ToJsonString());
        return r.Json;
    }

    private static async Task<JsonNode> Portfolio(HttpClient client) => (await Get(client, "/api/v1/brokerage/me")).Json;

    private static JsonNode? Position(JsonNode portfolio, string symbol) =>
        portfolio["positions"]!.AsArray().FirstOrDefault(p => p!["symbol"]!.GetValue<string>() == symbol);

    /// <summary>Every entry of the client ledger balances per book, currency and instrument; no account is negative.</summary>
    private async Task LedgerIsSound()
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
        var lines = await db.BrokerageLedgerLines.AsNoTracking().ToListAsync();
        foreach (var entry in lines.GroupBy(l => l.EntryId))
        {
            foreach (var cash in entry.Where(l => l.Book == "cash").GroupBy(l => l.Currency)) cash.Sum(l => l.CashMinor).Should().Be(0);
            foreach (var shares in entry.Where(l => l.Book == "securities").GroupBy(l => l.InstrumentId))
            {
                shares.Sum(l => l.Quantity).Should().Be(0);
                shares.Sum(l => l.CostMinor).Should().Be(0);
            }
        }
        foreach (var account in lines.Where(l => l.AccountId != null && l.Book == "cash").GroupBy(l => (l.AccountId, l.Currency)))
            account.Sum(l => l.CashMinor).Should().BeGreaterThanOrEqualTo(0);
        foreach (var holding in lines.Where(l => l.AccountId != null && l.Book == "securities").GroupBy(l => (l.AccountId, l.InstrumentId)))
            holding.Sum(l => l.Quantity).Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task Simulated_market_data_is_public_and_labelled_simulated()
    {
        var anonymous = Factory.CreateClient();
        var list = await Get(anonymous, "/api/v1/brokerage/instruments");
        list.Status.Should().Be(HttpStatusCode.OK);
        list.Json.AsArray().Select(i => i!["symbol"]!.GetValue<string>()).Should().Contain(new[] { "AAPL", "MSFT", "SPY", "BRK.B" });
        list.Json.AsArray().Should().OnlyContain(i => i!["quote"]!["source"]!.GetValue<string>() == "simulated" || i!["quote"]!["source"]!.GetValue<string>() == "manual");

        var detail = await Get(anonymous, "/api/v1/brokerage/instruments/brk.b?days=30");
        detail.Status.Should().Be(HttpStatusCode.OK);
        var bars = detail.Json["bars"]!.AsArray();
        bars.Count.Should().Be(30);
        bars.Should().OnlyContain(b => b!["high"]!.GetValue<decimal>() >= b!["low"]!.GetValue<decimal>());
        detail.Json["high52w"]!.GetValue<decimal>().Should().BeGreaterThanOrEqualTo(detail.Json["low52w"]!.GetValue<decimal>());
        (await Get(anonymous, "/api/v1/brokerage/instruments/NOPE")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Get(anonymous, "/api/v1/brokerage/me")).Status.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Practice_cash_is_idempotent_limited_and_never_more_than_is_there()
    {
        var suffix = Suffix();
        var register = await Post(Factory.CreateClient(), "/api/v1/auth/register", new { email = $"cash_{suffix}@diraco.com", username = $"cash_{suffix}", password = "P@ssword1234!", displayName = "Cash" });
        register.Status.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Created);
        var client = Factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = $"cash_{suffix}@diraco.com", password = "P@ssword1234!" });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await login.Content.ReadFromJsonAsync<JsonObject>())!["accessToken"]!.GetValue<string>());

        (await Get(client, "/api/v1/brokerage/me")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Post(client, "/api/v1/brokerage/me/deposits", new { amount = 10, idempotencyKey = "early-key-1" })).Status.Should().Be(HttpStatusCode.NotFound);
        var opened = await Post(client, "/api/v1/brokerage/me/open");
        opened.Status.Should().Be(HttpStatusCode.OK);
        opened.Json["account"]!["mode"]!.GetValue<string>().Should().Be("simulation");
        opened.Json["notice"]!.GetValue<string>().Should().Contain("simulated");
        var number = opened.Json["account"]!["number"]!.GetValue<string>();
        number.Should().StartWith("SIM-");
        (await Post(client, "/api/v1/brokerage/me/open")).Json["account"]!["number"]!.GetValue<string>().Should().Be(number, "one practice account per person");

        (await Post(client, "/api/v1/brokerage/me/deposits", new { amount = 2500.50m })).Status.Should().Be(HttpStatusCode.BadRequest, "a request key is required");
        (await Post(client, "/api/v1/brokerage/me/deposits", new { amount = 1.005m, idempotencyKey = "key-0000-1" })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Post(client, "/api/v1/brokerage/me/deposits", new { amount = 10, currency = "EUR", idempotencyKey = "key-0000-2" })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Post(client, "/api/v1/brokerage/me/deposits", new { amount = -5, idempotencyKey = "key-0000-3" })).Status.Should().Be(HttpStatusCode.BadRequest);

        var first = await Post(client, "/api/v1/brokerage/me/deposits", new { amount = 2500.50m, idempotencyKey = "dep-first-1" });
        first.Status.Should().Be(HttpStatusCode.OK);
        Minor(first.Json["cash"]![0]!["balance"]!).Should().Be(250050);
        var again = await Post(client, "/api/v1/brokerage/me/deposits", new { amount = 2500.50m, idempotencyKey = "dep-first-1" });
        Minor(again.Json["cash"]![0]!["balance"]!).Should().Be(250050, "the same request key moves cash once");

        var tooMuch = await Post(client, "/api/v1/brokerage/me/deposits", new { amount = 100_000m, idempotencyKey = "dep-big-1" });
        tooMuch.Status.Should().Be(HttpStatusCode.BadRequest, "practice money is capped at 100,000");
        tooMuch.Json["error"]!["details"]!["amount"]!.GetValue<string>().Should().Contain("97,499.50");

        (await Post(client, "/api/v1/brokerage/me/withdrawals", new { amount = 3000, idempotencyKey = "withdraw-big-1" })).Status.Should().Be(HttpStatusCode.BadRequest);
        var withdrawn = await Post(client, "/api/v1/brokerage/me/withdrawals", new { amount = 500.50m, idempotencyKey = "withdraw-ok-1" });
        withdrawn.Status.Should().Be(HttpStatusCode.OK);
        Minor(withdrawn.Json["buyingPower"]!).Should().Be(200000);

        var activity = await Get(client, "/api/v1/brokerage/me/activity");
        var items = activity.Json["items"]!.AsArray();
        items.Count.Should().Be(2);
        items[0]!["type"]!.GetValue<string>().Should().Be("withdrawal");
        Minor(items[0]!["cash"]!).Should().Be(-50050);
        Minor(items[0]!["cashBalanceAfter"]!).Should().Be(200000);
        Minor(items[1]!["cashBalanceAfter"]!).Should().Be(250050);
        await LedgerIsSound();
    }

    [Fact]
    public async Task Market_orders_fill_at_the_price_and_book_cash_shares_and_fees_in_the_client_ledger()
    {
        var admin = await As("superadmin@diraco.com");
        var investor = await Investor(10_000);
        await Price(admin, "AAPL", 200.00m);

        var preview = await Post(investor, "/api/v1/brokerage/me/orders/preview", new { symbol = "AAPL", side = "buy", quantity = 10 });
        preview.Status.Should().Be(HttpStatusCode.OK);
        Minor(preview.Json["estimatedValue"]!).Should().Be(200000);
        Minor(preview.Json["estimatedFee"]!).Should().Be(200, "10 basis points");
        preview.Json["problems"]!.AsArray().Should().BeEmpty();

        var buy = await Order(investor, new { symbol = "AAPL", side = "buy", quantity = 10, clientOrderId = "buy-aapl-1" });
        buy["status"]!.GetValue<string>().Should().Be("filled");
        buy["averageFillPrice"]!.GetValue<decimal>().Should().Be(200m);
        Minor(buy["fees"]!).Should().Be(200);
        Minor(buy["reserved"]!).Should().Be(0);
        (await Order(investor, new { symbol = "AAPL", side = "buy", quantity = 10, clientOrderId = "buy-aapl-1" }, HttpStatusCode.OK))["id"]!.GetValue<string>()
            .Should().Be(buy["id"]!.GetValue<string>(), "the same client order id returns the first order");
        (await Post(investor, "/api/v1/brokerage/me/orders", new { symbol = "AAPL", side = "sell", quantity = 1, clientOrderId = "buy-aapl-1" }))
            .ErrorCode.Should().Be("DUPLICATE_CLIENT_ORDER_ID");

        var portfolio = await Portfolio(investor);
        Minor(portfolio["cash"]![0]!["balance"]!).Should().Be(1_000_000 - 200_000 - 200);
        var position = Position(portfolio, "AAPL")!;
        position["quantity"]!.GetValue<decimal>().Should().Be(10);
        Minor(position["cost"]!).Should().Be(200_200, "the cost includes the fee");
        Minor(portfolio["totalValue"]!).Should().Be(1_000_000 - 200, "after buying, only the fee is gone");

        await Price(admin, "AAPL", 210.00m);
        var sell = await Order(investor, new { symbol = "AAPL", side = "sell", quantity = 2.5m });
        sell["status"]!.GetValue<string>().Should().Be("filled");
        Minor(sell["filledValue"]!).Should().Be(52_500);
        Minor(sell["fees"]!).Should().Be(100, "the minimum fee");
        portfolio = await Portfolio(investor);
        position = Position(portfolio, "AAPL")!;
        position["quantity"]!.GetValue<decimal>().Should().Be(7.5m);
        Minor(position["cost"]!).Should().Be(150_150, "average cost: three quarters of the cost stay");
        Minor(position["marketValue"]!).Should().Be(157_500);
        Minor(portfolio["cash"]![0]!["balance"]!).Should().Be(1_000_000 - 200_200 + 52_400);

        var detail = await Get(investor, $"/api/v1/brokerage/me/orders/{buy["id"]}");
        detail.Json["events"]!.AsArray().Select(e => e!["toStatus"]!.GetValue<string>()).Should().Equal("new", "accepted", "filled");
        var execution = detail.Json["executions"]![0]!;
        execution["venue"]!.GetValue<string>().Should().Be("SIM");
        execution["ledgerEntryNumber"]!.GetValue<long>().Should().BeGreaterThan(0);
        (await Get(investor, "/api/v1/brokerage/me/executions")).Json.AsArray().Count.Should().Be(2);

        (await Post(investor, $"/api/v1/brokerage/me/orders/{buy["id"]}/cancel")).ErrorCode.Should().Be("ORDER_CLOSED");
        await LedgerIsSound();

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
        var events = await db.OutboxMessages.AsNoTracking().Where(m => m.Type == "brokerage.order.executed").Select(m => m.Payload).ToListAsync();
        events.Should().Contain(p => p.Contains(execution["execId"]!.GetValue<string>()) && p.Contains("\"mode\":\"simulation\""));
    }

    [Fact]
    public async Task Limit_and_stop_orders_wait_hold_cash_and_fill_when_the_price_gets_there()
    {
        var admin = await As("superadmin@diraco.com");
        var investor = await Investor(5_000);
        await Price(admin, "MSFT", 300.00m);

        var limit = await Order(investor, new { symbol = "MSFT", side = "buy", type = "limit", limitPrice = 290.00m, quantity = 10, timeInForce = "gtc" });
        limit["status"]!.GetValue<string>().Should().Be("accepted");
        Minor(limit["reserved"]!).Should().Be(290_000 + 290);
        Minor((await Portfolio(investor))["buyingPower"]!).Should().Be(500_000 - 290_290);
        (await Post(investor, "/api/v1/brokerage/me/orders", new { symbol = "MSFT", side = "buy", type = "limit", limitPrice = 290.00m, quantity = 10 }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "the first order holds that cash back");

        var changed = await Put(investor, $"/api/v1/brokerage/me/orders/{limit["id"]}", new { limitPrice = 280.00m, quantity = 12 });
        changed.Status.Should().Be(HttpStatusCode.OK, changed.Body?.ToJsonString());
        changed.Json["limitPrice"]!.GetValue<decimal>().Should().Be(280m);
        Minor(changed.Json["reserved"]!).Should().Be(336_000 + 336);

        await Price(admin, "MSFT", 285.00m);
        (await Get(investor, $"/api/v1/brokerage/me/orders/{limit["id"]}")).Json["order"]!["status"]!.GetValue<string>().Should().Be("accepted");
        await Price(admin, "MSFT", 279.50m);
        var filled = (await Get(investor, $"/api/v1/brokerage/me/orders/{limit["id"]}")).Json["order"]!;
        filled["status"]!.GetValue<string>().Should().Be("filled");
        filled["averageFillPrice"]!.GetValue<decimal>().Should().Be(279.50m, "a limit buy fills at the market price when it is better");
        Minor(filled["reserved"]!).Should().Be(0);

        var stop = await Order(investor, new { symbol = "MSFT", side = "sell", type = "stop", stopPrice = 260.00m, quantity = 12, timeInForce = "gtc" });
        stop["status"]!.GetValue<string>().Should().Be("accepted");
        (await Post(investor, "/api/v1/brokerage/me/orders", new { symbol = "MSFT", side = "sell", quantity = 1 }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "all shares are held back by the stop order");
        await Price(admin, "MSFT", 265.00m);
        (await Get(investor, $"/api/v1/brokerage/me/orders/{stop["id"]}")).Json["order"]!["status"]!.GetValue<string>().Should().Be("accepted");
        await Price(admin, "MSFT", 259.00m);
        var stopped = await Get(investor, $"/api/v1/brokerage/me/orders/{stop["id"]}");
        stopped.Json["order"]!["status"]!.GetValue<string>().Should().Be("filled");
        stopped.Json["events"]!.AsArray().Select(e => e!["kind"]!.GetValue<string>()).Should().Equal("placed", "accepted", "triggered", "fill");
        Position(await Portfolio(investor), "MSFT").Should().BeNull();

        var stopLimit = await Order(investor, new { symbol = "MSFT", side = "buy", type = "stop_limit", stopPrice = 270.00m, limitPrice = 271.00m, quantity = 1, timeInForce = "gtc" });
        await Price(admin, "MSFT", 272.00m);
        var waiting = (await Get(investor, $"/api/v1/brokerage/me/orders/{stopLimit["id"]}")).Json["order"]!;
        waiting["status"]!.GetValue<string>().Should().Be("triggered", "the stop is reached but the price is above the limit");
        var cancelled = await Post(investor, $"/api/v1/brokerage/me/orders/{stopLimit["id"]}/cancel");
        cancelled.Json["status"]!.GetValue<string>().Should().Be("cancelled");
        Minor(cancelled.Json["reserved"]!).Should().Be(0);
        await LedgerIsSound();
    }

    [Fact]
    public async Task Risk_checks_stop_orders_before_they_reach_the_broker()
    {
        var admin = await As("superadmin@diraco.com");
        var investor = await Investor(1_000);
        await Price(admin, "NVDA", 100.00m);

        async Task<JsonNode> Refused(object body, string field)
        {
            var r = await Post(investor, "/api/v1/brokerage/me/orders", body);
            r.Status.Should().Be(HttpStatusCode.BadRequest, r.Body?.ToJsonString());
            r.Json["error"]!["details"]![field].Should().NotBeNull(r.Body?.ToJsonString());
            return r.Json;
        }
        await Refused(new { symbol = "NVDA", side = "buy", quantity = 20 }, "quantity");
        await Refused(new { symbol = "NVDA", side = "sell", quantity = 1 }, "quantity");
        await Refused(new { symbol = "NVDA", side = "buy", type = "limit", limitPrice = 40.00m, quantity = 1 }, "limitPrice");
        await Refused(new { symbol = "NVDA", side = "buy", type = "limit", limitPrice = 99.999m, quantity = 1 }, "limitPrice");
        await Refused(new { symbol = "NVDA", side = "buy", quantity = 0.00001m }, "quantity");
        await Refused(new { symbol = "NVDA", side = "buy", type = "limit", notional = 50, limitPrice = 99m }, "notional");
        await Refused(new { symbol = "NVDA", side = "hold", quantity = 1 }, "side");
        await Refused(new { symbol = "ZZZZ", side = "buy", quantity = 1 }, "symbol");

        var byAmount = await Order(investor, new { symbol = "NVDA", side = "buy", notional = 250 });
        byAmount["quantity"]!.GetValue<decimal>().Should().Be(2.5m, "an amount becomes a fractional quantity");

        var paused = await Put(admin, "/api/v1/brokerage/admin/settings", new { tradingEnabled = false });
        paused.Status.Should().Be(HttpStatusCode.OK);
        try
        {
            (await Post(investor, "/api/v1/brokerage/me/orders", new { symbol = "NVDA", side = "buy", quantity = 1 })).ErrorCode.Should().Be("TRADING_PAUSED");
        }
        finally
        {
            (await Put(admin, "/api/v1/brokerage/admin/settings", new { tradingEnabled = true })).Status.Should().Be(HttpStatusCode.OK);
        }
        var stale = await Put(admin, "/api/v1/brokerage/admin/settings", new { feeBasisPoints = 10, version = 0 });
        stale.ErrorCode.Should().Be("STALE_VERSION");

        (await Put(admin, "/api/v1/brokerage/admin/instruments/NVDA", new { status = "halted" })).Status.Should().Be(HttpStatusCode.OK);
        try
        {
            (await Post(investor, "/api/v1/brokerage/me/orders", new { symbol = "NVDA", side = "buy", quantity = 1 })).Json["error"]!["details"]!["symbol"]!
                .GetValue<string>().Should().Contain("halted");
        }
        finally
        {
            (await Put(admin, "/api/v1/brokerage/admin/instruments/NVDA", new { status = "active" })).Status.Should().Be(HttpStatusCode.OK);
        }

        var accountId = (await Portfolio(investor))["account"]!["id"]!.GetValue<string>();
        (await Put(admin, $"/api/v1/brokerage/admin/accounts/{accountId}/status", new { status = "restricted", reason = "Testing restrictions" })).Status.Should().Be(HttpStatusCode.OK);
        (await Post(investor, "/api/v1/brokerage/me/orders", new { symbol = "NVDA", side = "buy", quantity = 1 })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Order(investor, new { symbol = "NVDA", side = "sell", quantity = 1 }))["status"]!.GetValue<string>().Should().Be("filled", "a restricted account may still sell");
        (await Put(admin, $"/api/v1/brokerage/admin/accounts/{accountId}/status", new { status = "closed", reason = "Try closing" }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "it still holds cash and shares");
        await LedgerIsSound();
    }

    [Fact]
    public async Task The_simulated_broker_can_fill_in_parts_or_reject_per_instrument()
    {
        var admin = await As("superadmin@diraco.com");
        var investor = await Investor(5_000);
        await Price(admin, "AMD", 50.00m);
        (await Put(admin, "/api/v1/brokerage/admin/instruments/AMD", new { simulationBehaviour = "partial" })).Status.Should().Be(HttpStatusCode.OK);
        try
        {
            var order = await Order(investor, new { symbol = "AMD", side = "buy", quantity = 10 });
            order["status"]!.GetValue<string>().Should().Be("partially_filled");
            order["filledQuantity"]!.GetValue<decimal>().Should().Be(5);
            Minor(order["reserved"]!).Should().BeGreaterThan(0, "the open part still holds cash");
            await Price(admin, "AMD", 50.10m);
            var next = (await Get(investor, $"/api/v1/brokerage/me/orders/{order["id"]}")).Json;
            next["order"]!["filledQuantity"]!.GetValue<decimal>().Should().Be(7.5m);
            await Price(admin, "AMD", 50.20m);
            await Price(admin, "AMD", 50.30m);
            await Price(admin, "AMD", 50.40m);
            var later = (await Get(investor, $"/api/v1/brokerage/me/orders/{order["id"]}")).Json;
            later["executions"]!.AsArray().Count.Should().BeGreaterThan(2);
            Minor(later["order"]!["fees"]!).Should().Be(Math.Max(100, (long)Math.Round(Minor(later["order"]!["filledValue"]!) * 0.001m, MidpointRounding.AwayFromZero)),
                "the minimum fee is charged once per order, not per fill");

            (await Put(admin, "/api/v1/brokerage/admin/instruments/AMD", new { simulationBehaviour = "reject" })).Status.Should().Be(HttpStatusCode.OK);
            var rejected = await Order(investor, new { symbol = "AMD", side = "buy", quantity = 1 });
            rejected["status"]!.GetValue<string>().Should().Be("rejected");
            rejected["rejectReason"]!.GetValue<string>().Should().Contain("simulated broker");
            Minor(rejected["reserved"]!).Should().Be(0);
        }
        finally
        {
            (await Put(admin, "/api/v1/brokerage/admin/instruments/AMD", new { simulationBehaviour = "fill" })).Status.Should().Be(HttpStatusCode.OK);
        }
        await LedgerIsSound();
    }

    [Fact]
    public async Task Day_orders_expire_and_release_their_cash()
    {
        var admin = await As("superadmin@diraco.com");
        var investor = await Investor(1_000);
        await Price(admin, "KO", 60.00m);
        var order = await Order(investor, new { symbol = "KO", side = "buy", type = "limit", limitPrice = 55.00m, quantity = 5 });
        order["timeInForce"]!.GetValue<string>().Should().Be("day");
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
            var stored = await db.BrokerageOrders.SingleAsync(o => o.Id == Guid.Parse(order["id"]!.GetValue<string>()));
            stored.TradingDay = stored.TradingDay.AddDays(-1);
            await db.SaveChangesAsync();
        }
        var list = await Get(investor, "/api/v1/brokerage/me/orders?status=closed");
        var expired = list.Json["items"]!.AsArray().Single(o => o!["id"]!.GetValue<string>() == order["id"]!.GetValue<string>())!;
        expired["status"]!.GetValue<string>().Should().Be("expired");
        Minor(expired["reserved"]!).Should().Be(0);
        Minor((await Portfolio(investor))["buyingPower"]!).Should().Be(100_000);
    }

    [Fact]
    public async Task Reconciliation_finds_differences_and_a_correction_needs_a_second_person()
    {
        var super = await As("superadmin@diraco.com");
        var admin = await As("admin@diraco.com");
        var investor = await Investor(2_000);
        await Price(super, "JPM", 100.00m);
        await Order(investor, new { symbol = "JPM", side = "buy", quantity = 3 });

        var clean = await Post(super, "/api/v1/brokerage/admin/reconciliation/runs");
        clean.Status.Should().Be(HttpStatusCode.OK);
        clean.Json["lastRun"]!["breaksFound"]!.GetValue<int>().Should().Be(0);

        var portfolio = await Portfolio(investor);
        var accountId = portfolio["account"]!["id"]!.GetValue<string>();
        var number = portfolio["account"]!["number"]!.GetValue<string>();
        using (var scope = Factory.Services.CreateScope())
        {
            // The broker reports 12.34 more cash than our books show (for example a fee refund we didn't book).
            var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
            db.BrokerageSimulatedCashMovements.Add(new BrokerageSimulatedCashMovement { Reference = $"refund-{Suffix()}", AccountNumber = number, Currency = "USD", AmountMinor = 1234 });
            await db.SaveChangesAsync();
        }
        var run = await Post(super, "/api/v1/brokerage/admin/reconciliation/runs");
        var found = run.Json["openBreaks"]!.AsArray().Single(b => b!["accountNumber"]!.GetValue<string>() == number)!;
        found["book"]!.GetValue<string>().Should().Be("cash");
        (Minor(found["brokerCash"]!) - Minor(found["ledgerCash"]!)).Should().Be(1234);

        var input = new { account = accountId, amount = 12.34m, currency = "USD", reason = "Fee refund reported by the broker", @break = found["id"]!.GetValue<string>() };
        (await Post(investor, "/api/v1/cms/approvals", new { operation = "brokerage.correction", input })).Status.Should().Be(HttpStatusCode.Forbidden);
        var request = await Post(super, "/api/v1/cms/approvals", new { operation = "brokerage.correction", input, reason = "Reconciliation difference" });
        request.Status.Should().Be(HttpStatusCode.Created, request.Body?.ToJsonString());
        (await Post(super, $"/api/v1/cms/approvals/{request.Json["id"]}/approve", new { note = "self" })).Status.Should().Be(HttpStatusCode.Forbidden);
        Minor((await Portfolio(investor))["cash"]![0]!["balance"]!).Should().Be(200_000 - 30_000 - 100, "nothing moves before approval");
        var approved = await Post(admin, $"/api/v1/cms/approvals/{request.Json["id"]}/approve", new { note = "Matches the broker statement" });
        approved.Json["status"]!.GetValue<string>().Should().Be("executed", approved.Body?.ToJsonString());
        Minor((await Portfolio(investor))["cash"]![0]!["balance"]!).Should().Be(200_000 - 30_000 - 100 + 1234);

        var after = await Post(super, "/api/v1/brokerage/admin/reconciliation/runs");
        after.Json["openBreaks"]!.AsArray().Should().NotContain(b => b!["accountNumber"]!.GetValue<string>() == number);
        var activity = await Get(investor, "/api/v1/brokerage/me/activity");
        activity.Json["items"]![0]!["type"]!.GetValue<string>().Should().Be("correction");
        await LedgerIsSound();
    }

    [Fact]
    public async Task Customers_see_only_their_own_account_and_staff_need_brokerage_permissions()
    {
        var admin = await As("superadmin@diraco.com");
        var one = await Investor(1_000);
        var two = await Investor(1_000);
        await Price(admin, "V", 100.00m);
        var order = await Order(one, new { symbol = "V", side = "buy", type = "limit", limitPrice = 90.00m, quantity = 1, timeInForce = "gtc" });
        (await Get(two, $"/api/v1/brokerage/me/orders/{order["id"]}")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Post(two, $"/api/v1/brokerage/me/orders/{order["id"]}/cancel")).Status.Should().Be(HttpStatusCode.NotFound);
        (await Get(two, "/api/v1/brokerage/me/orders")).Json["items"]!.AsArray().Should().BeEmpty();

        var editor = await As("editor@diraco.com");
        foreach (var url in new[] { "/api/v1/brokerage/admin/overview", "/api/v1/brokerage/admin/accounts", "/api/v1/brokerage/admin/orders", "/api/v1/brokerage/admin/reconciliation", "/api/v1/brokerage/admin/instruments" })
        {
            (await Get(one, url)).Status.Should().Be(HttpStatusCode.Forbidden, url);
            (await Get(editor, url)).Status.Should().Be(HttpStatusCode.Forbidden, url);
        }
        (await Post(editor, "/api/v1/brokerage/admin/instruments/V/price", new { price = 1 })).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Get(editor, "/api/v1/brokerage/admin/access")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Get(one, "/api/v1/brokerage/admin/access")).Status.Should().Be(HttpStatusCode.Forbidden);
        var access = (await Get(admin, "/api/v1/brokerage/admin/access")).Json;
        foreach (var flag in new[] { "readAccounts", "updateAccounts", "cancelOrders", "createInstruments", "runReconciliation", "requestCorrections", "manageSettings" })
            access[flag]!.GetValue<bool>().Should().BeTrue(flag);

        var accounts = await Get(admin, "/api/v1/brokerage/admin/accounts?search=" + (await Portfolio(one))["account"]!["number"]!.GetValue<string>());
        accounts.Json["items"]!.AsArray().Should().ContainSingle();
        accounts.Json["items"]![0]!["openOrders"]!.GetValue<int>().Should().Be(1);
        var staffCancel = await Post(admin, $"/api/v1/brokerage/admin/orders/{order["id"]}/cancel", new { reason = "Testing staff cancel" });
        staffCancel.Json["status"]!.GetValue<string>().Should().Be("cancelled");
        var audit = await Get(admin, "/api/v1/cms/audit?pageSize=100");
        audit.Json["items"]!.AsArray().Select(i => i!["action"]!.GetValue<string>()).Should().Contain(new[] { "brokerage.order.cancel", "brokerage.price.set" });

        var registry = await Get(admin, "/api/v1/cms/registry");
        registry.Json["navigation"]!.AsArray().Select(n => n!["path"]!.GetValue<string>()).Should().Contain("/brokerage/orders");
        (await Get(editor, "/api/v1/cms/registry")).Json["navigation"]!.AsArray().Select(n => n!["path"]!.GetValue<string>()).Should().NotContain("/brokerage/orders");
    }

    [Fact]
    public async Task On_PostgreSQL_the_client_ledger_is_insert_only_balanced_and_simulation_only()
    {
        var admin = await As("superadmin@diraco.com");
        var investor = await Investor(1_000);
        await Price(admin, "XOM", 100.00m);
        await Order(investor, new { symbol = "XOM", side = "buy", quantity = 2 });

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
        if (!db.Database.IsNpgsql()) return; // The guards exist only on PostgreSQL.

        var accountId = Guid.Parse((await Portfolio(investor))["account"]!["id"]!.GetValue<string>());
        var line = await db.BrokerageLedgerLines.AsNoTracking().FirstAsync(l => l.AccountId == accountId);
        async Task Refused(string sql, string reason, params object[] parameters)
        {
            var act = () => db.Database.ExecuteSqlRawAsync(sql, parameters);
            (await act.Should().ThrowAsync<Exception>()).Which.ToString().Should().ContainEquivalentOf(reason, sql);
        }
        await Refused("UPDATE \"BrokerageLedgerLines\" SET \"CashMinor\" = 999999999 WHERE \"Id\" = {0}", "append-only", line.Id);
        await Refused("DELETE FROM \"BrokerageLedgerEntries\" WHERE \"Id\" = {0}", "append-only", line.EntryId);
        await Refused("TRUNCATE \"BrokerageLedgerLines\" CASCADE", "append-only");
        await Refused("UPDATE \"BrokerageExecutions\" SET \"Price\" = 1", "append-only");
        await Refused("UPDATE \"BrokerageOrderEvents\" SET \"Reason\" = 'x'", "append-only");
        await Refused("UPDATE \"BrokerageAccounts\" SET \"Mode\" = 'live' WHERE \"Id\" = {0}", "simulation_only", accountId);

        // An entry that gives the account money from nowhere doesn't balance; one that overdraws the account is refused too.
        var entryId = Guid.NewGuid();
        await Refused($"""
            INSERT INTO "BrokerageLedgerEntries" ("Id", "Type", "Description", "IdempotencyKey", "AccountId", "Mode", "CreatedAtUtc", "IsDeleted")
              VALUES ('{entryId}', 'correction', 'free money', 'test-{entryId}', '{accountId}', 'simulation', now(), false);
            INSERT INTO "BrokerageLedgerLines" ("Id", "EntryId", "LineNumber", "AccountId", "Book", "Currency", "CashMinor", "Quantity", "CostMinor", "CreatedAtUtc", "IsDeleted")
              VALUES ('{Guid.NewGuid()}', '{entryId}', 1, '{accountId}', 'cash', 'USD', 500000, 0, 0, now(), false);
            """, "does not balance");
        var second = Guid.NewGuid();
        await Refused($"""
            INSERT INTO "BrokerageLedgerEntries" ("Id", "Type", "Description", "IdempotencyKey", "AccountId", "Mode", "CreatedAtUtc", "IsDeleted")
              VALUES ('{second}', 'withdrawal', 'too much', 'test-{second}', '{accountId}', 'simulation', now(), false);
            INSERT INTO "BrokerageLedgerLines" ("Id", "EntryId", "LineNumber", "AccountId", "Book", "Currency", "CashMinor", "Quantity", "CostMinor", "CreatedAtUtc", "IsDeleted")
              VALUES ('{Guid.NewGuid()}', '{second}', 1, '{accountId}', 'cash', 'USD', -999999999, 0, 0, now(), false);
            INSERT INTO "BrokerageLedgerLines" ("Id", "EntryId", "LineNumber", "HouseAccount", "Book", "Currency", "CashMinor", "Quantity", "CostMinor", "CreatedAtUtc", "IsDeleted")
              VALUES ('{Guid.NewGuid()}', '{second}', 2, 'sim-funding', 'cash', 'USD', 999999999, 0, 0, now(), false);
            """, "negative cash");
        var third = Guid.NewGuid();
        await Refused($"""
            INSERT INTO "BrokerageLedgerEntries" ("Id", "Type", "Description", "IdempotencyKey", "AccountId", "Mode", "CreatedAtUtc", "IsDeleted")
              VALUES ('{third}', 'deposit', 'live money', 'test-{third}', '{accountId}', 'live', now(), false);
            """, "simulation_only");

        (await db.BrokerageLedgerEntries.CountAsync(e => e.IdempotencyKey.StartsWith("test-"))).Should().Be(0);
        await LedgerIsSound();
    }
}
