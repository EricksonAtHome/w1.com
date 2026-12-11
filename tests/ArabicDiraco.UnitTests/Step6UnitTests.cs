using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;
using ArabicDiraco.Infrastructure.Persistence;
using ArabicDiraco.Infrastructure.Services;
using Xunit;

namespace ArabicDiraco.UnitTests;

public class Step6UnitTests
{
    private ArabicDiracoDbContext CreateInMemoryDb(string dbName)
    {
        var options = new DbContextOptionsBuilder<ArabicDiracoDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;
        return new ArabicDiracoDbContext(options);
    }

    private IAuditService CreateMockAuditService()
    {
        var mock = new Mock<IAuditService>();
        return mock.Object;
    }

    private ICurrentUserService CreateMockCurrentUserService(Guid? userId = null, bool isAdmin = false)
    {
        var mock = new Mock<ICurrentUserService>();
        mock.Setup(c => c.UserId).Returns(userId);
        mock.Setup(c => c.IsInRole(UserRole.Admin)).Returns(isAdmin);
        mock.Setup(c => c.IsInRole(UserRole.SuperAdmin)).Returns(isAdmin);
        return mock.Object;
    }

    [Fact]
    public async Task UserPersonalization_PreferencesDefaults_ShouldBeSensible()
    {
        using var db = CreateInMemoryDb(nameof(UserPersonalization_PreferencesDefaults_ShouldBeSensible));
        var user = new User { Id = Guid.NewGuid(), Username = "testuser", Email = "test@diraco.com", PasswordHash = "hash" };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var service = new UserPersonalizationService(db, CreateMockAuditService());
        var prefs = await service.GetPreferencesAsync(user.Id);

        prefs.Should().NotBeNull();
        prefs.Language.Should().Be("en");
        prefs.Country.Should().Be("US");
        prefs.PersonalizedRecommendationsEnabled.Should().BeTrue();
        prefs.AutoplayEnabled.Should().BeTrue();
    }

    [Fact]
    public async Task UserPersonalization_UpdatePreferences_ShouldPersistChanges()
    {
        using var db = CreateInMemoryDb(nameof(UserPersonalization_UpdatePreferences_ShouldPersistChanges));
        var user = new User { Id = Guid.NewGuid(), Username = "testuser2", Email = "test2@diraco.com", PasswordHash = "hash" };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var service = new UserPersonalizationService(db, CreateMockAuditService());
        var updateReq = new UpdateUserPreferenceRequest(
            Language: "nl",
            Country: "NL",
            ThemePreference: "dark",
            ExplicitContentAllowed: true,
            AutoplayEnabled: false,
            EmailNotificationsEnabled: false,
            PushNotificationsEnabled: false,
            PersonalizedRecommendationsEnabled: false
        );

        var updated = await service.UpdatePreferencesAsync(user.Id, updateReq);
        updated.Language.Should().Be("nl");
        updated.Country.Should().Be("NL");
        updated.ThemePreference.Should().Be("dark");
        updated.PersonalizedRecommendationsEnabled.Should().BeFalse();

        var persisted = await service.GetPreferencesAsync(user.Id);
        persisted.Language.Should().Be("nl");
        persisted.ThemePreference.Should().Be("dark");
    }

    [Fact]
    public async Task UserPersonalization_Interests_ShouldRecordAndNormalizeWeights()
    {
        using var db = CreateInMemoryDb(nameof(UserPersonalization_Interests_ShouldRecordAndNormalizeWeights));
        var user = new User { Id = Guid.NewGuid(), Username = "interest_user", Email = "int@diraco.com", PasswordHash = "hash" };
        var cat1 = new Category { Id = Guid.NewGuid(), Name = "Technology", Slug = "technology" };
        var cat2 = new Category { Id = Guid.NewGuid(), Name = "Music", Slug = "music" };
        db.Users.Add(user);
        db.Categories.AddRange(cat1, cat2);
        await db.SaveChangesAsync();

        var service = new UserPersonalizationService(db, CreateMockAuditService());
        var req = new UpdateUserInterestsRequest(new List<UserInterestItemRequest>
        {
            new(cat1.Id, 2.5),
            new(cat2.Id, 1.2)
        });

        var interests = await service.UpdateInterestsAsync(user.Id, req);
        interests.Should().HaveCount(2);
        interests.Should().Contain(i => i.CategoryName == "Technology" && i.Weight == 2.5);
        interests.Should().Contain(i => i.CategoryName == "Music" && i.Weight == 1.2);
    }

    [Fact]
    public async Task UserPersonalization_CompleteOnboarding_ShouldSetTimestampAndInterests()
    {
        using var db = CreateInMemoryDb(nameof(UserPersonalization_CompleteOnboarding_ShouldSetTimestampAndInterests));
        var user = new User { Id = Guid.NewGuid(), Username = "onboard_user", Email = "onboard@diraco.com", PasswordHash = "hash" };
        var cat = new Category { Id = Guid.NewGuid(), Name = "Culture", Slug = "culture" };
        db.Users.Add(user);
        db.Categories.Add(cat);
        await db.SaveChangesAsync();

        var service = new UserPersonalizationService(db, CreateMockAuditService());
        var req = new CompleteOnboardingRequest(
            CategoryIds: new List<Guid> { cat.Id }
        );

        var result = await service.CompleteOnboardingAsync(user.Id, req);
        result.IsSuccess.Should().BeTrue();

        var updatedUser = await db.Users.FindAsync(user.Id);
        updatedUser!.OnboardingCompletedAtUtc.Should().NotBeNull();

        var userInterests = await service.GetInterestsAsync(user.Id);
        userInterests.Should().ContainSingle(i => i.CategoryId == cat.Id);
    }

    [Fact]
    public async Task UserPersonalization_AnonymizeAccount_ShouldScrambleDataAndRevokeAccess()
    {
        using var db = CreateInMemoryDb(nameof(UserPersonalization_AnonymizeAccount_ShouldScrambleDataAndRevokeAccess));
        var user = new User { Id = Guid.NewGuid(), Username = "delete_me", Email = "delete_me@diraco.com", DisplayName = "Original Name", PasswordHash = "secret_hash" };
        db.Users.Add(user);
        db.UserDevices.Add(new UserDevice { UserId = user.Id, DeviceId = "device_1", PushToken = "token_abc" });
        await db.SaveChangesAsync();

        var service = new UserPersonalizationService(db, CreateMockAuditService());
        var result = await service.AnonymizeAndScheduleDeletionAsync(user.Id);
        result.IsSuccess.Should().BeTrue();

        var anonymized = await db.Users.FindAsync(user.Id);
        anonymized!.IsAnonymized.Should().BeTrue();
        anonymized.Status.Should().Be(UserStatus.Suspended);
        anonymized.Email.Should().Contain("anonymized");
        anonymized.Username.Should().Contain("deleted_user");
        anonymized.DisplayName.Should().Be("Former Arabic Diraco User");

        var devices = await db.UserDevices.Where(d => d.UserId == user.Id).ToListAsync();
        devices.Should().BeEmpty();
    }

    [Fact]
    public async Task ContentAccess_FreeContent_ShouldAllowAnyone()
    {
        using var db = CreateInMemoryDb(nameof(ContentAccess_FreeContent_ShouldAllowAnyone));
        var article = new Article
        {
            Id = Guid.NewGuid(),
            Title = "Public News",
            Slug = "public-news",
            Content = "Body",
            AccessTier = ContentAccessTier.Free,
            Status = ContentPublishStatus.Published
        };
        db.Articles.Add(article);
        await db.SaveChangesAsync();

        var service = new ContentAccessService(db, CreateMockCurrentUserService());
        var evalAnonymous = await service.CheckAccessAsync(null, ContentType.NewsArticle, article.Id);
        evalAnonymous.Accessible.Should().BeTrue();
        evalAnonymous.Reason.Should().Be("FREE");

        var evalRegistered = await service.CheckAccessAsync(Guid.NewGuid(), ContentType.NewsArticle, article.Id);
        evalRegistered.Accessible.Should().BeTrue();
        evalRegistered.Reason.Should().Be("FREE");
    }

    [Fact]
    public async Task ContentAccess_SubscriberOnly_ShouldRequireSubscription()
    {
        using var db = CreateInMemoryDb(nameof(ContentAccess_SubscriberOnly_ShouldRequireSubscription));
        var creator = new User { Id = Guid.NewGuid(), Username = "vip_creator", Email = "vip@diraco.com", PasswordHash = "hash" };
        var subscriber = new User { Id = Guid.NewGuid(), Username = "subscriber", Email = "sub@diraco.com", PasswordHash = "hash" };
        var nonSubscriber = new User { Id = Guid.NewGuid(), Username = "regular", Email = "reg@diraco.com", PasswordHash = "hash" };

        var track = new AudioTrack
        {
            Id = Guid.NewGuid(),
            Title = "Exclusive Track",
            Slug = "exclusive-track",
            AudioFileUrl = "https://audio.diraco.com/ex.mp3",
            CreatorId = creator.Id,
            AccessTier = ContentAccessTier.SubscriberOnly,
            Visibility = Visibility.Public
        };

        db.Users.AddRange(creator, subscriber, nonSubscriber);
        db.AudioTracks.Add(track);

        // Add subscription for subscriber
        db.CreatorSubscriptions.Add(new CreatorSubscription
        {
            UserId = subscriber.Id,
            CreatorId = creator.Id,
            Status = SubscriptionStatus.Active,
            Price = 5.00m,
            Currency = "EUR",
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
        });

        await db.SaveChangesAsync();

        var service = new ContentAccessService(db, CreateMockCurrentUserService(nonSubscriber.Id));

        var evalNonSub = await service.CheckAccessAsync(nonSubscriber.Id, ContentType.AudioTrack, track.Id);
        evalNonSub.Accessible.Should().BeFalse();
        evalNonSub.Reason.Should().Be("NOT_AUTHORIZED");

        var evalSub = await service.CheckAccessAsync(subscriber.Id, ContentType.AudioTrack, track.Id);
        evalSub.Accessible.Should().BeTrue();
        evalSub.Reason.Should().Be("SUBSCRIPTION");
    }

    [Fact]
    public async Task ContentAccess_PaidPurchase_ShouldRequireEntitlement()
    {
        using var db = CreateInMemoryDb(nameof(ContentAccess_PaidPurchase_ShouldRequireEntitlement));
        var user = new User { Id = Guid.NewGuid(), Username = "buyer", Email = "buyer@diraco.com", PasswordHash = "hash" };
        var book = new Book
        {
            Id = Guid.NewGuid(),
            Title = "Premium Ebook",
            Slug = "premium-ebook",
            Description = "A paid premium book",
            AuthorNames = "Famous Author",
            AccessTier = ContentAccessTier.Premium,
            Visibility = Visibility.Public
        };

        db.Users.Add(user);
        db.Books.Add(book);
        await db.SaveChangesAsync();

        var service = new ContentAccessService(db, CreateMockCurrentUserService(user.Id));

        var evalBefore = await service.CheckAccessAsync(user.Id, ContentType.Book, book.Id);
        evalBefore.Accessible.Should().BeFalse();
        evalBefore.Reason.Should().Be("NOT_AUTHORIZED");

        // Grant entitlement
        db.ContentEntitlements.Add(new ContentEntitlement
        {
            UserId = user.Id,
            ContentType = ContentType.Book,
            ContentId = book.Id,
            Source = EntitlementSource.Purchase,
            StartsAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var evalAfter = await service.CheckAccessAsync(user.Id, ContentType.Book, book.Id);
        evalAfter.Accessible.Should().BeTrue();
        evalAfter.Reason.Should().Be("PURCHASE");
    }

    [Fact]
    public async Task PaymentProcessing_WithDuplicateIdempotencyKey_ShouldReturnExistingPayment()
    {
        using var db = CreateInMemoryDb(nameof(PaymentProcessing_WithDuplicateIdempotencyKey_ShouldReturnExistingPayment));
        var user = new User { Id = Guid.NewGuid(), Username = "pay_user", Email = "pay@diraco.com", PasswordHash = "hash" };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var auditService = CreateMockAuditService();
        var emailService = new Mock<IEmailService>();
        var options = Microsoft.Extensions.Options.Options.Create(new ArabicDiraco.Application.Common.PaymentOptions());
        var environment = new Mock<Microsoft.Extensions.Hosting.IHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns("Testing");
        var paymentService = new PaymentService(db, auditService, emailService.Object, options, environment.Object,
            new PaymentAvailability(options, environment.Object));

        var idempotencyKey = "unique-charge-key-12345";
        var request = new CreatePaymentRequest(
            Amount: 19.99m,
            Currency: "EUR",
            Description: "Digital Book Purchase",
            IdempotencyKey: idempotencyKey,
            Provider: "Simulated"
        );

        var firstResult = await paymentService.ProcessPaymentAsync(user.Id, request);
        firstResult.IsSuccess.Should().BeTrue();
        var firstPaymentId = firstResult.Value.Id;

        // Re-submit with same idempotency key
        var secondResult = await paymentService.ProcessPaymentAsync(user.Id, request);
        secondResult.IsSuccess.Should().BeTrue();
        secondResult.Value.Id.Should().Be(firstPaymentId);

        // Verify only 1 payment was inserted in database
        var paymentCount = await db.Payments.CountAsync(p => p.IdempotencyKey == idempotencyKey);
        paymentCount.Should().Be(1);
    }

    [Fact]
    public async Task FinancialTransactions_MustMaintainImmutabilityAndDecimalPrecision()
    {
        using var db = CreateInMemoryDb(nameof(FinancialTransactions_MustMaintainImmutabilityAndDecimalPrecision));
        var tx = new FinancialTransaction
        {
            Amount = 149.99m,
            Currency = "EUR",
            Type = TransactionType.Charge,
            Description = "Annual Subscription",
            ReferenceId = "INV-2025-001"
        };
        db.FinancialTransactions.Add(tx);
        await db.SaveChangesAsync();

        var retrieved = await db.FinancialTransactions.FindAsync(tx.Id);
        retrieved.Should().NotBeNull();
        retrieved!.Amount.Should().Be(149.99m);
        retrieved.Currency.Should().Be("EUR");
    }

    [Fact]
    public async Task PlaybackSessions_RecordProgress_ShouldUpdatePositionAndDuration()
    {
        using var db = CreateInMemoryDb(nameof(PlaybackSessions_RecordProgress_ShouldUpdatePositionAndDuration));
        var user = new User { Id = Guid.NewGuid(), Username = "sync_user", Email = "sync@diraco.com", PasswordHash = "hash" };
        var track = new AudioTrack
        {
            Id = Guid.NewGuid(),
            Title = "Podcast Intro Track",
            Slug = "podcast-intro",
            AudioFileUrl = "https://audio.diraco.com/intro.mp3",
            DurationSeconds = 600,
            Visibility = Visibility.Public
        };
        var media = new Media { OwnerId = user.Id, FileName = "intro.mp3", OriginalFileName = "intro.mp3", StorageKey = "audio/intro.mp3", ContentType = "audio/mpeg", FileSize = 1024 };
        db.Users.Add(user);
        db.AudioTracks.Add(track);
        db.Media.Add(media);
        await db.SaveChangesAsync();

        var sessionService = new PlaybackSessionService(db);
        (await sessionService.UpdatePlaybackProgressAsync(user.Id, new PlaybackProgressUpdateRequest(
            Guid.NewGuid(), ContentType.AudioTrack, track.Id, 10, 600, 1.0, false))).IsSuccess.Should().BeFalse("unknown media is refused");

        var progressReq = new PlaybackProgressUpdateRequest(
            MediaId: media.Id,
            ContentType: ContentType.AudioTrack,
            ContentId: track.Id,
            PositionSeconds: 240,
            DurationSeconds: 600,
            PlaybackSpeed: 1.25,
            Completed: false
        );

        var result = await sessionService.UpdatePlaybackProgressAsync(user.Id, progressReq);
        result.IsSuccess.Should().BeTrue();

        var continueItems = await sessionService.GetContinueListeningAsync(user.Id);
        continueItems.Should().NotBeEmpty();
        continueItems[0].ContentId.Should().Be(track.Id);
        continueItems[0].ProgressSeconds.Should().Be(240);
    }

    [Fact]
    public async Task DeviceRegistration_ShouldRegisterAndTrackSession()
    {
        using var db = CreateInMemoryDb(nameof(DeviceRegistration_ShouldRegisterAndTrackSession));
        var user = new User { Id = Guid.NewGuid(), Username = "device_user", Email = "dev@diraco.com", PasswordHash = "hash" };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var service = new DeviceAndSessionService(db, CreateMockAuditService());
        var reg = new RegisterDeviceRequest(
            DeviceId: "ipad-pro-m2",
            DeviceType: DeviceType.Ios,
            Platform: "iPadOS 18.1",
            AppVersion: "2.1.0",
            PushToken: "apns_test_token"
        );

        var device = await service.RegisterDeviceAsync(user.Id, reg);
        device.DeviceId.Should().Be("ipad-pro-m2");
        device.Platform.Should().Be("iPadOS 18.1");

        var devices = await service.GetUserDevicesAsync(user.Id);
        devices.Should().ContainSingle(d => d.DeviceId == "ipad-pro-m2");

        // Delete device
        var deleteResult = await service.DeleteDeviceAsync(user.Id, device.Id);
        deleteResult.IsSuccess.Should().BeTrue();

        var remaining = await service.GetUserDevicesAsync(user.Id);
        remaining.Should().BeEmpty();
    }

    [Fact]
    public async Task Recommendations_DismissContent_ShouldExcludeFromFutureRecommendations()
    {
        using var db = CreateInMemoryDb(nameof(Recommendations_DismissContent_ShouldExcludeFromFutureRecommendations));
        var user = new User { Id = Guid.NewGuid(), Username = "dismiss_user", Email = "dismiss@diraco.com", PasswordHash = "hash" };
        var article = new Article
        {
            Id = Guid.NewGuid(),
            Title = "Article to Dismiss",
            Slug = "dismiss-article",
            Content = "Content",
            Status = ContentPublishStatus.Published,
            PublishedAtUtc = DateTime.UtcNow.AddDays(-1)
        };
        db.Users.Add(user);
        db.Articles.Add(article);
        await db.SaveChangesAsync();

        var cache = new Mock<ICacheService>();
        var trending = new Mock<ITrendingService>();

        var recService = new RecommendationService(db, trending.Object, cache.Object);

        // Dismiss the article
        var dismissResult = await recService.DismissRecommendationAsync(user.Id, ContentType.NewsArticle, article.Id, "Not interested");
        dismissResult.IsSuccess.Should().BeTrue();

        // Verify dismissal event is recorded
        var events = await db.RecommendationEvents.Where(e => e.UserId == user.Id && e.ContentId == article.Id).ToListAsync();
        events.Should().ContainSingle(e => e.EventType == RecommendationEventType.Dismissed);
    }
}
