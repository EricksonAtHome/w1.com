using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Services;

public class MonetizationService : IMonetizationService
{
    private readonly IApplicationDbContext _db;
    private readonly IAuditService _auditService;
    private readonly IEmailService _emailService;
    private readonly IPaymentAvailability _payments;

    public MonetizationService(
        IApplicationDbContext db,
        IAuditService auditService,
        IEmailService emailService,
        IPaymentAvailability payments)
    {
        _payments = payments;
        _db = db;
        _auditService = auditService;
        _emailService = emailService;
    }

    public async Task<Result<CreatorSubscriptionDto>> SubscribeToCreatorAsync(Guid userId, Guid creatorId, CancellationToken ct = default)
    {
        if (userId == creatorId)
            return Result<CreatorSubscriptionDto>.Failure("You cannot subscribe to yourself.");

        var creator = await _db.Users.Include(u => u.CreatorProfile).FirstOrDefaultAsync(u => u.Id == creatorId, ct);
        if (creator == null || creator.CreatorProfile == null)
            return Result<CreatorSubscriptionDto>.Failure("Creator profile not found.");

        var profile = creator.CreatorProfile;
        if (!profile.SubscriptionsEnabled || !profile.MonetizationApprovedByAdmin)
            return Result<CreatorSubscriptionDto>.Failure("Creator does not currently have monetization or subscriptions enabled.");

        // A subscription records a charge and the creator's earnings, so it needs a payment that really happens.
        var paymentRefusal = _payments.RefusalReason();
        if (paymentRefusal != null)
            return Result<CreatorSubscriptionDto>.Failure(paymentRefusal);

        var price = profile.DefaultSubscriptionPrice > 0 ? profile.DefaultSubscriptionPrice : 4.99m;
        var currency = profile.Currency ?? "EUR";

        var existingSub = await _db.CreatorSubscriptions
            .FirstOrDefaultAsync(s => s.UserId == userId && s.CreatorId == creatorId, ct);

        DateTime startedAt = DateTime.UtcNow;
        DateTime expiresAt = DateTime.UtcNow.AddDays(30);

        if (existingSub != null)
        {
            if (existingSub.ExpiresAtUtc > DateTime.UtcNow)
            {
                expiresAt = existingSub.ExpiresAtUtc.AddDays(30);
            }
            existingSub.Status = SubscriptionStatus.Active;
            existingSub.ExpiresAtUtc = expiresAt;
            existingSub.CancelledAtUtc = null;
            existingSub.Price = price;
            existingSub.Currency = currency;
            existingSub.UpdatedAtUtc = DateTime.UtcNow;
        }
        else
        {
            existingSub = new CreatorSubscription
            {
                UserId = userId,
                CreatorId = creatorId,
                Status = SubscriptionStatus.Active,
                Price = price,
                Currency = currency,
                StartedAtUtc = startedAt,
                ExpiresAtUtc = expiresAt
            };
            _db.CreatorSubscriptions.Add(existingSub);
        }

        // Ledger & Earnings
        var platformFeeRate = 0.10m; // 10% platform fee
        var platformFee = Math.Round(price * platformFeeRate, 2);
        var netAmount = price - platformFee;

        var earning = new CreatorEarning
        {
            CreatorId = creatorId,
            Source = EarningSource.Subscription,
            GrossAmount = price,
            PlatformFee = platformFee,
            NetAmount = netAmount,
            Currency = currency,
            Status = "Available",
            ReferenceId = existingSub.Id.ToString()
        };
        _db.CreatorEarnings.Add(earning);

        // Immutable financial transaction
        var tx = new FinancialTransaction
        {
            CreatorId = creatorId,
            UserId = userId,
            Type = TransactionType.Charge,
            Amount = price,
            Currency = currency,
            ReferenceId = existingSub.Id.ToString(),
            Description = $"Subscription charge for {creator.DisplayName}"
        };
        _db.FinancialTransactions.Add(tx);

        profile.SubscriberCount = await _db.CreatorSubscriptions.CountAsync(s => s.CreatorId == creatorId && s.ExpiresAtUtc >= DateTime.UtcNow, ct) + 1;
        profile.TotalRevenue += price;

        await _db.SaveChangesAsync(ct);

        await _auditService.LogAsync("CreatorSubscriptionCreated", nameof(CreatorSubscription), existingSub.Id.ToString(), new { CreatorId = creatorId, Price = price }, ct);
        var user = await _db.Users.FindAsync([userId], ct);
        if (user != null)
        {
            await _emailService.SendSubscriptionConfirmationAsync(user.Email, creator.DisplayName, price, currency, ct);
        }

        return Result<CreatorSubscriptionDto>.Success(new CreatorSubscriptionDto(
            existingSub.Id,
            creatorId,
            creator.DisplayName,
            creator.Handle,
            creator.AvatarUrl,
            existingSub.Status,
            existingSub.Price,
            existingSub.Currency,
            existingSub.StartedAtUtc,
            existingSub.ExpiresAtUtc,
            existingSub.CancelledAtUtc,
            existingSub.IsActive
        ));
    }

    public async Task<Result> CancelCreatorSubscriptionAsync(Guid userId, Guid creatorId, CancellationToken ct = default)
    {
        var sub = await _db.CreatorSubscriptions
            .FirstOrDefaultAsync(s => s.UserId == userId && s.CreatorId == creatorId, ct);

        if (sub == null)
            return Result.Failure("Active subscription not found.");

        sub.Status = SubscriptionStatus.Cancelled;
        sub.CancelledAtUtc = DateTime.UtcNow;
        sub.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("CreatorSubscriptionCancelled", nameof(CreatorSubscription), sub.Id.ToString(), new { CreatorId = creatorId }, ct);

        return Result.Success();
    }

    public async Task<List<CreatorSubscriptionDto>> GetUserSubscriptionsAsync(Guid userId, CancellationToken ct = default)
    {
        return await _db.CreatorSubscriptions
            .Where(s => s.UserId == userId)
            .Include(s => s.Creator)
            .OrderByDescending(s => s.StartedAtUtc)
            .Select(s => new CreatorSubscriptionDto(
                s.Id,
                s.CreatorId,
                s.Creator != null ? s.Creator.DisplayName : "Creator",
                s.Creator != null ? s.Creator.Username : string.Empty,
                s.Creator != null ? s.Creator.AvatarUrl : null,
                s.Status,
                s.Price,
                s.Currency,
                s.StartedAtUtc,
                s.ExpiresAtUtc,
                s.CancelledAtUtc,
                s.IsActive
            ))
            .ToListAsync(ct);
    }

    public async Task<CreatorMonetizationSettingsDto> GetCreatorMonetizationSettingsAsync(Guid creatorUserId, CancellationToken ct = default)
    {
        var profile = await _db.CreatorProfiles.FirstOrDefaultAsync(cp => cp.UserId == creatorUserId, ct);
        if (profile == null)
        {
            return new CreatorMonetizationSettingsDto(creatorUserId, false, false, false, 4.99m, "EUR", false, 0, 0, 0);
        }

        var totalEarnings = await _db.CreatorEarnings
            .Where(e => e.CreatorId == creatorUserId && e.Status == "Available")
            .SumAsync(e => e.NetAmount, ct);

        var totalPayouts = await _db.CreatorPayouts
            .Where(p => p.CreatorId == creatorUserId && (p.Status == PayoutStatus.Paid || p.Status == PayoutStatus.Processing))
            .SumAsync(p => p.Amount, ct);

        var availableBalance = Math.Max(0, totalEarnings - totalPayouts);

        return new CreatorMonetizationSettingsDto(
            creatorUserId,
            profile.SubscriptionsEnabled,
            profile.PaidContentEnabled,
            profile.DonationEnabled,
            profile.DefaultSubscriptionPrice,
            profile.Currency,
            profile.MonetizationApprovedByAdmin,
            profile.SubscriberCount,
            profile.TotalRevenue,
            availableBalance
        );
    }

    public async Task<Result<CreatorMonetizationSettingsDto>> UpdateCreatorMonetizationSettingsAsync(Guid creatorUserId, UpdateCreatorMonetizationRequest request, CancellationToken ct = default)
    {
        var profile = await _db.CreatorProfiles.FirstOrDefaultAsync(cp => cp.UserId == creatorUserId, ct);
        if (profile == null)
            return Result<CreatorMonetizationSettingsDto>.Failure("Creator profile not found.");

        if (request.SubscriptionsEnabled.HasValue) profile.SubscriptionsEnabled = request.SubscriptionsEnabled.Value;
        if (request.PaidContentEnabled.HasValue) profile.PaidContentEnabled = request.PaidContentEnabled.Value;
        if (request.DonationEnabled.HasValue) profile.DonationEnabled = request.DonationEnabled.Value;
        if (request.DefaultSubscriptionPrice.HasValue && request.DefaultSubscriptionPrice.Value > 0) profile.DefaultSubscriptionPrice = request.DefaultSubscriptionPrice.Value;
        if (!string.IsNullOrWhiteSpace(request.Currency)) profile.Currency = request.Currency.ToUpperInvariant();

        profile.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return Result<CreatorMonetizationSettingsDto>.Success(await GetCreatorMonetizationSettingsAsync(creatorUserId, ct));
    }

    public async Task<Result<CreatorPayoutDto>> RequestPayoutAsync(Guid creatorUserId, RequestPayoutDto request, CancellationToken ct = default)
    {
        if (request.Amount <= 0)
            return Result<CreatorPayoutDto>.Failure("Payout amount must be greater than zero.");

        var settings = await GetCreatorMonetizationSettingsAsync(creatorUserId, ct);
        if (request.Amount > settings.AvailableBalance)
            return Result<CreatorPayoutDto>.Failure($"Requested payout amount exceeds available balance of {settings.AvailableBalance} {settings.Currency}.");

        var payout = new CreatorPayout
        {
            CreatorId = creatorUserId,
            Amount = request.Amount,
            Currency = request.Currency ?? settings.Currency,
            Status = PayoutStatus.Pending,
            RequestedAtUtc = DateTime.UtcNow,
            ReferenceId = $"payout_{Guid.NewGuid():N}"
        };

        _db.CreatorPayouts.Add(payout);

        var tx = new FinancialTransaction
        {
            CreatorId = creatorUserId,
            Type = TransactionType.Payout,
            Amount = request.Amount,
            Currency = payout.Currency,
            ReferenceId = payout.ReferenceId,
            Description = $"Creator payout request {payout.ReferenceId}"
        };
        _db.FinancialTransactions.Add(tx);

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("CreatorPayoutRequested", nameof(CreatorPayout), payout.Id.ToString(), new { Amount = request.Amount }, ct);

        return Result<CreatorPayoutDto>.Success(new CreatorPayoutDto(
            payout.Id,
            payout.CreatorId,
            payout.Amount,
            payout.Currency,
            payout.Status,
            payout.RequestedAtUtc,
            payout.ProcessedAtUtc,
            payout.ReferenceId
        ));
    }

    public async Task<List<CreatorPayoutDto>> GetCreatorPayoutsAsync(Guid creatorUserId, CancellationToken ct = default)
    {
        return await _db.CreatorPayouts
            .Where(p => p.CreatorId == creatorUserId)
            .OrderByDescending(p => p.RequestedAtUtc)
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
    }

    public async Task<List<CreatorEarningDto>> GetCreatorEarningsAsync(Guid creatorUserId, CancellationToken ct = default)
    {
        return await _db.CreatorEarnings
            .Where(e => e.CreatorId == creatorUserId)
            .OrderByDescending(e => e.CreatedAtUtc)
            .Select(e => new CreatorEarningDto(
                e.Id,
                e.CreatorId,
                e.Source,
                e.GrossAmount,
                e.PlatformFee,
                e.NetAmount,
                e.Currency,
                e.Status,
                e.CreatedAtUtc
            ))
            .ToListAsync(ct);
    }

    public async Task<AdminRevenueSummaryDto> GetAdminRevenueSummaryAsync(CancellationToken ct = default)
    {
        var totalGross = await _db.CreatorEarnings.SumAsync(e => e.GrossAmount, ct);
        var totalFees = await _db.CreatorEarnings.SumAsync(e => e.PlatformFee, ct);
        var totalPayouts = await _db.CreatorPayouts.Where(p => p.Status == PayoutStatus.Paid).SumAsync(p => p.Amount, ct);
        var pendingPayouts = await _db.CreatorPayouts.Where(p => p.Status == PayoutStatus.Pending || p.Status == PayoutStatus.Processing).SumAsync(p => p.Amount, ct);
        var activeSubs = await _db.CreatorSubscriptions.CountAsync(s => s.ExpiresAtUtc >= DateTime.UtcNow && s.Status == SubscriptionStatus.Active, ct);
        var totalTx = await _db.FinancialTransactions.CountAsync(ct);

        return new AdminRevenueSummaryDto(
            totalGross,
            totalFees,
            totalPayouts,
            pendingPayouts,
            activeSubs,
            totalTx
        );
    }
}
