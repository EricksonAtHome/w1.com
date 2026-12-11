using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Events;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Brokerage;

/// <summary>
/// The order management system. Customers place, change and cancel orders on their own account; staff with
/// <c>brokerage-orders</c> see and cancel any order. Every order passes the same checks (trading switched on,
/// instrument tradable, size and price limits, buying power or shares held), moves only along the allowed steps and
/// records each step as an order event. A fill becomes an execution and a balanced client ledger entry in one save.
/// </summary>
public sealed partial class BrokerageOrderService
{
    public const decimal PriceCollar = 0.5m;
    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;
    private readonly BrokerageMarket _market;
    private readonly BrokerageLedger _ledger;
    private readonly BrokerAdapters _adapters;

    public BrokerageOrderService(IApplicationDbContext db, CmsAccessService access, BrokerageMarket market, BrokerageLedger ledger, BrokerAdapters adapters)
    {
        _db = db;
        _access = access;
        _market = market;
        _ledger = ledger;
        _adapters = adapters;
    }

    [GeneratedRegex("^[A-Za-z0-9._:-]{1,64}$")]
    private static partial Regex ClientOrderIdPattern();

    // ------------------------------------------------------------------ customer

    public async Task<OrderPreviewDto> PreviewAsync(PlaceOrderInput input, CancellationToken ct)
    {
        var account = await OwnAccountAsync(ct);
        var (parsed, problems) = await ParseAsync(account, input, ct);
        if (parsed is null) throw CmsException.Invalid("Check the order.", problems);
        var settings = await SettingsAsync(ct);
        var checks = await CheckAsync(account, parsed, settings, ct);
        return new OrderPreviewDto(parsed.Instrument.Symbol, parsed.Side, parsed.Type, parsed.Quantity, parsed.EstimatePrice,
            BrokerageMath.Money(checks.ValueMinor, parsed.Instrument.Currency), BrokerageMath.Money(checks.FeeMinor, parsed.Instrument.Currency),
            BrokerageMath.Money(parsed.Side == OrderSides.Buy ? checks.ValueMinor + checks.FeeMinor : checks.ValueMinor - checks.FeeMinor, parsed.Instrument.Currency),
            BrokerageMath.Money(checks.AvailableCashMinor, account.BaseCurrency), parsed.Side == OrderSides.Sell ? checks.SellableQuantity : null,
            checks.Problems.Values.ToList());
    }

    /// <summary>Places an order, or returns the first one when the client order id was used before (<c>Repeated</c>).</summary>
    public async Task<PlacedOrder> PlaceAsync(PlaceOrderInput input, CancellationToken ct)
    {
        var account = await OwnAccountAsync(ct);
        return await PlaceForAccountAsync(account, input, "customer", ct);
    }

    public async Task<PagedDto<OrderDto>> MyOrdersAsync(OrderQuery query, CancellationToken ct)
    {
        var account = await OwnAccountAsync(ct);
        await ExpireAsync(DateOnly.FromDateTime(DateTime.UtcNow), ct, account.Id);
        return await ListAsync(_db.BrokerageOrders.AsNoTracking().Where(o => o.AccountId == account.Id), query, ct);
    }

    public async Task<OrderDetailDto> MyOrderAsync(Guid id, CancellationToken ct)
    {
        var account = await OwnAccountAsync(ct);
        var order = await _db.BrokerageOrders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id && o.AccountId == account.Id, ct)
            ?? throw CmsException.NotFound("The order");
        return await DetailAsync(order, ct);
    }

    public async Task<OrderDto> CancelMineAsync(Guid id, CancellationToken ct)
    {
        var account = await OwnAccountAsync(ct);
        var order = await _db.BrokerageOrders.FirstOrDefaultAsync(o => o.Id == id && o.AccountId == account.Id, ct) ?? throw CmsException.NotFound("The order");
        await CancelAsync(order, "Cancelled by the customer.", ct);
        return await ToDtoAsync(order, ct);
    }

    public async Task<OrderDto> ModifyMineAsync(Guid id, ModifyOrderInput input, CancellationToken ct)
    {
        var account = await OwnAccountAsync(ct);
        var order = await _db.BrokerageOrders.FirstOrDefaultAsync(o => o.Id == id && o.AccountId == account.Id, ct) ?? throw CmsException.NotFound("The order");
        await ModifyAsync(account, order, input, ct);
        await EvaluateOrderAsync(order.Id, ct);
        return await ToDtoAsync(await _db.BrokerageOrders.AsNoTracking().FirstAsync(o => o.Id == id, ct), ct);
    }

    // ------------------------------------------------------------------ staff

    public async Task<PagedDto<OrderDto>> AdminOrdersAsync(OrderQuery query, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(BrokerageResources.Orders, CmsActions.Read, ct);
        await ExpireAsync(DateOnly.FromDateTime(DateTime.UtcNow), ct);
        var orders = _db.BrokerageOrders.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Account))
        {
            var number = query.Account.Trim().ToUpperInvariant();
            var ids = await _db.BrokerageAccounts.AsNoTracking().Where(a => a.Number == number).Select(a => a.Id).ToListAsync(ct);
            orders = orders.Where(o => ids.Contains(o.AccountId));
        }
        return await ListAsync(orders, query, ct);
    }

    public async Task<OrderDetailDto> AdminOrderAsync(Guid id, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(BrokerageResources.Orders, CmsActions.Read, ct);
        var order = await _db.BrokerageOrders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id, ct) ?? throw CmsException.NotFound("The order");
        return await DetailAsync(order, ct);
    }

    public async Task<OrderDto> AdminCancelAsync(Guid id, string? reason, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(BrokerageResources.Orders, CmsActions.Update, ct);
        var text = (reason ?? string.Empty).Trim();
        if (text.Length is < 3 or > 300) throw CmsException.Invalid("Say why the order is cancelled.", new { reason = "Use 3 to 300 characters." });
        var order = await _db.BrokerageOrders.FirstOrDefaultAsync(o => o.Id == id, ct) ?? throw CmsException.NotFound("The order");
        await CancelAsync(order, $"Cancelled by staff: {text}", ct, audit: true);
        return await ToDtoAsync(order, ct);
    }

    // ------------------------------------------------------------------ placing

    private sealed record ParsedOrder(BrokerageInstrument Instrument, string Side, string Type, string TimeInForce, decimal Quantity,
        decimal? LimitPrice, decimal? StopPrice, string ClientOrderId, decimal CurrentPrice, decimal EstimatePrice);

    private sealed record CheckResult(long ValueMinor, long FeeMinor, long ReservationMinor, long AvailableCashMinor, decimal SellableQuantity,
        CmsValidationErrors Problems);

    private async Task<(ParsedOrder? Order, CmsValidationErrors Problems)> ParseAsync(BrokerageAccount account, PlaceOrderInput input, CancellationToken ct)
    {
        var errors = new CmsValidationErrors();
        var symbol = (input.Symbol ?? string.Empty).Trim().ToUpperInvariant();
        var instrument = symbol.Length == 0 ? null : await _db.BrokerageInstruments.AsNoTracking().FirstOrDefaultAsync(i => i.Symbol == symbol, ct);
        if (instrument is null) errors.AddOnce("symbol", "Choose an instrument from the list.");
        else if (instrument.Status == InstrumentStatuses.Delisted) errors.AddOnce("symbol", "This instrument can't be traded any more.");

        var side = (input.Side ?? string.Empty).Trim().ToLowerInvariant();
        if (!OrderSides.All.Contains(side)) errors.AddOnce("side", "Choose buy or sell.");
        var type = string.IsNullOrWhiteSpace(input.Type) ? OrderTypes.Market : input.Type.Trim().ToLowerInvariant();
        if (!OrderTypes.All.Contains(type)) errors.AddOnce("type", "Choose market, limit, stop or stop limit.");
        var tif = string.IsNullOrWhiteSpace(input.TimeInForce) ? TimeInForces.Day : input.TimeInForce.Trim().ToLowerInvariant();
        if (!TimeInForces.All.Contains(tif)) errors.AddOnce("timeInForce", "Choose day or good till cancelled.");

        var clientOrderId = string.IsNullOrWhiteSpace(input.ClientOrderId) ? $"o-{Guid.NewGuid():N}" : input.ClientOrderId.Trim();
        if (!ClientOrderIdPattern().IsMatch(clientOrderId)) errors.AddOnce("clientOrderId", "Use up to 64 letters, digits, dots, colons, dashes or underscores.");

        if (type is OrderTypes.Limit or OrderTypes.StopLimit)
        {
            if (input.LimitPrice is not { } lp || lp <= 0) errors.AddOnce("limitPrice", "Enter the limit price.");
            else if (instrument is not null && !BrokerageMath.OnTick(lp, instrument.PriceTick)) errors.AddOnce("limitPrice", $"Use steps of {BrokerageMath.Plain(instrument.PriceTick)}.");
        }
        else if (input.LimitPrice is not null) errors.AddOnce("limitPrice", "Only limit orders have a limit price.");
        if (type is OrderTypes.Stop or OrderTypes.StopLimit)
        {
            if (input.StopPrice is not { } sp || sp <= 0) errors.AddOnce("stopPrice", "Enter the stop price.");
            else if (instrument is not null && !BrokerageMath.OnTick(sp, instrument.PriceTick)) errors.AddOnce("stopPrice", $"Use steps of {BrokerageMath.Plain(instrument.PriceTick)}.");
        }
        else if (input.StopPrice is not null) errors.AddOnce("stopPrice", "Only stop orders have a stop price.");

        QuoteDto? quote = instrument is null ? null : await _market.QuoteAsync(instrument.Id, ct);
        if (instrument is not null && quote is null) errors.AddOnce("symbol", "There is no price for this instrument yet.");

        decimal quantity = 0;
        if (input.Quantity is { } q && input.Notional is not null) errors.AddOnce("quantity", "Give a quantity or an amount, not both.");
        else if (input.Quantity is { } qty)
        {
            if (qty <= 0) errors.AddOnce("quantity", "Enter a quantity above zero.");
            else if (instrument is not null && !BrokerageMath.HasAtMostDecimals(qty, instrument.QuantityDecimals))
                errors.AddOnce("quantity", instrument.QuantityDecimals == 0 ? "Use whole shares." : $"Use at most {instrument.QuantityDecimals} decimals.");
            quantity = qty;
        }
        else if (input.Notional is { } notional)
        {
            if (type != OrderTypes.Market) errors.AddOnce("notional", "An amount can only be used with a market order.");
            else if (notional <= 0) errors.AddOnce("notional", "Enter an amount above zero.");
            else if (instrument is not null && quote is not null)
            {
                quantity = BrokerageMath.FloorQuantity(notional / quote.Price, instrument.QuantityDecimals);
                if (quantity <= 0) errors.AddOnce("notional", "The amount is too small for one unit at the current price.");
            }
        }
        else errors.AddOnce("quantity", "Enter a quantity or an amount.");

        if (errors.Count > 0 || instrument is null || quote is null) return (null, errors);
        var estimate = type switch
        {
            OrderTypes.Limit or OrderTypes.StopLimit => input.LimitPrice!.Value,
            OrderTypes.Stop => input.StopPrice!.Value,
            _ => quote.Price
        };
        // A price far from the market is almost always a typing mistake.
        foreach (var (field, price) in new[] { ("limitPrice", input.LimitPrice), ("stopPrice", input.StopPrice) })
        {
            if (price is { } p && Math.Abs(p - quote.Price) > quote.Price * PriceCollar)
                errors.AddOnce(field, $"Stay within {PriceCollar * 100:0}% of the current price ({BrokerageMath.Plain(quote.Price)}).");
        }
        if (errors.Count > 0) return (null, errors);
        return (new ParsedOrder(instrument, side, type, tif, quantity, input.LimitPrice, input.StopPrice, clientOrderId, quote.Price, estimate), errors);
    }

    private async Task<CheckResult> CheckAsync(BrokerageAccount account, ParsedOrder order, BrokerageSettings settings, CancellationToken ct, Guid? excludeOrder = null)
    {
        var problems = new CmsValidationErrors();
        var value = BrokerageMath.ValueMinor(order.Quantity, order.EstimatePrice);
        var fee = BrokerageMath.Fee(value, settings.FeeBasisPoints, settings.FeeMinimumMinor);
        if (!settings.TradingEnabled) problems.AddOnce("trading", "Trading is paused. Try again later.");
        if (account.Status == AccountStatuses.Closed) problems.AddOnce("account", "This account is closed.");
        else if (account.Status == AccountStatuses.Restricted && order.Side == OrderSides.Buy) problems.AddOnce("account", "This account may only sell for now.");
        if (order.Instrument.Status == InstrumentStatuses.Halted) problems.AddOnce("symbol", "Trading in this instrument is halted.");
        if (order.Instrument.Currency != account.BaseCurrency) problems.AddOnce("symbol", $"This account trades in {account.BaseCurrency} only.");
        if (value > settings.MaxOrderValueMinor)
            problems.AddOnce("quantity", $"One order may be worth at most {BrokerageMath.FromMinor(settings.MaxOrderValueMinor):N2} {settings.Currency}.");
        var open = await _db.BrokerageOrders.CountAsync(o => o.AccountId == account.Id && o.Id != excludeOrder && OrderStatuses.Open.Contains(o.Status), ct);
        if (excludeOrder is null && open >= settings.MaxOpenOrders) problems.AddOnce("orders", $"You have {open} open orders; the most is {settings.MaxOpenOrders}.");

        var cash = await _ledger.CashAsync(account.Id, account.BaseCurrency, ct);
        var reserved = await _db.BrokerageOrders.AsNoTracking()
            .Where(o => o.AccountId == account.Id && o.Id != excludeOrder && o.Side == OrderSides.Buy && OrderStatuses.Open.Contains(o.Status))
            .SumAsync(o => o.ReservedCashMinor, ct);
        var available = cash - reserved;
        long reservation = 0;
        decimal sellable = 0;
        if (order.Side == OrderSides.Buy)
        {
            var worst = BrokerageMath.WorstBuyPrice(order.Type, order.CurrentPrice, order.LimitPrice, order.StopPrice);
            reservation = BrokerageMath.Reservation(order.Quantity, worst, 0, 0, settings.FeeBasisPoints, settings.FeeMinimumMinor);
            if (reservation > available)
                problems.AddOnce("quantity", $"Not enough buying power: this order needs up to {BrokerageMath.FromMinor(reservation):N2} and {BrokerageMath.FromMinor(Math.Max(0, available)):N2} {account.BaseCurrency} is available.");
        }
        else
        {
            var holding = await _ledger.HoldingAsync(account.Id, order.Instrument.Id, ct);
            var reservedShares = await _db.BrokerageOrders.AsNoTracking()
                .Where(o => o.AccountId == account.Id && o.Id != excludeOrder && o.InstrumentId == order.Instrument.Id && o.Side == OrderSides.Sell && OrderStatuses.Open.Contains(o.Status))
                .SumAsync(o => o.Quantity - o.FilledQuantity, ct);
            sellable = Math.Max(0, (holding?.Quantity ?? 0) - reservedShares);
            if (order.Quantity > sellable)
                problems.AddOnce("quantity", sellable == 0 ? "You don't hold shares of this instrument to sell." : $"You can sell at most {BrokerageMath.Plain(sellable)}.");
        }
        return new CheckResult(value, fee, reservation, available, sellable, problems);
    }

    internal async Task<PlacedOrder> PlaceForAccountAsync(BrokerageAccount account, PlaceOrderInput input, string placedBy, CancellationToken ct)
    {
        // The same client order id returns the first order instead of placing a second one.
        var requestedId = input.ClientOrderId?.Trim();
        if (!string.IsNullOrEmpty(requestedId))
        {
            var existing = await _db.BrokerageOrders.AsNoTracking().FirstOrDefaultAsync(o => o.AccountId == account.Id && o.ClientOrderId == requestedId, ct);
            if (existing is not null)
            {
                var instrument = await _db.BrokerageInstruments.AsNoTracking().FirstAsync(i => i.Id == existing.InstrumentId, ct);
                var same = instrument.Symbol == (input.Symbol ?? string.Empty).Trim().ToUpperInvariant()
                    && existing.Side == (input.Side ?? string.Empty).Trim().ToLowerInvariant()
                    && (input.Quantity is null || existing.Quantity == input.Quantity);
                if (!same) throw CmsException.Conflict("DUPLICATE_CLIENT_ORDER_ID", "Another order already uses this client order id.");
                return new PlacedOrder(await ToDtoAsync(existing, ct), Repeated: true);
            }
        }

        var (parsed, problems) = await ParseAsync(account, input, ct);
        if (parsed is null) throw CmsException.Invalid("Check the order.", problems);
        var settings = await SettingsAsync(ct);
        var checks = await CheckAsync(account, parsed, settings, ct);
        if (checks.Problems.ContainsKey("trading")) throw CmsException.Conflict("TRADING_PAUSED", checks.Problems["trading"]);
        if (checks.Problems.Count > 0) throw CmsException.Invalid("The order can't be placed.", checks.Problems);

        var userId = _access.Context.UserId;
        var adapter = _adapters.Default;
        var order = new BrokerageOrder
        {
            AccountId = account.Id, InstrumentId = parsed.Instrument.Id, ClientOrderId = parsed.ClientOrderId, Side = parsed.Side, Type = parsed.Type,
            TimeInForce = parsed.TimeInForce, Quantity = parsed.Quantity, LimitPrice = parsed.LimitPrice, StopPrice = parsed.StopPrice,
            Status = OrderStatuses.New, TradingDay = DateOnly.FromDateTime(DateTime.UtcNow), Adapter = adapter.Key, PlacedBy = placedBy, CreatedById = userId
        };
        _db.BrokerageOrders.Add(order);
        AddEvent(order, 1, null, OrderStatuses.New, "placed", null, new { parsed.CurrentPrice, estimatedValueMinor = checks.ValueMinor });

        var submit = await adapter.SubmitAsync(order, parsed.Instrument, account.Number, ct);
        if (submit.Accepted)
        {
            Move(order, OrderStatuses.Accepted, "accepted", null, new { brokerOrderId = submit.BrokerOrderId });
            order.BrokerOrderId = submit.BrokerOrderId;
            order.ReservedCashMinor = checks.ReservationMinor;
        }
        else
        {
            Move(order, OrderStatuses.Rejected, "rejected", submit.RejectReason, null);
            order.RejectReason = submit.RejectReason;
            order.ClosedAtUtc = DateTime.UtcNow;
        }
        // The account's version guards its buying power: two orders placed at once can't both spend the same cash.
        var tracked = await _db.BrokerageAccounts.FirstAsync(a => a.Id == account.Id, ct);
        tracked.Version++;
        if (placedBy == "staff")
            CmsAudit.Add(_db, _access.Context, "brokerage.order.place", "brokerage-order", order.Id.ToString(), new { account = account.Number, parsed.Instrument.Symbol });
        StageStatus(order, parsed.Instrument.Symbol, OrderStatuses.New);
        await SaveAsync(ct);

        if (order.Status == OrderStatuses.Accepted) await EvaluateOrderAsync(order.Id, ct);
        return new PlacedOrder(await ToDtoAsync(await _db.BrokerageOrders.AsNoTracking().FirstAsync(o => o.Id == order.Id, ct), ct), Repeated: false);
    }

    // ------------------------------------------------------------------ changing and cancelling

    private async Task ModifyAsync(BrokerageAccount account, BrokerageOrder order, ModifyOrderInput input, CancellationToken ct)
    {
        if (!OrderStatuses.IsOpen(order.Status)) throw CmsException.Conflict("ORDER_CLOSED", "This order can't be changed any more.");
        if (order.Type == OrderTypes.Market) throw CmsException.Conflict("ORDER_NOT_CHANGEABLE", "A market order can't be changed; cancel it instead.");
        var instrument = await _db.BrokerageInstruments.AsNoTracking().FirstAsync(i => i.Id == order.InstrumentId, ct);
        var input2 = new PlaceOrderInput
        {
            Symbol = instrument.Symbol, Side = order.Side, Type = order.Type, TimeInForce = order.TimeInForce, ClientOrderId = order.ClientOrderId,
            Quantity = input.Quantity ?? order.Quantity,
            LimitPrice = order.Type is OrderTypes.Limit or OrderTypes.StopLimit ? input.LimitPrice ?? order.LimitPrice : null,
            StopPrice = order.Type is OrderTypes.Stop or OrderTypes.StopLimit ? input.StopPrice ?? order.StopPrice : null
        };
        if (input.LimitPrice is not null && order.Type is not (OrderTypes.Limit or OrderTypes.StopLimit))
            throw CmsException.Invalid("Check the change.", new { limitPrice = "This order has no limit price." });
        if (input.StopPrice is not null && order.Type is not (OrderTypes.Stop or OrderTypes.StopLimit))
            throw CmsException.Invalid("Check the change.", new { stopPrice = "This order has no stop price." });
        if (input2.Quantity <= order.FilledQuantity)
            throw CmsException.Invalid("Check the change.", new { quantity = $"Already {BrokerageMath.Plain(order.FilledQuantity)} filled; the new quantity must be more." });
        var (parsed, problems) = await ParseAsync(account, input2, ct);
        if (parsed is null) throw CmsException.Invalid("Check the change.", problems);
        // Check the part that is still open, as if it were a new order, leaving this order's own reservation out.
        var remainder = parsed with { Quantity = parsed.Quantity - order.FilledQuantity };
        var settings = await SettingsAsync(ct);
        var checks = await CheckAsync(account, remainder, settings, ct, excludeOrder: order.Id);
        if (checks.Problems.Count > 0) throw CmsException.Invalid("The change can't be made.", checks.Problems);

        var before = new { order.Quantity, order.LimitPrice, order.StopPrice };
        order.Quantity = parsed.Quantity;
        order.LimitPrice = parsed.LimitPrice;
        order.StopPrice = parsed.StopPrice;
        if (order.Side == OrderSides.Buy)
        {
            var worst = BrokerageMath.WorstBuyPrice(order.Type, parsed.CurrentPrice, order.LimitPrice, order.StopPrice);
            order.ReservedCashMinor = BrokerageMath.Reservation(order.Quantity - order.FilledQuantity, worst, order.FilledValueMinor, order.FeesMinor,
                settings.FeeBasisPoints, settings.FeeMinimumMinor);
        }
        await AddEventAsync(order, order.Status, order.Status, "modified", null, new { before, after = new { order.Quantity, order.LimitPrice, order.StopPrice } }, ct);
        order.Version++;
        (await _db.BrokerageAccounts.FirstAsync(a => a.Id == account.Id, ct)).Version++;
        await SaveAsync(ct);
    }

    private async Task CancelAsync(BrokerageOrder order, string reason, CancellationToken ct, bool audit = false)
    {
        if (!OrderStatuses.IsOpen(order.Status)) throw CmsException.Conflict("ORDER_CLOSED", "This order is already closed.");
        var from = order.Status;
        await AddEventAsync(order, from, OrderStatuses.Cancelled, "cancelled", reason, null, ct);
        order.Status = OrderStatuses.Cancelled;
        order.ReservedCashMinor = 0;
        order.ClosedAtUtc = DateTime.UtcNow;
        order.Version++;
        if (order.BrokerOrderId is not null) await _adapters.Get(order.Adapter).CancelAsync(order.BrokerOrderId, ct);
        var symbol = await _db.BrokerageInstruments.AsNoTracking().Where(i => i.Id == order.InstrumentId).Select(i => i.Symbol).FirstAsync(ct);
        if (audit)
            CmsAudit.Add(_db, _access.Context, "brokerage.order.cancel", "brokerage-order", order.Id.ToString(), new { symbol, reason });
        StageStatus(order, symbol, from, reason);
        await SaveAsync(ct);
    }

    // ------------------------------------------------------------------ the engine

    /// <summary>Works every open order of an instrument at its current price. Returns the number of fills.</summary>
    public async Task<int> EvaluateInstrumentAsync(Guid instrumentId, CancellationToken ct)
    {
        var ids = await _db.BrokerageOrders.AsNoTracking()
            .Where(o => o.InstrumentId == instrumentId && OrderStatuses.Open.Contains(o.Status))
            .OrderBy(o => o.CreatedAtUtc).Select(o => o.Id).ToListAsync(ct);
        var fills = 0;
        foreach (var id in ids)
        {
            try { fills += await EvaluateOrderAsync(id, ct); }
            catch (CmsException ex) when (ex.Code == "CONCURRENT_CHANGE") { /* someone else worked or cancelled it; next run picks it up */ }
        }
        return fills;
    }

    /// <summary>Triggers and fills one order if the current price allows. One fill per call.</summary>
    public async Task<int> EvaluateOrderAsync(Guid orderId, CancellationToken ct)
    {
        var order = await _db.BrokerageOrders.FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null || !OrderStatuses.IsOpen(order.Status)) return 0;
        var instrument = await _db.BrokerageInstruments.AsNoTracking().FirstAsync(i => i.Id == order.InstrumentId, ct);
        if (instrument.Status != InstrumentStatuses.Active) return 0;
        var settings = await SettingsAsync(ct);
        if (!settings.TradingEnabled) return 0;
        var quote = await _market.QuoteAsync(instrument.Id, ct);
        if (quote is null) return 0;
        var (trigger, tradePrice) = BrokerageMath.Evaluate(order.Type, order.Status, order.Side, quote.Price, order.LimitPrice, order.StopPrice);
        if (trigger)
        {
            var from = order.Status;
            await AddEventAsync(order, from, OrderStatuses.Triggered, "triggered", null, new { price = quote.Price }, ct);
            order.Status = OrderStatuses.Triggered;
            order.Version++;
            StageStatus(order, instrument.Symbol, from);
        }
        if (tradePrice is not { } price)
        {
            if (trigger) await SaveAsync(ct);
            return 0;
        }

        var account = await _db.BrokerageAccounts.FirstAsync(a => a.Id == order.AccountId, ct);
        var adapter = _adapters.Get(order.Adapter);
        var remaining = order.Quantity - order.FilledQuantity;
        var working = new BrokerWorkingOrder(order.BrokerOrderId ?? order.Id.ToString("N"), account.Number, instrument.Symbol, order.Side, remaining,
            instrument.QuantityDecimals, instrument.Currency, instrument.SimulationBehaviour);
        var quantity = Math.Min(remaining, adapter.FillQuantity(working));
        var value = BrokerageMath.ValueMinor(quantity, price);
        var fee = BrokerageMath.FillFee(order.FilledValueMinor, order.FeesMinor, value, settings.FeeBasisPoints, settings.FeeMinimumMinor);

        // The client ledger is the truth: a fill that the account can't pay for, or shares it doesn't hold, don't happen.
        string? shortfall = null;
        BrokerageLedger.Holding? holding = null;
        if (order.Side == OrderSides.Buy)
        {
            var cash = await _ledger.CashAsync(account.Id, instrument.Currency, ct);
            if (cash < value + fee) shortfall = "Not enough cash at the fill price; the rest of the order was cancelled.";
        }
        else
        {
            holding = await _ledger.HoldingAsync(account.Id, instrument.Id, ct);
            if ((holding?.Quantity ?? 0) < quantity) shortfall = "Not enough shares held; the rest of the order was cancelled.";
        }
        if (shortfall is not null)
        {
            var from = order.Status;
            await AddEventAsync(order, from, OrderStatuses.Cancelled, "cancelled", shortfall, new { price }, ct);
            order.Status = OrderStatuses.Cancelled;
            order.RejectReason = shortfall;
            order.ReservedCashMinor = 0;
            order.ClosedAtUtc = DateTime.UtcNow;
            order.Version++;
            StageStatus(order, instrument.Symbol, from, shortfall);
            await SaveAsync(ct);
            return 0;
        }

        var fill = await adapter.RecordFillAsync(working, quantity, price, value, fee, ct);
        var execution = new BrokerageExecution
        {
            OrderId = order.Id, AccountId = account.Id, InstrumentId = instrument.Id, ExecId = fill.ExecId, Side = order.Side, Quantity = quantity,
            Price = price, ValueMinor = value, FeeMinor = fee, Currency = instrument.Currency, Venue = fill.Venue,
            PriceSource = quote.Source, ExecutedAtUtc = fill.ExecutedAtUtc
        };
        var lines = order.Side == OrderSides.Buy
            ? new List<BrokerageLedger.Line>
            {
                new(account.Id, null, LedgerBooks.Cash, instrument.Currency, -(value + fee)),
                new(null, HouseAccounts.SimStreet, LedgerBooks.Cash, instrument.Currency, value),
                new(null, HouseAccounts.Fees, LedgerBooks.Cash, instrument.Currency, fee),
                new(account.Id, null, LedgerBooks.Securities, instrument.Currency, 0, instrument.Id, quantity, value + fee),
                new(null, HouseAccounts.SimStreet, LedgerBooks.Securities, instrument.Currency, 0, instrument.Id, -quantity, -(value + fee)),
            }
            : SellLines(account.Id, instrument, quantity, value, fee, BrokerageMath.CostOfSale(holding!.Quantity, holding.CostMinor, quantity));
        var side = order.Side == OrderSides.Buy ? "Bought" : "Sold";
        var entry = await _ledger.AddAsync(BrokerageEntryTypes.Trade, $"{side} {quantity:0.######} {instrument.Symbol} at {price:0.######}",
            $"exec:{fill.ExecId}", lines, account.Id, order.Id, execution.Id, _access.Context.UserId, ct)
            ?? throw new InvalidOperationException("The execution was already booked.");
        execution.LedgerEntryId = entry.Id;
        _db.BrokerageExecutions.Add(execution);

        var previous = order.Status;
        order.FilledQuantity += quantity;
        order.FilledValueMinor += value;
        order.FeesMinor += fee;
        var done = order.FilledQuantity >= order.Quantity;
        var next = done ? OrderStatuses.Filled : OrderStatuses.PartiallyFilled;
        await AddEventAsync(order, previous, next, "fill", null, new { execId = fill.ExecId, quantity, price, valueMinor = value, feeMinor = fee }, ct);
        order.Status = next;
        if (done)
        {
            order.ReservedCashMinor = 0;
            order.ClosedAtUtc = DateTime.UtcNow;
        }
        else if (order.Side == OrderSides.Buy)
        {
            var worst = BrokerageMath.WorstBuyPrice(order.Type, quote.Price, order.LimitPrice, order.StopPrice);
            order.ReservedCashMinor = BrokerageMath.Reservation(order.Quantity - order.FilledQuantity, worst, order.FilledValueMinor, order.FeesMinor,
                settings.FeeBasisPoints, settings.FeeMinimumMinor);
        }
        order.Version++;
        account.Version++;
        PlatformEvents.Stage(_db, "brokerage.order.executed", 1, new
        {
            executionId = execution.Id, execId = fill.ExecId, orderId = order.Id, accountId = account.Id, symbol = instrument.Symbol, side = order.Side,
            quantity, price, valueMinor = value, feeMinor = fee, currency = instrument.Currency, ledgerEntryId = entry.Id, mode = BrokerageModes.Simulation
        }, _access.Context, idempotencyKey: $"exec:{fill.ExecId}");
        if (next != previous) StageStatus(order, instrument.Symbol, previous);
        await SaveAsync(ct);
        return 1;
    }

    private static List<BrokerageLedger.Line> SellLines(Guid accountId, BrokerageInstrument instrument, decimal quantity, long value, long fee, long cost) => new()
    {
        new(accountId, null, LedgerBooks.Cash, instrument.Currency, value - fee),
        new(null, HouseAccounts.SimStreet, LedgerBooks.Cash, instrument.Currency, -value),
        new(null, HouseAccounts.Fees, LedgerBooks.Cash, instrument.Currency, fee),
        new(accountId, null, LedgerBooks.Securities, instrument.Currency, 0, instrument.Id, -quantity, -cost),
        new(null, HouseAccounts.SimStreet, LedgerBooks.Securities, instrument.Currency, 0, instrument.Id, quantity, cost),
    };

    /// <summary>Day orders from an earlier trading day expire, and their held-back cash is released.</summary>
    public async Task<int> ExpireAsync(DateOnly today, CancellationToken ct, Guid? accountId = null)
    {
        var orders = await _db.BrokerageOrders
            .Where(o => o.TimeInForce == TimeInForces.Day && o.TradingDay < today && OrderStatuses.Open.Contains(o.Status)
                && (accountId == null || o.AccountId == accountId))
            .Take(200).ToListAsync(ct);
        if (orders.Count == 0) return 0;
        var symbols = await _db.BrokerageInstruments.AsNoTracking().Where(i => orders.Select(o => o.InstrumentId).Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Symbol, ct);
        foreach (var order in orders)
        {
            var from = order.Status;
            await AddEventAsync(order, from, OrderStatuses.Expired, "expired", "The trading day ended.", null, ct);
            order.Status = OrderStatuses.Expired;
            order.ReservedCashMinor = 0;
            order.ClosedAtUtc = DateTime.UtcNow;
            order.Version++;
            StageStatus(order, symbols.GetValueOrDefault(order.InstrumentId, "?"), from, "The trading day ended.");
        }
        try { await SaveAsync(ct); }
        catch (CmsException ex) when (ex.Code == "CONCURRENT_CHANGE") { return 0; }
        return orders.Count;
    }

    // ------------------------------------------------------------------ helpers

    private void Move(BrokerageOrder order, string to, string kind, string? reason, object? data)
    {
        var sequence = _db.BrokerageOrderEvents.Local.Count(e => e.OrderId == order.Id) + 1;
        AddEvent(order, sequence, order.Status, to, kind, reason, data);
        order.Status = to;
    }

    private async Task AddEventAsync(BrokerageOrder order, string? from, string to, string kind, string? reason, object? data, CancellationToken ct)
    {
        if (from is not null && from != to && !BrokerageMath.CanMove(from, to))
            throw new InvalidOperationException($"An order can't move from {from} to {to}.");
        var saved = await _db.BrokerageOrderEvents.AsNoTracking().Where(e => e.OrderId == order.Id).MaxAsync(e => (int?)e.Sequence, ct) ?? 0;
        var local = _db.BrokerageOrderEvents.Local.Where(e => e.OrderId == order.Id).Select(e => e.Sequence).DefaultIfEmpty(0).Max();
        AddEvent(order, Math.Max(saved, local) + 1, from, to, kind, reason, data);
    }

    private void AddEvent(BrokerageOrder order, int sequence, string? from, string to, string kind, string? reason, object? data) =>
        _db.BrokerageOrderEvents.Add(new BrokerageOrderEvent
        {
            OrderId = order.Id, Sequence = sequence, FromStatus = from, ToStatus = to, Kind = kind,
            Reason = reason is { Length: > 300 } ? reason[..300] : reason,
            DataJson = data is null ? null : JsonSerializer.Serialize(data, JsonOptions), ActorUserId = _access.Context.UserId
        });

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private void StageStatus(BrokerageOrder order, string symbol, string? from, string? reason = null) =>
        PlatformEvents.Stage(_db, "brokerage.order.status", 1, new
        {
            orderId = order.Id, accountId = order.AccountId, clientOrderId = order.ClientOrderId, symbol, side = order.Side, type = order.Type,
            quantity = order.Quantity, filledQuantity = order.FilledQuantity, from, status = order.Status, reason, mode = BrokerageModes.Simulation
        }, _access.Context);

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            throw CmsException.Conflict("CONCURRENT_CHANGE", "The account or order changed at the same moment. Try again.");
        }
    }

    internal async Task<BrokerageSettings> SettingsAsync(CancellationToken ct) =>
        await _db.BrokerageSettings.AsNoTracking().OrderBy(s => s.CreatedAtUtc).FirstOrDefaultAsync(ct) ?? new BrokerageSettings();

    private async Task<BrokerageAccount> OwnAccountAsync(CancellationToken ct)
    {
        var userId = _access.RequireUserId();
        return await _db.BrokerageAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.OwnerUserId == userId && a.Mode == BrokerageModes.Simulation, ct)
            ?? throw CmsException.NotFound("Your practice account");
    }

    private async Task<PagedDto<OrderDto>> ListAsync(IQueryable<BrokerageOrder> orders, OrderQuery query, CancellationToken ct)
    {
        var status = query.Status?.Trim().ToLowerInvariant();
        if (status == "open") orders = orders.Where(o => OrderStatuses.Open.Contains(o.Status));
        else if (status == "closed") orders = orders.Where(o => OrderStatuses.Final.Contains(o.Status));
        else if (!string.IsNullOrEmpty(status)) orders = orders.Where(o => o.Status == status);
        if (!string.IsNullOrWhiteSpace(query.Symbol))
        {
            var symbol = query.Symbol.Trim().ToUpperInvariant();
            var ids = await _db.BrokerageInstruments.AsNoTracking().Where(i => i.Symbol == symbol).Select(i => i.Id).ToListAsync(ct);
            orders = orders.Where(o => ids.Contains(o.InstrumentId));
        }
        var page = Math.Max(1, query.Page);
        var size = Math.Clamp(query.PageSize, 1, 200);
        var total = await orders.CountAsync(ct);
        var items = await orders.OrderByDescending(o => o.CreatedAtUtc).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new PagedDto<OrderDto>(await ToDtosAsync(items, ct), total, page, size);
    }

    private async Task<OrderDetailDto> DetailAsync(BrokerageOrder order, CancellationToken ct)
    {
        var events = await _db.BrokerageOrderEvents.AsNoTracking().Where(e => e.OrderId == order.Id).OrderBy(e => e.Sequence)
            .Select(e => new OrderEventDto(e.Sequence, e.FromStatus, e.ToStatus, e.Kind, e.Reason, e.CreatedAtUtc)).ToListAsync(ct);
        var executions = await ExecutionsAsync(_db.BrokerageExecutions.AsNoTracking().Where(x => x.OrderId == order.Id), ct);
        return new OrderDetailDto(await ToDtoAsync(order, ct), events, executions);
    }

    internal async Task<List<ExecutionDto>> ExecutionsAsync(IQueryable<BrokerageExecution> query, CancellationToken ct)
    {
        var rows = await query.OrderByDescending(x => x.ExecutedAtUtc).Take(500).ToListAsync(ct);
        var symbols = await _db.BrokerageInstruments.AsNoTracking().Where(i => rows.Select(r => r.InstrumentId).Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Symbol, ct);
        var entryIds = rows.Select(r => r.LedgerEntryId).ToList();
        var numbers = await _db.BrokerageLedgerEntries.AsNoTracking().Where(e => entryIds.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => e.Number, ct);
        return rows.Select(x => new ExecutionDto(x.Id, x.ExecId, x.OrderId, symbols.GetValueOrDefault(x.InstrumentId, "?"), x.Side, BrokerageMath.Clean(x.Quantity), BrokerageMath.Clean(x.Price),
            BrokerageMath.Money(x.ValueMinor, x.Currency), BrokerageMath.Money(x.FeeMinor, x.Currency), x.Venue, x.PriceSource,
            DateTime.SpecifyKind(x.ExecutedAtUtc, DateTimeKind.Utc), numbers.GetValueOrDefault(x.LedgerEntryId))).ToList();
    }

    internal async Task<OrderDto> ToDtoAsync(BrokerageOrder order, CancellationToken ct) => (await ToDtosAsync(new List<BrokerageOrder> { order }, ct))[0];

    internal async Task<List<OrderDto>> ToDtosAsync(List<BrokerageOrder> orders, CancellationToken ct)
    {
        var instrumentIds = orders.Select(o => o.InstrumentId).Distinct().ToList();
        var accountIds = orders.Select(o => o.AccountId).Distinct().ToList();
        var instruments = await _db.BrokerageInstruments.AsNoTracking().Where(i => instrumentIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, ct);
        var accounts = await _db.BrokerageAccounts.AsNoTracking().Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.Number, ct);
        return orders.Select(o =>
        {
            var instrument = instruments[o.InstrumentId];
            var open = OrderStatuses.IsOpen(o.Status);
            return new OrderDto(o.Id, o.ClientOrderId, accounts.GetValueOrDefault(o.AccountId, "?"), instrument.Symbol, instrument.Name, o.Side, o.Type,
                o.TimeInForce, BrokerageMath.Clean(o.Quantity), BrokerageMath.Clean(o.LimitPrice), BrokerageMath.Clean(o.StopPrice), o.Status, BrokerageMath.Clean(o.FilledQuantity),
                o.FilledQuantity > 0 ? BrokerageMath.AveragePrice(o.FilledValueMinor, o.FilledQuantity) : null,
                BrokerageMath.Money(o.FilledValueMinor, instrument.Currency), BrokerageMath.Money(o.FeesMinor, instrument.Currency),
                BrokerageMath.Money(o.ReservedCashMinor, instrument.Currency), o.RejectReason, o.TradingDay, o.PlacedBy,
                DateTime.SpecifyKind(o.CreatedAtUtc, DateTimeKind.Utc), o.ClosedAtUtc is { } c ? DateTime.SpecifyKind(c, DateTimeKind.Utc) : null,
                open, open && o.Type != OrderTypes.Market, o.Version);
        }).ToList();
    }
}
