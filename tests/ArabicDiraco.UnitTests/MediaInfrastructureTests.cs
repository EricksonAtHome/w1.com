using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using ArabicDiraco.Domain.Enums;
using ArabicDiraco.Infrastructure.Services;
using Xunit;

namespace ArabicDiraco.UnitTests;

public class LocalStorageServiceTests
{
    private readonly LocalStorageService _storageService;
    private readonly string _tempDirectory;

    public LocalStorageServiceTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "arabicdiraco_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);

        var envMock = new Mock<IWebHostEnvironment>();
        envMock.Setup(e => e.ContentRootPath).Returns(_tempDirectory);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["App:BaseUrl"] = "http://localhost:5000",
                ["Jwt:Secret"] = "ARABICDIRACO_Production_Super_Secure_Secret_Key_At_Least_32_Bytes_Long_2025!"
            })
            .Build();

        _storageService = new LocalStorageService(envMock.Object, config);
    }

    [Fact]
    public async Task UploadAsync_And_DownloadAsync_ShouldRoundtripSuccessfully()
    {
        var content = "This is test audio file content for Arabic Diraco";
        var bytes = Encoding.UTF8.GetBytes(content);
        using var stream = new MemoryStream(bytes);
        var key = "test/audio/sample.mp3";

        var storedKey = await _storageService.UploadAsync(stream, key, "audio/mpeg");
        storedKey.Should().Be(key);

        var exists = await _storageService.ExistsAsync(key);
        exists.Should().BeTrue();

        var meta = await _storageService.GetMetadataAsync(key);
        meta.Should().NotBeNull();
        meta!.ContentLength.Should().Be(bytes.Length);
        meta.ContentType.Should().Be("audio/mpeg");

        using var downloadStream = await _storageService.DownloadAsync(key);
        downloadStream.Should().NotBeNull();
        using var reader = new StreamReader(downloadStream!);
        var downloadedText = await reader.ReadToEndAsync();
        downloadedText.Should().Be(content);

        var deleted = await _storageService.DeleteAsync(key);
        deleted.Should().BeTrue();

        var existsAfter = await _storageService.ExistsAsync(key);
        existsAfter.Should().BeFalse();
    }

    [Fact]
    public async Task CreateSignedUrlAsync_ShouldGenerateValidUrl_AndVerifyToken()
    {
        var key = "private/user1/podcast.mp3";
        var signedUrl = await _storageService.CreateSignedUrlAsync(key, TimeSpan.FromMinutes(15));

        signedUrl.Should().Contain("private%2Fuser1%2Fpodcast.mp3");
        signedUrl.Should().Contain("token=");

        var uri = new Uri(signedUrl);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        var token = query["token"];

        token.Should().NotBeNullOrWhiteSpace();
        var isValid = _storageService.ValidateMediaToken(key, token!);
        isValid.Should().BeTrue();

        var isInvalidToken = _storageService.ValidateMediaToken(key, "invalid-token");
        isInvalidToken.Should().BeFalse();
    }
}

public class UploadLimitServiceTests
{
    [Theory]
    [InlineData(UserRole.User, MediaType.Audio, 500L * 1024 * 1024)]
    [InlineData(UserRole.Creator, MediaType.Audio, 2L * 1024 * 1024 * 1024)]
    [InlineData(UserRole.Admin, MediaType.Audio, 10L * 1024 * 1024 * 1024)]
    [InlineData(UserRole.User, MediaType.Image, 10L * 1024 * 1024)]
    [InlineData(UserRole.Creator, MediaType.Image, 25L * 1024 * 1024)]
    [InlineData(UserRole.User, MediaType.Book, 100L * 1024 * 1024)]
    [InlineData(UserRole.Creator, MediaType.Book, 500L * 1024 * 1024)]
    public void GetMaxUploadSizeBytes_ShouldEnforceRoleAndTypeLimits(UserRole role, MediaType type, long expected)
    {
        var config = new ConfigurationBuilder().Build();
        var limitService = new UploadLimitService(config);
        var limit = limitService.GetMaxUploadSizeBytes(role, type);
        limit.Should().Be(expected);
    }
}

public class MediaModerationServiceTests
{
    private readonly MediaModerationService _moderationService;

    public MediaModerationServiceTests()
    {
        var loggerMock = new Mock<ILogger<MediaModerationService>>();
        _moderationService = new MediaModerationService(loggerMock.Object);
    }

    [Fact]
    public async Task ValidateContentAsync_ShouldRejectExecutableExtension()
    {
        var bytes = Encoding.UTF8.GetBytes("malicious content");
        using var stream = new MemoryStream(bytes);

        var (allowed, reason) = await _moderationService.ValidateContentAsync(stream, "virus.exe", "application/x-msdownload");
        allowed.Should().BeFalse();
        reason.Should().Contain("prohibited");
    }

    [Fact]
    public async Task ValidateContentAsync_ShouldRejectExecutableHeader_EvenWithAudioExtension()
    {
        // MZ header: 0x4D, 0x5A
        var maliciousBytes = new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00 };
        using var stream = new MemoryStream(maliciousBytes);

        var (allowed, reason) = await _moderationService.ValidateContentAsync(stream, "trojan.mp3", "audio/mpeg");
        allowed.Should().BeFalse();
        reason.Should().Contain("prohibited");
    }

    [Fact]
    public async Task ValidateContentAsync_ShouldAllowValidAudio()
    {
        var dummyAudioBytes = new byte[1024];
        using var stream = new MemoryStream(dummyAudioBytes);

        var (allowed, reason) = await _moderationService.ValidateContentAsync(stream, "track.mp3", "audio/mpeg");
        allowed.Should().BeTrue();
        reason.Should().BeNull();
    }
}

public class AudioProcessorTests
{
    [Fact]
    public async Task ExtractMetadataAsync_ShouldCalculateAudioParametersAndWaveform()
    {
        var config = new ConfigurationBuilder().Build();
        var loggerMock = new Mock<ILogger<AudioProcessor>>();
        var processor = new AudioProcessor(config, loggerMock.Object);

        // Generate synthetic audio data (128kbps test stream of 64KB)
        var audioBytes = new byte[64 * 1024];
        using var stream = new MemoryStream(audioBytes);

        var meta = await processor.ExtractMetadataAsync(stream, "episode.mp3");

        meta.Should().NotBeNull();
        meta.DurationSeconds.Should().BeGreaterThan(0);
        meta.BitrateKbps.Should().BeGreaterThan(0);
        meta.SampleRate.Should().Be(44100);
        meta.Channels.Should().Be(2);
        meta.Format.Should().Be("mp3");
        meta.WaveformDataJson.Should().NotBeNullOrWhiteSpace();
        meta.WaveformDataJson.Should().Contain("[");
    }
}

public class ChannelMediaProcessingQueueTests
{
    [Fact]
    public async Task EnqueueAndDequeue_ShouldPassMediaIdCorrectly()
    {
        var queue = new ChannelMediaProcessingQueue();
        var mediaId = Guid.NewGuid();

        await queue.EnqueueAsync(mediaId);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var dequeuedId = await queue.DequeueAsync(cts.Token);

        dequeuedId.Should().Be(mediaId);
    }
}
