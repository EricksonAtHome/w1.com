using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1")]
[Produces("application/json")]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;
    private readonly IMonetizationService _monetizationService;
    private readonly ICurrentUserService _currentUser;

    public PaymentsController(
        IPaymentService paymentService,
        IMonetizationService monetizationService,
        ICurrentUserService currentUser)
    {
        _paymentService = paymentService;
        _monetizationService = monetizationService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Process a financial transaction / payment with idempotency guarantee
    /// </summary>
    [Authorize]
    [HttpPost("payments")]
    public async Task<IActionResult> ProcessPayment(
        [FromBody] CreatePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKeyHeader,
        [FromHeader(Name = "X-Idempotency-Key")] string? xIdempotencyKeyHeader,
        CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var key = !string.IsNullOrWhiteSpace(idempotencyKeyHeader)
            ? idempotencyKeyHeader
            : (!string.IsNullOrWhiteSpace(xIdempotencyKeyHeader) ? xIdempotencyKeyHeader : request.IdempotencyKey);

        var finalRequest = request with { IdempotencyKey = key };

        var result = await _paymentService.ProcessPaymentAsync(_currentUser.UserId.Value, finalRequest, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// Retrieve payment receipt and ledger details by ID
    /// </summary>
    [Authorize]
    [HttpGet("payments/{id:guid}")]
    public async Task<IActionResult> GetPayment(Guid id, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var isAdmin = _currentUser.IsInRole(UserRole.Admin) || _currentUser.IsInRole(UserRole.SuperAdmin);
        var payment = await _paymentService.GetPaymentByIdAsync(id, _currentUser.UserId.Value, isAdmin, ct);
        if (payment == null)
            return NotFound(new { error = "Payment not found." });

        return Ok(payment);
    }

    /// <summary>
    /// Request creator earnings payout
    /// </summary>
    [Authorize]
    [HttpPost("creators/me/payouts")]
    public async Task<IActionResult> RequestPayout([FromBody] RequestPayoutDto request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var result = await _monetizationService.RequestPayoutAsync(_currentUser.UserId.Value, request, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }

    /// <summary>
    /// List all payouts requested by current creator
    /// </summary>
    [Authorize]
    [HttpGet("creators/me/payouts")]
    public async Task<IActionResult> GetCreatorPayouts(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var payouts = await _monetizationService.GetCreatorPayoutsAsync(_currentUser.UserId.Value, ct);
        return Ok(payouts);
    }

    /// <summary>
    /// Get creator revenue breakdown, balance, and earnings
    /// </summary>
    [Authorize]
    [HttpGet("creators/me/revenue")]
    public async Task<IActionResult> GetCreatorRevenue(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var settings = await _monetizationService.GetCreatorMonetizationSettingsAsync(_currentUser.UserId.Value, ct);
        var earnings = await _monetizationService.GetCreatorEarningsAsync(_currentUser.UserId.Value, ct);

        return Ok(new
        {
            creatorId = settings.CreatorId,
            currency = settings.Currency,
            totalRevenue = settings.TotalRevenue,
            availableBalance = settings.AvailableBalance,
            subscriberCount = settings.SubscriberCount,
            earnings
        });
    }

    /// <summary>
    /// Webhook ingestion endpoint for external payment providers (Stripe, Apple, Google, Simulated)
    /// </summary>
    [HttpPost("webhooks/{provider}")]
    public async Task<IActionResult> ProcessWebhook(string provider, CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var payload = await reader.ReadToEndAsync(ct);

        var signature = Request.Headers["X-Signature"].FirstOrDefault()
            ?? Request.Headers["Stripe-Signature"].FirstOrDefault();

        var result = await _paymentService.ProcessWebhookAsync(provider, signature, payload, ct);
        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new { received = true });
    }
}
