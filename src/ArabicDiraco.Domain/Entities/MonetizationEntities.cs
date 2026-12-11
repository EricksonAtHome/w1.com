using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class CreatorSubscription : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid CreatorId { get; set; }
    public User Creator { get; set; } = null!;

    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;
    public decimal Price { get; set; }
    public string Currency { get; set; } = "EUR";

    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }

    public bool IsActive => (Status == SubscriptionStatus.Active || Status == SubscriptionStatus.Trial) && DateTime.UtcNow <= ExpiresAtUtc;
}

public class ContentEntitlement : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public ContentType ContentType { get; set; }
    public Guid ContentId { get; set; }
    public EntitlementSource Source { get; set; } = EntitlementSource.Subscription;

    public DateTime StartsAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAtUtc { get; set; }

    public bool IsValid => DateTime.UtcNow >= StartsAtUtc && (ExpiresAtUtc == null || DateTime.UtcNow <= ExpiresAtUtc.Value);
}

public class Payment : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid? CreatorId { get; set; }
    public User? Creator { get; set; }

    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EUR";
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

    public string Provider { get; set; } = "Simulated"; // e.g. Stripe, Simulated
    public string? ProviderPaymentId { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? Description { get; set; }
    public string? MetadataJson { get; set; }
}

/// <summary>
/// Immutable financial ledger entry. Transactions are never overwritten.
/// </summary>
public class FinancialTransaction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? CreatorId { get; set; }
    public Guid? UserId { get; set; }

    public TransactionType Type { get; set; } = TransactionType.Charge;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EUR";

    public string? ReferenceId { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class CreatorEarning : BaseEntity
{
    public Guid CreatorId { get; set; }
    public User Creator { get; set; } = null!;

    public EarningSource Source { get; set; } = EarningSource.Subscription;
    public decimal GrossAmount { get; set; }
    public decimal PlatformFee { get; set; }
    public decimal NetAmount { get; set; }
    public string Currency { get; set; } = "EUR";

    public string Status { get; set; } = "Available"; // Available, PaidOut, Pending
    public string? ReferenceId { get; set; }
}

public class CreatorPayout : BaseEntity
{
    public Guid CreatorId { get; set; }
    public User Creator { get; set; } = null!;

    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EUR";
    public PayoutStatus Status { get; set; } = PayoutStatus.Pending;

    public DateTime RequestedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAtUtc { get; set; }
    public string? ReferenceId { get; set; }
    public string? Notes { get; set; }
}

public class Promotion : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Type { get; set; } = "Discount"; // FreeWeekend, Discount, CreatorPromo
    public decimal DiscountPercentage { get; set; }
    public DateTime StartsAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAtUtc { get; set; }
    public bool IsActive { get; set; } = true;
}

public class WebhookEventRecord : BaseEntity
{
    public string Provider { get; set; } = string.Empty;
    public string EventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string? PayloadHash { get; set; }
    public DateTime ProcessedAtUtc { get; set; } = DateTime.UtcNow;
}
