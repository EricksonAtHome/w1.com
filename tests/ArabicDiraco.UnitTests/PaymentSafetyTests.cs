using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using ArabicDiraco.Application.Common;
using ArabicDiraco.Infrastructure.Services;
using Xunit;

namespace ArabicDiraco.UnitTests;

/// <summary>Nothing is marked paid unless money really moves, and webhooks must carry a real signature.</summary>
public class PaymentSafetyTests
{
    [Theory]
    [InlineData(true, "Simulated", false, null)]
    [InlineData(true, "simulated", false, null)]
    [InlineData(true, "Simulated", true, "Simulated payments are not allowed in production.")]
    [InlineData(true, "Stripe", false, "isn't connected")]
    [InlineData(true, "Stripe", true, "isn't connected")]
    [InlineData(false, "Simulated", false, "Payments are switched off.")]
    public void Payments_are_refused_without_a_real_provider(bool enabled, string provider, bool production, string? reason)
    {
        var refusal = PaymentService.RefusalReason(new PaymentOptions { PaymentsEnabled = enabled, Provider = provider }, production);
        if (reason == null) refusal.Should().BeNull();
        else refusal.Should().Contain(reason);
    }

    private static string Sign(string secret, string body) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body))).ToLowerInvariant();

    [Fact]
    public void Webhook_signature_must_match_the_secret()
    {
        const string body = "{\"id\":\"evt_1\"}";
        PaymentService.VerifyWebhookSignature("s3cret", Sign("s3cret", body), body, true).Should().BeNull();
        PaymentService.VerifyWebhookSignature("s3cret", "sha256=" + Sign("s3cret", body).ToUpperInvariant(), body, true).Should().BeNull();
        PaymentService.VerifyWebhookSignature("s3cret", Sign("other", body), body, true).Should().Be("Invalid webhook signature.");
        PaymentService.VerifyWebhookSignature("s3cret", Sign("s3cret", body + " "), body, true).Should().Be("Invalid webhook signature.");
        PaymentService.VerifyWebhookSignature("s3cret", "simulated_signature_mock", body, true).Should().Be("Invalid webhook signature.");
        PaymentService.VerifyWebhookSignature("s3cret", null, body, false).Should().Be("Missing webhook signature header.");
    }

    [Fact]
    public void Without_a_secret_only_non_production_accepts_test_webhooks()
    {
        PaymentService.VerifyWebhookSignature(null, "anything", "{}", true).Should().Contain("no webhook secret");
        PaymentService.VerifyWebhookSignature("", null, "{}", false).Should().BeNull();
    }
}
