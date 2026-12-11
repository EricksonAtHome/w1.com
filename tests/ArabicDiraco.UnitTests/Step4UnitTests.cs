using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;
using ArabicDiraco.Domain.Events;
using ArabicDiraco.Infrastructure.Persistence;
using ArabicDiraco.Infrastructure.Services;
using Xunit;

namespace ArabicDiraco.UnitTests;

public class Step4UnitTests
{
    private ArabicDiracoDbContext CreateInMemoryDb(string dbName)
    {
        var options = new DbContextOptionsBuilder<ArabicDiracoDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;
        return new ArabicDiracoDbContext(options);
    }

    [Fact]
    public async Task CommentModeration_ShouldReject_EmptyOrWhitespaceComment()
    {
        using var db = CreateInMemoryDb(nameof(CommentModeration_ShouldReject_EmptyOrWhitespaceComment));
        var service = new CommentModerationService(db);

        var (approved, status, reason) = await service.ValidateCommentAsync("   ", Guid.NewGuid());

        approved.Should().BeFalse();
        status.Should().Be(CommentStatus.Removed);
        reason.Should().Contain("empty");
    }

    [Fact]
    public async Task CommentModeration_ShouldReject_ProhibitedWords()
    {
        using var db = CreateInMemoryDb(nameof(CommentModeration_ShouldReject_ProhibitedWords));
        var service = new CommentModerationService(db);

        var (approved, status, reason) = await service.ValidateCommentAsync("Hey check this out buy-crypto-now fast!", Guid.NewGuid());

        approved.Should().BeFalse();
        status.Should().Be(CommentStatus.Hidden);
        reason.Should().Contain("prohibited or abusive content");
    }

    [Fact]
    public async Task CommentModeration_ShouldApprove_CleanValidComment()
    {
        using var db = CreateInMemoryDb(nameof(CommentModeration_ShouldApprove_CleanValidComment));
        var service = new CommentModerationService(db);

        var (approved, status, reason) = await service.ValidateCommentAsync("This is a thoughtful, high quality comment on the article.", Guid.NewGuid());

        approved.Should().BeTrue();
        status.Should().Be(CommentStatus.Visible);
        reason.Should().BeNull();
    }

    [Fact]
    public async Task TrendingService_ShouldScoreAndRank_BasedOnMetricsAndDecay()
    {
        using var db = CreateInMemoryDb(nameof(TrendingService_ShouldScoreAndRank_BasedOnMetricsAndDecay));
        var cacheMock = new Mock<ICacheService>();
        cacheMock.Setup(c => c.GetAsync<List<TrendingItemDto>>(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((List<TrendingItemDto>?)null);

        var author = new User { Id = Guid.NewGuid(), DisplayName = "Journalist", Username = "journo" };
        db.Users.Add(author);

        var freshArticle = new Article
        {
            Id = Guid.NewGuid(),
            Title = "Viral Fresh News",
            Slug = "viral-fresh-news",
            Summary = "Breaking story",
            Content = "Story content...",
            AuthorId = author.Id,
            Author = author,
            Status = ContentPublishStatus.Published,
            PublishedAtUtc = DateTime.UtcNow.AddHours(-1),
            ViewCount = 1000,
            LikeCount = 100,
            CommentCount = 20
        };

        var olderArticle = new Article
        {
            Id = Guid.NewGuid(),
            Title = "Older News Story",
            Slug = "older-news-story",
            Summary = "Old story",
            Content = "Story content...",
            AuthorId = author.Id,
            Author = author,
            Status = ContentPublishStatus.Published,
            PublishedAtUtc = DateTime.UtcNow.AddDays(-6),
            ViewCount = 50,
            LikeCount = 2,
            CommentCount = 0
        };

        db.Articles.AddRange(freshArticle, olderArticle);
        await db.SaveChangesAsync();

        var trendingService = new TrendingService(db, cacheMock.Object);
        var trending = await trendingService.GetTrendingAsync("articles", "week", 10);

        trending.Should().NotBeEmpty();
        trending.First().Id.Should().Be(freshArticle.Id);
        trending.First().Score.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task SearchService_AdvancedSearch_ShouldFilterByCreatorAndCategory()
    {
        using var db = CreateInMemoryDb(nameof(SearchService_AdvancedSearch_ShouldFilterByCreatorAndCategory));

        var catTech = new Category { Id = Guid.NewGuid(), Name = "Technology", Slug = "technology" };
        var catHealth = new Category { Id = Guid.NewGuid(), Name = "Health", Slug = "health" };
        db.Categories.AddRange(catTech, catHealth);

        var creatorA = new User { Id = Guid.NewGuid(), DisplayName = "Alice Tech", Username = "alicetech" };
        var creatorB = new User { Id = Guid.NewGuid(), DisplayName = "Bob Health", Username = "bobhealth" };
        db.Users.AddRange(creatorA, creatorB);

        var articleA = new Article
        {
            Id = Guid.NewGuid(),
            Title = "AI Breakthroughs in 2026",
            Slug = "ai-breakthroughs-2026",
            Summary = "New AI models released",
            Content = "Full text about neural networks...",
            AuthorId = creatorA.Id,
            Author = creatorA,
            Status = ContentPublishStatus.Published,
            PublishedAtUtc = DateTime.UtcNow.AddDays(-1)
        };
        articleA.ArticleCategories.Add(new ArticleCategory { ArticleId = articleA.Id, CategoryId = catTech.Id, Category = catTech });

        var articleB = new Article
        {
            Id = Guid.NewGuid(),
            Title = "Healthy Living Habits",
            Slug = "healthy-living-habits",
            Summary = "Nutrition and sleep tips",
            Content = "Full text about nutrition...",
            AuthorId = creatorB.Id,
            Author = creatorB,
            Status = ContentPublishStatus.Published,
            PublishedAtUtc = DateTime.UtcNow.AddDays(-2)
        };
        articleB.ArticleCategories.Add(new ArticleCategory { ArticleId = articleB.Id, CategoryId = catHealth.Id, Category = catHealth });

        db.Articles.AddRange(articleA, articleB);
        await db.SaveChangesAsync();

        var searchService = new SearchService(db);

        // Search category=Technology
        var techResults = await searchService.SearchAdvancedAsync(
            query: "",
            typeFilter: "articles",
            category: "Technology",
            pageSize: 10
        );

        techResults.Items.Should().HaveCount(1);
        techResults.Items.First().Title.Should().Be("AI Breakthroughs in 2026");

        // Search creator=Alice
        var creatorResults = await searchService.SearchAdvancedAsync(
            query: "",
            typeFilter: "articles",
            creator: "Alice",
            pageSize: 10
        );

        creatorResults.Items.Should().HaveCount(1);
        creatorResults.Items.First().Title.Should().Be("AI Breakthroughs in 2026");
    }

    [Fact]
    public async Task DomainEventDispatcher_ShouldSendNotification_WhenCreatorFollowed()
    {
        using var db = CreateInMemoryDb(nameof(DomainEventDispatcher_ShouldSendNotification_WhenCreatorFollowed));

        var follower = new User { Id = Guid.NewGuid(), DisplayName = "Follower User", Username = "follower" };
        var creator = new User { Id = Guid.NewGuid(), DisplayName = "Creator Pro", Username = "creatorpro" };
        db.Users.AddRange(follower, creator);
        await db.SaveChangesAsync();

        var notifMock = new Mock<INotificationService>();
        var auditMock = new Mock<IAuditService>();
        var loggerMock = new Mock<ILogger<DomainEventDispatcher>>();

        var dispatcher = new DomainEventDispatcher(db, notifMock.Object, auditMock.Object, loggerMock.Object);

        await dispatcher.DispatchAsync(new UserFollowedCreatorEvent(follower.Id, creator.Id));

        notifMock.Verify(n => n.SendNotificationAsync(
            creator.Id,
            It.Is<string>(s => s.Contains("New Follower")),
            It.Is<string>(s => s.Contains(follower.DisplayName)),
            NotificationType.NewFollower,
            ContentType.User,
            follower.Id,
            It.IsAny<CancellationToken>()
        ), Times.Once);

        auditMock.Verify(a => a.LogAsync("UserFollowedCreator", "User", creator.Id.ToString(), It.IsAny<object>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
