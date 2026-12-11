using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using ArabicDiraco.Domain.Enums;
using ArabicDiraco.Infrastructure.Services;
using Xunit;

namespace ArabicDiraco.UnitTests;

/// <summary>
/// Unit tests for Step 5: Production Media Delivery &amp; Scaling.
/// Covers magic-byte validation, storage quota limits, ABR bitrate logic,
/// and CDN signed URL token generation and verification.
/// </summary>
public class Step5MediaScalingUnitTests
{
    // ─── Helpers ─────────────────────────────────────────────────────────────

    private static ILogger<UploadValidationService> MockValidationLogger() =>
        Mock.Of<ILogger<UploadValidationService>>();

    private static IConfiguration BuildConfig(bool requireKnownSignatures = false)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Uploads:RequireKnownSignatures"] = requireKnownSignatures.ToString().ToLower()
            })
            .Build();
    }

    // ─── Upload Validation / Magic-Byte Tests ─────────────────────────────────

    [Fact]
    public async Task UploadValidation_ShouldAcceptValidMp3MagicBytes()
    {
        var logger = MockValidationLogger();
        var service = new UploadValidationService(logger);

        // Real MP3/ID3 magic bytes: 0x49 0x44 0x33 = "ID3"
        var bytes = new byte[1024];
        bytes[0] = 0x49; // 'I'
        bytes[1] = 0x44; // 'D'
        bytes[2] = 0x33; // '3'

        using var stream = new MemoryStream(bytes);
        var result = await service.ValidateFileAsync(stream, "test.mp3", "audio/mpeg", MediaType.Audio);

        result.IsValid.Should().BeTrue();
        result.DetectedFormat.Should().Be("MP3");
        result.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public async Task UploadValidation_ShouldAcceptWavMagicBytes()
    {
        var logger = MockValidationLogger();
        var service = new UploadValidationService(logger);

        // WAV = RIFF....WAVE
        var bytes = new byte[32];
        bytes[0] = 0x52; bytes[1] = 0x49; bytes[2] = 0x46; bytes[3] = 0x46; // RIFF
        bytes[4] = 0x00; bytes[5] = 0x00; bytes[6] = 0x00; bytes[7] = 0x00; // size
        bytes[8] = 0x57; bytes[9] = 0x41; bytes[10] = 0x56; bytes[11] = 0x45; // WAVE

        using var stream = new MemoryStream(bytes);
        var result = await service.ValidateFileAsync(stream, "audio.wav", "audio/wav", MediaType.Audio);

        result.IsValid.Should().BeTrue();
        result.DetectedFormat.Should().Be("WAV");
    }

    [Fact]
    public async Task UploadValidation_ShouldRejectExecutable_MZHeader()
    {
        var logger = MockValidationLogger();
        var service = new UploadValidationService(logger);

        // DOS/PE executable magic bytes: MZ (0x4D 0x5A)
        var bytes = new byte[1024];
        bytes[0] = 0x4D; // 'M'
        bytes[1] = 0x5A; // 'Z'

        using var stream = new MemoryStream(bytes);
        var result = await service.ValidateFileAsync(stream, "malware.mp3", "audio/mpeg", MediaType.Audio);

        result.IsValid.Should().BeFalse();
        result.DetectedFormat.Should().Be("Executable");
        result.ErrorMessage.Should().Contain("executable");
    }

    [Fact]
    public async Task UploadValidation_ShouldRejectElfBinary()
    {
        var logger = MockValidationLogger();
        var service = new UploadValidationService(logger);

        // ELF binary: 0x7F 'E' 'L' 'F'
        var bytes = new byte[1024];
        bytes[0] = 0x7F;
        bytes[1] = 0x45; // 'E'
        bytes[2] = 0x4C; // 'L'
        bytes[3] = 0x46; // 'F'

        using var stream = new MemoryStream(bytes);
        var result = await service.ValidateFileAsync(stream, "virus.wav", "audio/wav", MediaType.Audio);

        result.IsValid.Should().BeFalse();
        result.DetectedFormat.Should().Be("Executable");
    }

    [Fact]
    public async Task UploadValidation_ShouldRejectShellScript()
    {
        var logger = MockValidationLogger();
        var service = new UploadValidationService(logger);

        // Unix shell script: #! (shebang)
        var bytes = new byte[1024];
        bytes[0] = 0x23; // '#'
        bytes[1] = 0x21; // '!'

        using var stream = new MemoryStream(bytes);
        var result = await service.ValidateFileAsync(stream, "malicious.mp3", "audio/mpeg", MediaType.Audio);

        result.IsValid.Should().BeFalse();
        result.DetectedFormat.Should().Be("Executable");
    }

    [Fact]
    public async Task UploadValidation_ShouldAllowUnknownBytesWhenFlagOff()
    {
        // Synthetic cyclic bytes → "Unknown" detected format → allowed when flag = false
        var logger = MockValidationLogger();
        var config = BuildConfig(requireKnownSignatures: false);
        var service = new UploadValidationService(logger, config);

        var bytes = Enumerable.Range(0, 1024).Select(i => (byte)(i % 256)).ToArray();
        using var stream = new MemoryStream(bytes);
        var result = await service.ValidateFileAsync(stream, "audio.mp3", "audio/mpeg", MediaType.Audio);

        result.IsValid.Should().BeTrue("unknown signatures should be allowed when RequireKnownSignatures=false");
    }

    [Fact]
    public async Task UploadValidation_ShouldRejectUnknownBytesWhenFlagOn()
    {
        var logger = MockValidationLogger();
        var config = BuildConfig(requireKnownSignatures: true);
        var service = new UploadValidationService(logger, config);

        var bytes = Enumerable.Range(0, 1024).Select(i => (byte)(i % 256)).ToArray();
        using var stream = new MemoryStream(bytes);
        var result = await service.ValidateFileAsync(stream, "audio.mp3", "audio/mpeg", MediaType.Audio);

        result.IsValid.Should().BeFalse("unknown signatures must be rejected when RequireKnownSignatures=true");
    }

    [Fact]
    public async Task UploadValidation_ShouldRejectEmptyStream()
    {
        var logger = MockValidationLogger();
        var service = new UploadValidationService(logger);

        using var stream = new MemoryStream(Array.Empty<byte>());
        var result = await service.ValidateFileAsync(stream, "empty.mp3", "audio/mpeg", MediaType.Audio);

        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().Contain("empty");
    }

    [Fact]
    public async Task UploadValidation_ShouldRejectMissingExtension()
    {
        var logger = MockValidationLogger();
        var service = new UploadValidationService(logger);

        var bytes = new byte[64];
        bytes[0] = 0x49; bytes[1] = 0x44; bytes[2] = 0x33;
        using var stream = new MemoryStream(bytes);
        var result = await service.ValidateFileAsync(stream, "noextension", "audio/mpeg", MediaType.Audio);

        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().Contain("extension");
    }

    // ─── Storage Quota Tests ──────────────────────────────────────────────────

    [Fact]
    public void StorageQuota_ShouldEnforceCreatorRoleLimit_50GB()
    {
        var config = new ConfigurationBuilder().Build();
        var dbMock = new Mock<ArabicDiraco.Application.Interfaces.IApplicationDbContext>();
        var logger = Mock.Of<ILogger<StorageQuotaService>>();

        var service = new StorageQuotaService(dbMock.Object, config, logger);

        var limit = service.GetRoleQuotaBytes(UserRole.Creator);

        var expectedBytes = 50L * 1024L * 1024L * 1024L;
        limit.Should().Be(expectedBytes, "Creator quota should be 50 GB");
    }

    [Fact]
    public void StorageQuota_ShouldEnforceUserRoleLimit_5GB()
    {
        var config = new ConfigurationBuilder().Build();
        var dbMock = new Mock<ArabicDiraco.Application.Interfaces.IApplicationDbContext>();
        var logger = Mock.Of<ILogger<StorageQuotaService>>();

        var service = new StorageQuotaService(dbMock.Object, config, logger);

        var limit = service.GetRoleQuotaBytes(UserRole.User);

        var expectedBytes = 5L * 1024L * 1024L * 1024L;
        limit.Should().Be(expectedBytes, "Regular User quota should be 5 GB");
    }

    [Fact]
    public void StorageQuota_ShouldEnforceAdminRoleLimit_1TB()
    {
        var config = new ConfigurationBuilder().Build();
        var dbMock = new Mock<ArabicDiraco.Application.Interfaces.IApplicationDbContext>();
        var logger = Mock.Of<ILogger<StorageQuotaService>>();

        var service = new StorageQuotaService(dbMock.Object, config, logger);

        var limit = service.GetRoleQuotaBytes(UserRole.Admin);

        var expectedBytes = 1024L * 1024L * 1024L * 1024L;
        limit.Should().Be(expectedBytes, "Admin quota should be 1 TB");
    }

    [Fact]
    public void StorageQuota_ShouldHonourConfigOverride()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Storage:Quotas:CreatorGB"] = "200"
            })
            .Build();

        var dbMock = new Mock<ArabicDiraco.Application.Interfaces.IApplicationDbContext>();
        var logger = Mock.Of<ILogger<StorageQuotaService>>();
        var service = new StorageQuotaService(dbMock.Object, config, logger);

        var limit = service.GetRoleQuotaBytes(UserRole.Creator);

        limit.Should().Be(200L * 1024L * 1024L * 1024L, "Config override should be respected");
    }

    // ─── ABR Bitrate Logic Tests ──────────────────────────────────────────────

    [Fact]
    public void AudioProcessor_DetermineBitrates_ShouldNotUpscale_96kbps()
    {
        // Source at 96 kbps → only 64 and 96 should be selected (not 128 or 256)
        var bitrates = AudioProcessor.DetermineBitrates(96);

        bitrates.Should().Contain(64, "64 kbps is always included");
        bitrates.Should().Contain(96, "source bitrate 96 kbps should be included");
        bitrates.Should().NotContain(128, "no upscaling beyond source bitrate");
        bitrates.Should().NotContain(256, "no upscaling beyond source bitrate");
        bitrates.Should().BeInAscendingOrder();
    }

    [Fact]
    public void AudioProcessor_DetermineBitrates_ShouldReturnFullRange_320kbps()
    {
        // Source at 320 kbps → all standard tiers should be available
        var bitrates = AudioProcessor.DetermineBitrates(320);

        bitrates.Should().Contain(64, "64 kbps low tier");
        bitrates.Should().Contain(128, "128 kbps mid tier");
        bitrates.Should().Contain(256, "256 kbps high tier");
        bitrates.Should().BeInAscendingOrder();
    }

    [Fact]
    public void AudioProcessor_DetermineBitrates_ShouldReturnFullRange_256kbps()
    {
        var bitrates = AudioProcessor.DetermineBitrates(256);

        bitrates.Should().Contain(64);
        bitrates.Should().Contain(128);
        bitrates.Should().Contain(256);
        bitrates.Should().NotContain(320);
        bitrates.Should().BeInAscendingOrder();
    }

    [Fact]
    public void AudioProcessor_DetermineBitrates_ShouldHandleLowSource_48kbps()
    {
        // Source at 48 kbps → only 48 kbps should be present (below all standard tiers)
        var bitrates = AudioProcessor.DetermineBitrates(48);

        bitrates.Should().NotContain(64, "64 kbps would upscale a 48 kbps source");
        bitrates.Should().HaveCountGreaterThan(0);
        bitrates.Max().Should().BeLessThanOrEqualTo(48);
    }

    [Fact]
    public void AudioProcessor_DetermineBitrates_ShouldDefaultToStandardWhenZero()
    {
        // Zero / invalid source → defaults to 192 kbps → [64, 128]
        var bitrates = AudioProcessor.DetermineBitrates(0);

        bitrates.Should().NotBeEmpty();
        bitrates.Should().BeInAscendingOrder();
    }

    [Fact]
    public void AudioProcessor_DetermineBitrates_ShouldProduceDistinctValues()
    {
        foreach (var source in new[] { 64, 96, 128, 192, 256, 320 })
        {
            var bitrates = AudioProcessor.DetermineBitrates(source);
            bitrates.Should().OnlyHaveUniqueItems($"bitrates for source {source} kbps must be distinct");
        }
    }

    // ─── CDN Signed URL Tests ─────────────────────────────────────────────────

    private static DefaultCdnService BuildCdnService(string? cdnBaseUrl = null)
    {
        var configDict = new Dictionary<string, string?>
        {
            ["Jwt:Secret"] = "ARABICDIRACO_Production_Super_Secure_Secret_Key_At_Least_32_Bytes_Long_2025!"
        };
        if (cdnBaseUrl != null)
            configDict["Cdn:BaseUrl"] = cdnBaseUrl;

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(configDict)
            .Build();

        var storageMock = new Mock<ArabicDiraco.Application.Interfaces.IStorageService>();
        storageMock
            .Setup(s => s.GetPublicUrl(It.IsAny<string>()))
            .Returns<string>(k => $"http://localhost/storage/{k}");

        var logger = Mock.Of<ILogger<DefaultCdnService>>();
        return new DefaultCdnService(storageMock.Object, config, logger);
    }

    [Fact]
    public void CdnService_SignedUrl_ShouldGenerateValidToken()
    {
        var cdn = BuildCdnService();
        var key = "media/test/audio.mp3";

        var url = cdn.GetSignedUrl(key, TimeSpan.FromHours(1));

        url.Should().Contain("token=", "signed URL must include a token query parameter");
    }

    [Fact]
    public void CdnService_SignedUrl_ShouldValidateCorrectToken()
    {
        var cdn = BuildCdnService();
        var key = "media/test/audio.mp3";

        var url = cdn.GetSignedUrl(key, TimeSpan.FromHours(1));

        // Extract token from query string
        var uri = new Uri(url);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        var token = query["token"]!;

        var isValid = cdn.ValidateSignedUrlToken(key, token);
        isValid.Should().BeTrue("token was just generated with a 1-hour expiry");
    }

    [Fact]
    public void CdnService_SignedUrl_ShouldRejectExpiredToken()
    {
        var cdn = BuildCdnService();
        var key = "media/test/old-audio.mp3";

        // Build an already-expired token by hand: set expiresUnix to 1 (epoch + 1s)
        var payload = $"{key}:1"; // expires at Unix epoch +1 second
        using var hmac = new System.Security.Cryptography.HMACSHA256(
            System.Text.Encoding.UTF8.GetBytes("ARABICDIRACO_Production_Super_Secure_Secret_Key_At_Least_32_Bytes_Long_2025!"));
        var sig = Convert.ToBase64String(hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(payload)));
        var tokenData = $"{payload}:{sig}";
        var expiredToken = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(tokenData));

        var isValid = cdn.ValidateSignedUrlToken(key, expiredToken);
        isValid.Should().BeFalse("token with past expiry must be rejected");
    }

    [Fact]
    public void CdnService_SignedUrl_ShouldRejectTokenWithWrongKey()
    {
        var cdn = BuildCdnService();
        var key = "media/test/audio.mp3";

        var url = cdn.GetSignedUrl(key, TimeSpan.FromHours(1));
        var uri = new Uri(url);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        var token = query["token"]!;

        // Validate against a different storage key — should fail
        var isValid = cdn.ValidateSignedUrlToken("media/other/audio.mp3", token);
        isValid.Should().BeFalse("token issued for one key must not validate against a different key");
    }

    [Fact]
    public void CdnService_SignedUrl_ShouldRejectGarbledToken()
    {
        var cdn = BuildCdnService();

        var isValid = cdn.ValidateSignedUrlToken("media/test/audio.mp3", "not-a-valid-base64-token!!!");
        isValid.Should().BeFalse("malformed tokens must be rejected gracefully");
    }

    [Fact]
    public void CdnService_GetPublicUrl_ShouldUseCdnBaseUrlWhenConfigured()
    {
        var cdn = BuildCdnService(cdnBaseUrl: "https://cdn.diraco.com");
        var key = "media/episodes/ep1.mp3";

        var url = cdn.GetPublicUrl(key);

        url.Should().Be("https://cdn.diraco.com/media/episodes/ep1.mp3");
    }

    [Fact]
    public void CdnService_GetPublicUrl_ShouldNormaliseLeadingSlash()
    {
        var cdn = BuildCdnService(cdnBaseUrl: "https://cdn.diraco.com");

        var url = cdn.GetPublicUrl("/media/episodes/ep1.mp3");

        url.Should().Be("https://cdn.diraco.com/media/episodes/ep1.mp3");
    }
}
