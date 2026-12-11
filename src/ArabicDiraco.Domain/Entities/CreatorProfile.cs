using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class CreatorProfile : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public string DisplayName { get; set; } = string.Empty;
    public string Handle { get; set; } = string.Empty;
    public string Username
    {
        get => string.IsNullOrWhiteSpace(Handle) ? (User?.Username ?? string.Empty) : Handle;
        set => Handle = value;
    }

    public string Bio { get; set; } = string.Empty;
    public string? Website { get; set; }
    public string? Location { get; set; }

    public Guid? AvatarMediaId { get; set; }
    public Media? AvatarMedia { get; set; }

    public Guid? BannerMediaId { get; set; }
    public Media? BannerMedia { get; set; }
    public string? BannerImageUrl { get; set; }

    public string? SocialLinksJson { get; set; }

    public bool IsVerified { get; set; }
    public bool Verified
    {
        get => IsVerified;
        set => IsVerified = value;
    }

    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.None;
    public DateTime? VerificationRequestedAtUtc { get; set; }
    public DateTime? VerificationReviewedAtUtc { get; set; }
    public string? VerificationNotes { get; set; }

    public int FollowerCount { get; set; }
    public long TotalPlays { get; set; }
    public long TotalViews { get; set; }

    // Monetization settings
    public bool SubscriptionsEnabled { get; set; }
    public bool PaidContentEnabled { get; set; }
    public bool DonationEnabled { get; set; }
    public decimal DefaultSubscriptionPrice { get; set; } = 4.99m;
    public string Currency { get; set; } = "EUR";
    public bool MonetizationApprovedByAdmin { get; set; }
    public int SubscriberCount { get; set; }
    public decimal TotalRevenue { get; set; }
}

