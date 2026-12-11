using System.Net;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;
using ArabicDiraco.Infrastructure.Persistence;
using ArabicDiraco.Infrastructure.Services;
using Xunit;

namespace ArabicDiraco.UnitTests;

public class Step8UnitTests
{
    private ArabicDiracoDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<ArabicDiracoDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ArabicDiracoDbContext(options);
    }

    [Fact]
    public void ApiKey_HashKey_ShouldProduceDeterministicSha256()
    {
        var rawKey = "arabicdiraco_live_test_key_abc123456789";
        var hash1 = ApiKeyService.HashKey(rawKey);
        var hash2 = ApiKeyService.HashKey(rawKey);

        hash1.Should().NotBeNullOrWhiteSpace();
        hash1.Should().Be(hash2);
        hash1.Length.Should().Be(64); // 32 bytes hex string
    }

    [Fact]
    public async Task ApiKeyService_EnvironmentIsolation_ShouldRejectTestKeyInProduction()
    {
        using var db = CreateInMemoryDbContext();
        var keyService = new ApiKeyService(db, NullLogger<ApiKeyService>.Instance);

        var app = new DeveloperApplication
        {
            Name = "Prod App",
            ClientId = "arabicdiraco_app_prod_1",
            Environment = AppEnvironment.Production,
            Status = AppStatus.Active
        };
        db.DeveloperApplications.Add(app);

        var testKeyPlain = "arabicdiraco_test_abcdef1234567890";
        var apiKey = new ApiKey
        {
            ApplicationId = app.Id,
            Name = "Test Key",
            KeyPrefix = "arabicdiraco_test_abcd",
            SecretHash = ApiKeyService.HashKey(testKeyPlain),
            Environment = AppEnvironment.Sandbox,
            Status = ApiKeyStatus.Active
        };
        db.ApiKeys.Add(apiKey);
        await db.SaveChangesAsync();

        // Expect Production -> test key MUST be rejected!
        var validatedInProd = await keyService.ValidateApiKeyAsync(testKeyPlain, AppEnvironment.Production);
        validatedInProd.Should().BeNull();

        // Expect Sandbox -> test key succeeds!
        var validatedInSandbox = await keyService.ValidateApiKeyAsync(testKeyPlain, AppEnvironment.Sandbox);
        validatedInSandbox.Should().NotBeNull();
        validatedInSandbox!.ApplicationId.Should().Be(app.Id);
    }

    [Fact]
    public async Task DeveloperApplicationService_RotateClientSecret_ShouldMaintainPreviousSecretDuringGracePeriod()
    {
        using var db = CreateInMemoryDbContext();
        var appService = new DeveloperApplicationService(db, NullLogger<DeveloperApplicationService>.Instance);

        var user = new User { Email = "dev@diraco.com", DisplayName = "Dev User" };
        var account = new DeveloperAccount { UserId = user.Id, DisplayName = "Dev Account", Status = DeveloperAccountStatus.Active };
        db.Users.Add(user);
        db.DeveloperAccounts.Add(account);
        await db.SaveChangesAsync();

        var created = await appService.CreateApplicationAsync(user.Id, new CreateDeveloperApplicationRequest("My App", null, null, null, "Production", "Confidential"));
        var oldSecret = created.ClientSecret!;
        var clientId = created.Application.ClientId;

        // Verify old secret works
        var validBefore = await appService.ValidateClientCredentialsAsync(clientId, oldSecret);
        validBefore.Should().BeTrue();

        // Rotate secret
        var rotated = await appService.RotateClientSecretAsync(user.Id, created.Application.Id);
        var newSecret = rotated.ClientSecret;
        rotated.PreviousSecretExpiresAtUtc.Should().BeAfter(DateTime.UtcNow);

        // Both new secret AND old secret (within grace period) must be valid!
        var validNew = await appService.ValidateClientCredentialsAsync(clientId, newSecret);
        validNew.Should().BeTrue();

        var validOldDuringGrace = await appService.ValidateClientCredentialsAsync(clientId, oldSecret);
        validOldDuringGrace.Should().BeTrue();

        // Bogus secret must fail
        var validBogus = await appService.ValidateClientCredentialsAsync(clientId, "wrong_secret");
        validBogus.Should().BeFalse();
    }

    [Fact]
    public void OAuthService_VerifyPkce_S256_ShouldValidateMatchingVerifier()
    {
        // Known PKCE test vector
        var verifier = "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk";
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(Encoding.ASCII.GetBytes(verifier));
        var challenge = Convert.ToBase64String(hash).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        var isValid = OAuthService.VerifyPkce(verifier, challenge, "S256");
        isValid.Should().BeTrue();

        var isInvalid = OAuthService.VerifyPkce("wrong_verifier", challenge, "S256");
        isInvalid.Should().BeFalse();
    }

    [Fact]
    public void WebhookDeliveryClient_ComputeHmacSignature_ShouldMatchExpectedHash()
    {
        var timestamp = 1789238400L;
        var payload = "{\"test\":true}";
        var secret = "whsec_test_secret_key_12345";

        var sig1 = WebhookDeliveryClient.ComputeHmacSignature(timestamp, payload, secret);
        var sig2 = WebhookDeliveryClient.ComputeHmacSignature(timestamp, payload, secret);

        sig1.Should().NotBeNullOrWhiteSpace();
        sig1.Should().Be(sig2);

        // Different payload produces different signature
        var sigDiff = WebhookDeliveryClient.ComputeHmacSignature(timestamp, "{\"test\":false}", secret);
        sigDiff.Should().NotBe(sig1);
    }

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("10.0.0.5", true)]
    [InlineData("172.16.0.1", true)]
    [InlineData("192.168.1.1", true)]
    [InlineData("169.254.169.254", true)] // AWS/GCP/Azure Metadata
    [InlineData("8.8.8.8", false)]
    [InlineData("1.1.1.1", false)]
    public void WebhookDeliveryClient_IsPrivateOrRestrictedIp_ShouldIdentifyInternalIps(string ipStr, bool expectedRestricted)
    {
        var ip = IPAddress.Parse(ipStr);
        var isRestricted = WebhookDeliveryClient.IsPrivateOrRestrictedIp(ip);
        isRestricted.Should().Be(expectedRestricted);
    }

    [Fact]
    public void RequestSignatureService_VerifySignature_ShouldVerifyValidHeader()
    {
        var service = new RequestSignatureService();
        var payload = "{\"transactionId\":\"tx_123\",\"amount\":99.95}";
        var secret = "shared_secret_test_key";
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        var sig = service.GenerateSignature(payload, secret, timestamp);
        var header = $"t={timestamp},v1={sig}";

        var verified = service.VerifySignature(payload, header, secret, maxAgeSeconds: 300);
        verified.Should().BeTrue();

        // Expired timestamp
        var expiredTimestamp = timestamp - 1000;
        var expiredSig = service.GenerateSignature(payload, secret, expiredTimestamp);
        var expiredHeader = $"t={expiredTimestamp},v1={expiredSig}";
        var verifiedExpired = service.VerifySignature(payload, expiredHeader, secret, maxAgeSeconds: 300);
        verifiedExpired.Should().BeFalse();
    }

    [Fact]
    public async Task MfaService_ShouldGenerateAndVerifyCode()
    {
        var mfa = new MfaService(NullLogger<MfaService>.Instance);
        var userId = Guid.NewGuid();

        var secret = await mfa.GenerateMfaSecretAsync(userId);
        secret.Should().NotBeNullOrWhiteSpace();

        // No MFA secrets live in this API, so no code is ever accepted (it used to accept any six digits).
        (await mfa.VerifyMfaCodeAsync(userId, "123456")).Should().BeFalse();
        (await mfa.VerifyMfaCodeAsync(userId, "000000")).Should().BeFalse();

        var invalid = await mfa.VerifyMfaCodeAsync(userId, "abc");
        invalid.Should().BeFalse();
    }
}
