using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using ArabicDiraco.Api.Configuration;
using ArabicDiraco.Application.Common;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;
using ArabicDiraco.Infrastructure.Persistence;
using ArabicDiraco.Infrastructure.Services;
using Xunit;

namespace ArabicDiraco.UnitTests;

public class Step7UnitTests
{
    private ArabicDiracoDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<ArabicDiracoDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ArabicDiracoDbContext(options);
    }

    [Fact]
    public void ConfigurationValidator_ProductionWithDefaultJwt_ShouldFailValidation()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=db;Database=prod;Username=arabicdiraco;Password=secret",
                ["Jwt:Secret"] = "DevSecretKeyThatIsTooShortAndInsecure"
            })
            .Build();

        var mockEnv = new Mock<IHostEnvironment>();
        mockEnv.Setup(e => e.EnvironmentName).Returns(Environments.Production);

        var act = () => ConfigurationValidator.ValidateProductionConfiguration(config, mockEnv.Object, Serilog.Log.Logger);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*Production requires a cryptographically secure JWT secret*");
    }

    [Fact]
    public void ConfigurationValidator_ProductionWithValidSecrets_ShouldSucceed()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=db.prod.internal;Port=5432;Database=arabicdiraco_db;Username=arabicdiraco;Password=SuperSecurePassword2026!",
                ["Jwt:Secret"] = "CustomSuperStrongAndUniqueSecretKeyForProduction2026!ArabicDiracoPlatform",
                ["Storage:Provider"] = "Local",
                ["FeatureFlags:PaymentsEnabled"] = "false"
            })
            .Build();

        var mockEnv = new Mock<IHostEnvironment>();
        mockEnv.Setup(e => e.EnvironmentName).Returns(Environments.Production);

        var act = () => ConfigurationValidator.ValidateProductionConfiguration(config, mockEnv.Object, Serilog.Log.Logger);
        act.Should().NotThrow();
    }

    [Fact]
    public async Task AuthService_RefreshTokenReuse_ShouldRevokeAllUserTokensAndAlert()
    {
        using var db = CreateInMemoryDbContext();
        var hasher = new PasswordHasher();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = "UnitTestingSecretKeyMustBeAtLeast32BytesLong!",
                ["Jwt:Issuer"] = "https://diraco.com",
                ["Jwt:Audience"] = "https://diraco.com",
                ["Jwt:AccessTokenMinutes"] = "15"
            })
            .Build();

        var tokenService = new TokenService(config);
        var auditMock = new Mock<IAuditService>();
        var emailMock = new Mock<IEmailService>();
        var authService = new AuthService(db, hasher, tokenService, auditMock.Object, emailMock.Object);

        var user = new User
        {
            Email = "target@diraco.com",
            Username = "target",
            PasswordHash = hasher.HashPassword("TestPass123!"),
            DisplayName = "Target User",
            Role = UserRole.User,
            Status = UserStatus.Active
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        // Create initial token
        var loginResult = await authService.LoginAsync(new LoginRequest(user.Email, "TestPass123!"), "127.0.0.1", "TestAgent");
        loginResult.IsSuccess.Should().BeTrue();
        var token1 = loginResult.Value.RefreshToken;

        // Normal rotate token1 -> token2
        var refreshResult = await authService.RefreshTokenAsync(token1, "127.0.0.1", "TestAgent");
        refreshResult.IsSuccess.Should().BeTrue();
        var token2 = refreshResult.Value.RefreshToken;

        // An attacker now replays the already-used token1
        var attackerResult = await authService.RefreshTokenAsync(token1, "192.168.1.1", "MaliciousAgent");
        attackerResult.IsFailure.Should().BeTrue();
        attackerResult.Error.Should().Contain("revoked");

        // Verify that token2 was also revoked immediately as a result of token reuse detection
        var token2InDb = await db.RefreshTokens.FirstAsync(r => r.Token == token2);
        token2InDb.IsRevoked.Should().BeTrue();

        // Verify audit service was invoked with reuse alert
        auditMock.Verify(a => a.LogAsync(
            "SecurityAlert_RefreshTokenReuseDetected",
            nameof(User),
            user.Id.ToString(),
            It.IsAny<object>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AuditLog_Immutability_ModificationOrDeletion_ShouldThrowException()
    {
        using var db = CreateInMemoryDbContext();
        var log = new AuditLog
        {
            UserId = Guid.NewGuid(),
            Action = "TestImmutableAction",
            EntityName = "Article",
            EntityId = Guid.NewGuid().ToString()
        };
        db.AuditLogs.Add(log);
        await db.SaveChangesAsync();

        // Attempting to modify
        log.Action = "TamperedAction";
        var actModify = async () => await db.SaveChangesAsync();
        await actModify.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*strictly immutable*");
    }

    [Fact]
    public async Task FinancialTransaction_Immutability_ModificationOrDeletion_ShouldThrowException()
    {
        using var db = CreateInMemoryDbContext();
        var tx = new FinancialTransaction
        {
            UserId = Guid.NewGuid(),
            Type = TransactionType.Charge,
            Amount = 19.99m,
            Currency = "EUR"
        };
        db.FinancialTransactions.Add(tx);
        await db.SaveChangesAsync();

        // Attempting to delete
        db.FinancialTransactions.Remove(tx);
        var actDelete = async () => await db.SaveChangesAsync();
        await actDelete.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*strictly immutable*");
    }

    [Fact]
    public async Task MediaProcessingJobService_DeadLetterAndRetry_ShouldResetToQueuedWithHighPriority()
    {
        using var db = CreateInMemoryDbContext();
        var service = new MediaProcessingJobService(db, NullLogger<MediaProcessingJobService>.Instance);

        var mediaId = Guid.NewGuid();
        db.Media.Add(new Media
        {
            Id = mediaId,
            FileName = "test.mp3",
            OriginalFileName = "test.mp3",
            StorageKey = "uploads/test.mp3",
            ContentType = "audio/mpeg",
            MediaType = MediaType.Audio,
            FileSize = 1024
        });
        await db.SaveChangesAsync();

        var job = await service.CreateJobAsync(mediaId, JobType.AUDIO_TRANSCODE, JobPriority.LOW);
        job.Status.Should().Be(JobStatus.QUEUED);

        // Manually exhaust retries into Dead Letter
        job.Status = JobStatus.DEAD_LETTER;
        job.Attempts = 3;
        job.ErrorMessage = "Transcoding error: corrupt frame";
        await db.SaveChangesAsync();

        var deadLetters = await service.GetDeadLetterJobsAsync();
        deadLetters.Should().Contain(j => j.Id == job.Id);

        // Admin retry
        var retried = await service.RetryDeadLetterJobAsync(job.Id);
        retried.Should().BeTrue();

        var updatedJob = await db.MediaProcessingJobs.FindAsync(job.Id);
        updatedJob!.Status.Should().Be(JobStatus.QUEUED);
        updatedJob.Priority.Should().Be(JobPriority.HIGH); // Retried jobs escalated to high priority
        updatedJob.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public void FeatureFlagService_Flags_ShouldEvaluateCorrectly()
    {
        var mockMonitor = new Mock<IOptionsMonitor<FeatureFlagOptions>>();
        mockMonitor.Setup(m => m.CurrentValue).Returns(new FeatureFlagOptions
        {
            VideoEnabled = true,
            PaymentsEnabled = false,
            RecommendationsEnabled = true
        });

        var flagService = new FeatureFlagService(mockMonitor.Object);
        flagService.IsEnabled("video").Should().BeTrue();
        flagService.IsEnabled("payments").Should().BeFalse();
        flagService.IsEnabled("recommendations").Should().BeTrue();
        flagService.IsEnabled("nonExistentFeature").Should().BeTrue(); // default to true
    }
}
