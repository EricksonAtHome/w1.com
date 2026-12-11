using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ArabicDiraco.Application.Brokerage;

namespace ArabicDiraco.Api.Controllers.v1;

/// <summary>
/// DIRACO Brokerage, simulation only. <c>instruments</c> is simulated market data anyone may read. <c>me</c> is the
/// signed-in user's own practice account: simulated cash, orders and fills. <c>admin</c> is for staff with the
/// brokerage permissions. No endpoint moves real money, places a real order or touches a real broker.
/// </summary>
[ApiController]
[Route("api/v1/brokerage")]
[Authorize]
[EnableRateLimiting("cms")]
[TypeFilter(typeof(CmsExceptionFilter))]
[Produces("application/json")]
public sealed class BrokerageController : ControllerBase
{
    private readonly BrokerageAccountService _accounts;
    private readonly BrokerageOrderService _orders;
    private readonly BrokerageAdminService _admin;

    public BrokerageController(BrokerageAccountService accounts, BrokerageOrderService orders, BrokerageAdminService admin)
    {
        _accounts = accounts;
        _orders = orders;
        _admin = admin;
    }

    // ---------------------------------------------------------------- simulated market data

    [AllowAnonymous]
    [HttpGet("instruments")]
    public async Task<ActionResult<List<InstrumentDto>>> Instruments([FromQuery] string? query, CancellationToken ct) =>
        await _admin.InstrumentsAsync(query, includeDelisted: false, ct);

    [AllowAnonymous]
    [HttpGet("instruments/{symbol}")]
    public async Task<ActionResult<InstrumentDetailDto>> Instrument(string symbol, [FromQuery] int days = 130, CancellationToken ct = default) =>
        await _admin.InstrumentAsync(symbol, days, ct);

    // ---------------------------------------------------------------- my practice account

    [HttpGet("me")]
    public async Task<ActionResult<PortfolioDto>> Me(CancellationToken ct) => await _accounts.MyPortfolioAsync(ct);

    [HttpPost("me/open")]
    public async Task<ActionResult<PortfolioDto>> Open(CancellationToken ct) => await _accounts.OpenAsync(ct);

    [HttpPost("me/deposits")]
    public async Task<ActionResult<PortfolioDto>> Deposit([FromBody] CashMoveInput input, CancellationToken ct) => await _accounts.DepositAsync(input, ct);

    [HttpPost("me/withdrawals")]
    public async Task<ActionResult<PortfolioDto>> Withdraw([FromBody] CashMoveInput input, CancellationToken ct) => await _accounts.WithdrawAsync(input, ct);

    [HttpGet("me/activity")]
    public async Task<ActionResult<ActivityDto>> Activity([FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        await _accounts.MyActivityAsync(page, pageSize, ct);

    [HttpGet("me/executions")]
    public async Task<ActionResult<List<ExecutionDto>>> Executions(CancellationToken ct) => await _accounts.MyExecutionsAsync(ct);

    [HttpGet("me/orders")]
    public async Task<ActionResult<PagedDto<OrderDto>>> MyOrders([FromQuery] OrderQuery query, CancellationToken ct) => await _orders.MyOrdersAsync(query, ct);

    /// <summary>Checks an order and shows its estimated value, fee and the problems that would stop it, without placing it.</summary>
    [HttpPost("me/orders/preview")]
    public async Task<ActionResult<OrderPreviewDto>> Preview([FromBody] PlaceOrderInput input, CancellationToken ct) => await _orders.PreviewAsync(input, ct);

    [HttpPost("me/orders")]
    public async Task<ActionResult<OrderDto>> Place([FromBody] PlaceOrderInput input, CancellationToken ct)
    {
        // A repeat with the same client order id returns the first order with 200; a new order is 201.
        var placed = await _orders.PlaceAsync(input, ct);
        return placed.Repeated ? Ok(placed.Order) : StatusCode(StatusCodes.Status201Created, placed.Order);
    }

    [HttpGet("me/orders/{id:guid}")]
    public async Task<ActionResult<OrderDetailDto>> MyOrder(Guid id, CancellationToken ct) => await _orders.MyOrderAsync(id, ct);

    [HttpPut("me/orders/{id:guid}")]
    public async Task<ActionResult<OrderDto>> Modify(Guid id, [FromBody] ModifyOrderInput input, CancellationToken ct) => await _orders.ModifyMineAsync(id, input, ct);

    [HttpPost("me/orders/{id:guid}/cancel")]
    public async Task<ActionResult<OrderDto>> Cancel(Guid id, CancellationToken ct) => await _orders.CancelMineAsync(id, ct);

    // ---------------------------------------------------------------- staff

    [HttpGet("admin/access")]
    public async Task<ActionResult<BrokerageAccessDto>> Access(CancellationToken ct) => await _admin.AccessAsync(ct);

    [HttpGet("admin/overview")]
    public async Task<ActionResult<BrokerageOverviewDto>> Overview(CancellationToken ct) => await _admin.OverviewAsync(ct);

    [HttpGet("admin/accounts")]
    public async Task<ActionResult<PagedDto<AdminAccountDto>>> Accounts([FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        await _accounts.AdminAccountsAsync(search, status, page, pageSize, ct);

    [HttpGet("admin/accounts/{id:guid}")]
    public async Task<ActionResult<AdminAccountDetailDto>> Account(Guid id, CancellationToken ct) => await _accounts.AdminAccountAsync(id, ct);

    [HttpPut("admin/accounts/{id:guid}/status")]
    public async Task<ActionResult<AdminAccountDto>> AccountStatus(Guid id, [FromBody] AccountStatusInput input, CancellationToken ct) =>
        await _accounts.SetStatusAsync(id, input, ct);

    [HttpGet("admin/orders")]
    public async Task<ActionResult<PagedDto<OrderDto>>> Orders([FromQuery] OrderQuery query, CancellationToken ct) => await _orders.AdminOrdersAsync(query, ct);

    [HttpGet("admin/orders/{id:guid}")]
    public async Task<ActionResult<OrderDetailDto>> Order(Guid id, CancellationToken ct) => await _orders.AdminOrderAsync(id, ct);

    public sealed class CancelInput { public string? Reason { get; set; } }

    [HttpPost("admin/orders/{id:guid}/cancel")]
    public async Task<ActionResult<OrderDto>> AdminCancel(Guid id, [FromBody] CancelInput input, CancellationToken ct) =>
        await _orders.AdminCancelAsync(id, input.Reason, ct);

    [HttpGet("admin/instruments")]
    public async Task<ActionResult<List<InstrumentDto>>> AdminInstruments([FromQuery] string? query, CancellationToken ct) =>
        await _admin.InstrumentsAsync(query, includeDelisted: true, ct);

    [HttpPost("admin/instruments")]
    public async Task<ActionResult<InstrumentDto>> CreateInstrument([FromBody] InstrumentInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _admin.CreateInstrumentAsync(input, ct));

    [HttpPut("admin/instruments/{symbol}")]
    public async Task<ActionResult<InstrumentDto>> UpdateInstrument(string symbol, [FromBody] InstrumentInput input, CancellationToken ct) =>
        await _admin.UpdateInstrumentAsync(symbol, input, ct);

    /// <summary>Sets a simulated price by hand, to test limit and stop orders, and works the open orders at it.</summary>
    [HttpPost("admin/instruments/{symbol}/price")]
    public async Task<ActionResult<InstrumentDto>> SetPrice(string symbol, [FromBody] SetPriceInput input, CancellationToken ct) =>
        await _admin.SetPriceAsync(symbol, input, ct);

    [HttpPost("admin/market/step")]
    public async Task<ActionResult<object>> Step(CancellationToken ct) => new { moved = await _admin.StepMarketAsync(ct) };

    [HttpGet("admin/settings")]
    public async Task<ActionResult<SettingsDto>> Settings(CancellationToken ct) => await _admin.SettingsAsync(ct);

    [HttpPut("admin/settings")]
    public async Task<ActionResult<SettingsDto>> UpdateSettings([FromBody] SettingsInput input, CancellationToken ct) => await _admin.UpdateSettingsAsync(input, ct);

    [HttpGet("admin/reconciliation")]
    public async Task<ActionResult<ReconciliationDto>> Reconciliation(CancellationToken ct) => await _admin.ReconciliationAsync(ct);

    [HttpPost("admin/reconciliation/runs")]
    public async Task<ActionResult<ReconciliationDto>> RunReconciliation(CancellationToken ct) => await _admin.RunReconciliationAsync(ct);

    [HttpPost("admin/reconciliation/breaks/{id:guid}/resolve")]
    public async Task<ActionResult<ReconciliationBreakDto>> ResolveBreak(Guid id, [FromBody] ResolveBreakInput input, CancellationToken ct) =>
        await _admin.ResolveBreakAsync(id, input, ct);
}
