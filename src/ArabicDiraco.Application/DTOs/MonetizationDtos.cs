using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.DTOs;

public record CreatorSubscriptionDto(
    Guid Id,
    Guid CreatorId,
    string CreatorName,
    string CreatorHandle,
    string? CreatorAvatarUrl,
    SubscriptionStatus Status,
    decimal Price,
    string Currency,
    DateTime StartedAtUtc,
    DateTime ExpiresAtUtc,
    DateTime? CancelledAtUtc,
    bool IsActive
);

public record ContentAccessCheckResultDto(
    bool Accessible,
    string Reason, // FREE, SUBSCRIPTION, PURCHASE, PROMOTION, OWNER, ADMIN, NOT_AUTHORIZED
    string? Message = null,
    decimal? RequiredPurchasePrice = null,
    string? Currency = null
);

public record CreatePaymentRequest(
    decimal Amount,
    string Currency = "EUR",
    Guid? CreatorId = null,
    string? Description = null,
    string? IdempotencyKey = null,
    string? Provider = "Simulated"
);

public record PaymentDto(
    Guid Id,
    Guid UserId,
    Guid? CreatorId,
    decimal Amount,
    string Currency,
    PaymentStatus Status,
    string Provider,
    string? ProviderPaymentId,
    string? IdempotencyKey,
    string? Description,
    DateTime CreatedAtUtc
);

public record CreatorEarningDto(
    Guid Id,
    Guid CreatorId,
    EarningSource Source,
    decimal GrossAmount,
    decimal PlatformFee,
    decimal NetAmount,
    string Currency,
    string Status,
    DateTime CreatedAtUtc
);

public record CreatorPayoutDto(
    Guid Id,
    Guid CreatorId,
    decimal Amount,
    string Currency,
    PayoutStatus Status,
    DateTime RequestedAtUtc,
    DateTime? ProcessedAtUtc,
    string? ReferenceId
);

public record RequestPayoutDto(
    decimal Amount,
    string Currency = "EUR"
);

public record CreatorMonetizationSettingsDto(
    Guid CreatorId,
    bool SubscriptionsEnabled,
    bool PaidContentEnabled,
    bool DonationEnabled,
    decimal DefaultSubscriptionPrice,
    string Currency,
    bool MonetizationApprovedByAdmin,
    int SubscriberCount,
    decimal TotalRevenue,
    decimal AvailableBalance
);

public record UpdateCreatorMonetizationRequest(
    bool? SubscriptionsEnabled,
    bool? PaidContentEnabled,
    bool? DonationEnabled,
    decimal? DefaultSubscriptionPrice,
    string? Currency
);

public record AdminRevenueSummaryDto(
    decimal TotalGrossRevenue,
    decimal TotalPlatformFees,
    decimal TotalCreatorPayouts,
    decimal PendingPayouts,
    int TotalActiveSubscriptions,
    int TotalTransactions
);

public record WebhookEventPayload(
    string EventId,
    string EventType,
    string Provider,
    string? Signature,
    string? PayloadJson
);

public record MonetizationApprovalRequest(
    bool Approved
);
