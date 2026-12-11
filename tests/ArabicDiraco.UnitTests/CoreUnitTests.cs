using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Application.Validators;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;
using ArabicDiraco.Infrastructure.Persistence;
using ArabicDiraco.Infrastructure.Services;
using Xunit;

namespace ArabicDiraco.UnitTests;

public class SecurityAndAuthTests
{
    [Fact]
    public void PasswordHasher_ShouldHashAndVerifyPasswordCorrectly()
    {
        var hasher = new PasswordHasher();
        var password = "SecurePassword123!";

        var hash = hasher.HashPassword(password);
        var verified = hasher.VerifyPassword(password, hash);
        var invalidVerified = hasher.VerifyPassword("WrongPassword", hash);

        hash.Should().NotBeNullOrWhiteSpace();
        verified.Should().BeTrue();
        invalidVerified.Should().BeFalse();
    }

    [Fact]
    public void TokenService_ShouldGenerateAndValidateToken()
    {
        var configMock = new Mock<Microsoft.Extensions.Configuration.IConfiguration>();
        configMock.Setup(c => c["Jwt:Secret"]).Returns("A_Very_Secret_Key_At_Least_32_Characters_Long_For_Testing!");
        configMock.Setup(c => c["Jwt:Issuer"]).Returns("https://diraco.com");
        configMock.Setup(c => c["Jwt:Audience"]).Returns("https://diraco.com");
        configMock.Setup(c => c["Jwt:AccessTokenMinutes"]).Returns("15");

        var tokenService = new TokenService(configMock.Object);
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "test@diraco.com",
            Username = "testuser",
            DisplayName = "Test User",
            Role = UserRole.Creator
        };

        var token = tokenService.GenerateAccessToken(user);
        var validatedId = tokenService.ValidateAccessToken(token);

        token.Should().NotBeNullOrWhiteSpace();
        validatedId.Should().Be(user.Id);
    }
}

public class RssFeedServiceTests
{
    [Fact]
    public async Task RssFeedService_ShouldGenerateValidItunesPodcastXml()
    {
        var options = new DbContextOptionsBuilder<ArabicDiracoDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var db = new ArabicDiracoDbContext(options);
        var creator = new User
        {
            Id = Guid.NewGuid(),
            Email = "host@diraco.com",
            Username = "host",
            DisplayName = "Host Name",
            PasswordHash = "hash"
        };
        db.Users.Add(creator);

        var podcast = new Podcast
        {
            Id = Guid.NewGuid(),
            Title = "The Daily Signal",
            Slug = "the-daily-signal",
            Description = "Daily investigative news",
            CreatorId = creator.Id,
            Language = "en",
            IsExplicit = false,
            Category = "News"
        };
        db.Podcasts.Add(podcast);

        var episode = new PodcastEpisode
        {
            Id = Guid.NewGuid(),
            PodcastId = podcast.Id,
            Title = "Episode 1: The First Wave",
            Slug = "ep-1-first-wave",
            Description = "Introductory episode details",
            AudioFileUrl = "https://cdn.diraco.com/audio/ep01.mp3",
            DurationSeconds = 1800,
            FileSizeBytes = 25000000,
            EpisodeNumber = 1,
            SeasonNumber = 1,
            Status = ContentPublishStatus.Published,
            PublishedAtUtc = DateTime.UtcNow
        };
        db.PodcastEpisodes.Add(episode);
        await db.SaveChangesAsync();

        var rssService = new RssFeedService(db);
        var xml = await rssService.GeneratePodcastRssAsync(podcast.Id, "https://diraco.com");

        xml.Should().Contain("encoding=\"utf-8\"");
        xml.Should().Contain("<rss version=\"2.0\"");
        xml.Should().Contain("xmlns:itunes=\"http://www.itunes.com/dtds/podcast-1.0.dtd\"");
        xml.Should().Contain("<title>The Daily Signal</title>");
        xml.Should().Contain("<title>Episode 1: The First Wave</title>");
        xml.Should().Contain("url=\"https://cdn.diraco.com/audio/ep01.mp3\"");
        xml.Should().Contain("<itunes:duration>1800</itunes:duration>");
    }
}

public class ValidationTests
{
    [Fact]
    public void RegisterRequestValidator_ShouldRejectInvalidEmailOrShortPassword()
    {
        var validator = new RegisterRequestValidator();
        var invalidReq = new RegisterRequest("invalid-email", "ab", "short", "");

        var result = validator.Validate(invalidReq);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Email");
        result.Errors.Should().Contain(e => e.PropertyName == "Username");
        result.Errors.Should().Contain(e => e.PropertyName == "Password");
        result.Errors.Should().Contain(e => e.PropertyName == "DisplayName");
    }

    [Fact]
    public void CreateArticleRequestValidator_ShouldValidateRequiredFields()
    {
        var validator = new CreateArticleRequestValidator();
        var invalid = new CreateArticleRequest("", "", "", null, null, null, false, false, false, null, null, null);

        var result = validator.Validate(invalid);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Title");
        result.Errors.Should().Contain(e => e.PropertyName == "Summary");
        result.Errors.Should().Contain(e => e.PropertyName == "Content");
    }
}
