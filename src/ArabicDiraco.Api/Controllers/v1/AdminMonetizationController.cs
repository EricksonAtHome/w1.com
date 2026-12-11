using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/admin")]
[Produces("application/json")]
[Authorize(Policy = "AdminOnly")]
[EnableRateLimiting("admin")]
public class AdminMonetizationController : ControllerBase
{
    private readonly IMonetizationService _monetizationService;
    private readonly IApplicationDbContext _db;

    public AdminMonetizationController(
        IMonetizationService monetizationService,
        IApplicationDbContext db)
    {
        _monetizationService = monetizationService;
        _db = db;
    }

    /// <summary>
    /// List all creator subscriptions across the platform
    /// </summary>
    [HttpGet("subscriptions")]
    public async Task<IActionResult> GetAllSubscriptions(
        [FromQuery] SubscriptionStatus? status = null,
        [FromQuery] Guid? creatorId = null,
        [FromQuery] int limit = 50,
        [FromQuery] int offset = 0,
        CancellationToken ct = default)
    {
        var q = _db.CreatorSubscriptions
            .Include(s => s.Creator)
            .AsQueryable();

        if (status.HasValue) q = q.Where(s => s.Status == status.Value);
        if (creatorId.HasValue) q = q.Where(s => s.CreatorId == creatorId.Value);

        var subs = await q
            .OrderByDescending(s => s.StartedAtUtc)
            .Skip(offset)
            .Take(limit)
            .Select(s => new CreatorSubscriptionDto(
                s.Id,
                s.CreatorId,
                s.Creator.DisplayName,
                s.Creator.Username,
                s.Creator.AvatarUrl,
                s.Status,
                s.Price,
                s.Currency,
                s.StartedAtUtc,
                s.ExpiresAtUtc,
                s.CancelledAtUtc,
                s.Status == SubscriptionStatus.Active && s.ExpiresAtUtc >= DateTime.UtcNow
            ))
            .ToListAsync(ct);

        return Ok(subs);
    }

    /// <summary>
    /// List financial transactions and payments
    /// </summary>
    [HttpGet("payments")]
    public async Task<IActionResult> GetAllPayments(
        [FromQuery] PaymentStatus? status = null,
        [FromQuery] Guid? creatorId = null,
        [FromQuery] int limit = 50,
        [FromQuery] int offset = 0,
        CancellationToken ct = default)
    {
        var q = _db.Payments.AsQueryable();

        if (status.HasValue) q = q.Where(p => p.Status == status.Value);
        if (creatorId.HasValue) q = q.Where(p => p.CreatorId == creatorId.Value);

        var payments = await q
            .OrderByDescending(p => p.CreatedAtUtc)
            .Skip(offset)
            .Take(limit)
            .Select(p => new PaymentDto(
                p.Id,
                p.UserId,
                p.CreatorId,
                p.Amount,
                p.Currency,
                p.Status,
                p.Provider,
                p.ProviderPaymentId,
                p.IdempotencyKey,
                p.Description,
                p.CreatedAtUtc
            ))
            .ToListAsync(ct);

        return Ok(payments);
    }

    /// <summary>
    /// List creator payout requests and their status
    /// </summary>
    [HttpGet("payouts")]
    public async Task<IActionResult> GetAllPayouts(
        [FromQuery] PayoutStatus? status = null,
        [FromQuery] Guid? creatorId = null,
        [FromQuery] int limit = 50,
        [FromQuery] int offset = 0,
        CancellationToken ct = default)
    {
        var q = _db.CreatorPayouts.AsQueryable();

        if (status.HasValue) q = q.Where(p => p.Status == status.Value);
        if (creatorId.HasValue) q = q.Where(p => p.CreatorId == creatorId.Value);

        var payouts = await q
            .OrderByDescending(p => p.RequestedAtUtc)
            .Skip(offset)
            .Take(limit)
            .Select(p => new CreatorPayoutDto(
                p.Id,
                p.CreatorId,
                p.Amount,
                p.Currency,
                p.Status,
                p.RequestedAtUtc,
                p.ProcessedAtUtc,
                p.ReferenceId
            ))
            .ToListAsync(ct);

        return Ok(payouts);
    }

    /// <summary>
    /// Platform-wide revenue summary (gross volume, platform fees, payouts, ledger stats)
    /// </summary>
    [HttpGet("creators/revenue")]
    public async Task<IActionResult> GetPlatformRevenue(CancellationToken ct)
    {
        var summary = await (_monetizationService as MonetizationService)!.GetAdminRevenueSummaryAsync(ct);
        return Ok(summary);
    }

    /// <summary>
    /// Approve or reject a creator profile for monetization features
    /// </summary>
    [HttpPut("creators/{creatorId:guid}/monetization-approval")]
    public async Task<IActionResult> SetMonetizationApproval(
        Guid creatorId,
        [FromBody] MonetizationApprovalRequest request,
        CancellationToken ct)
    {
        var profile = await _db.CreatorProfiles.FindAsync([creatorId], ct);
        if (profile == null)
            return NotFound(new { error = "Creator profile not found." });

        profile.MonetizationApprovedByAdmin = request.Approved;
        profile.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        return Ok(new
        {
            creatorId = profile.Id,
            monetizationApproved = profile.MonetizationApprovedByAdmin,
            message = request.Approved ? "Creator approved for monetization." : "Creator monetization approval revoked."
        });
    }
}
