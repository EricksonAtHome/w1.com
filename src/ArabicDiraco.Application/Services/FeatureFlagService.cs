using Microsoft.Extensions.Options;
using ArabicDiraco.Application.Common;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Application.Services;

public class FeatureFlagService : IFeatureFlagService
{
    private readonly IOptionsMonitor<FeatureFlagOptions> _options;

    public FeatureFlagService(IOptionsMonitor<FeatureFlagOptions> options)
    {
        _options = options;
    }

    public bool IsEnabled(string featureKey)
    {
        var current = _options.CurrentValue;
        return featureKey.ToLowerInvariant() switch
        {
            "video" or "videoenabled" => current.VideoEnabled,
            "premiumcontent" or "premiumcontentenabled" => current.PremiumContentEnabled,
            "payments" or "paymentsenabled" => current.PaymentsEnabled,
            "recommendations" or "recommendationsenabled" => current.RecommendationsEnabled,
            "newsearch" or "newsearchenabled" => current.NewSearchEnabled,
            "outbox" or "outboxprocessingenabled" => current.OutboxProcessingEnabled,
            _ => true
        };
    }

    public Task<bool> IsEnabledAsync(string featureKey, CancellationToken ct = default)
    {
        return Task.FromResult(IsEnabled(featureKey));
    }
}
