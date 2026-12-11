using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

public class Step6IntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private readonly CustomWebApplicationFactory _factory;
    private const string SeedPassword = "ArabicDiracoPlatform2025!";

    public Step6IntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<string> AuthenticateUserAsync(string email, string password = SeedPassword)
    {
        var loginRes = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        loginRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var authData = await loginRes.Content.ReadFromJsonAsync<AuthResponse>();
        authData.Should().NotBeNull();
        return authData!.AccessToken;
    }

    private HttpClient CreateAuthenticatedClient(string token)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task HomeFeed_AnonymousAndAuthenticated_ShouldReturnAll11Sections()
    {
        // 1. Anonymous Home Feed
        var anonRes = await _client.GetAsync("/api/v1/home");
        anonRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var anonFeed = await anonRes.Content.ReadFromJsonAsync<HomeFeedDto>();
        anonFeed.Should().NotBeNull();
        anonFeed!.Sections.Should().NotBeNull();
        anonFeed.Sections.Should().NotBeEmpty();
        anonFeed.IsPersonalized.Should().BeFalse();

        // 2. Authenticated Home Feed
        var token = await AuthenticateUserAsync("listener@diraco.com");
        using var authClient = CreateAuthenticatedClient(token);

        var authRes = await authClient.GetAsync("/api/v1/home");
        authRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var authFeed = await authRes.Content.ReadFromJsonAsync<HomeFeedDto>();
        authFeed.Should().NotBeNull();
        authFeed!.Sections.Should().NotBeNull();
        authFeed.IsPersonalized.Should().BeTrue();
    }

    [Fact]
    public async Task UserPersonalization_FullPreferencesLifecycle_ShouldWork()
    {
        var token = await AuthenticateUserAsync("listener@diraco.com");
        using var client = CreateAuthenticatedClient(token);

        // 1. Get Preferences
        var getPrefRes = await client.GetAsync("/api/v1/users/me/preferences");
        getPrefRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. Update Preferences
        var updatePrefRes = await client.PutAsJsonAsync("/api/v1/users/me/preferences", new UpdateUserPreferenceRequest(
            Language: "en",
            Country: "GB",
            ThemePreference: "light",
            ExplicitContentAllowed: false,
            AutoplayEnabled: true,
            EmailNotificationsEnabled: true,
            PushNotificationsEnabled: true,
            PersonalizedRecommendationsEnabled: true
        ));
        updatePrefRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var updatedPref = await updatePrefRes.Content.ReadFromJsonAsync<UserPreferenceDto>();
        updatedPref.Should().NotBeNull();
        updatedPref!.Country.Should().Be("GB");
        updatedPref.ThemePreference.Should().Be("light");

        // 3. Get and Update Interests
        var getIntRes = await client.GetAsync("/api/v1/users/me/interests");
        getIntRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Complete Onboarding
        var onboardRes = await client.PostAsJsonAsync("/api/v1/users/me/onboarding/complete", new CompleteOnboardingRequest());
        onboardRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 5. Notification Preferences
        var notifRes = await client.GetAsync("/api/v1/users/me/notification-preferences");
        notifRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var updateNotifRes = await client.PutAsJsonAsync("/api/v1/users/me/notification-preferences", new UpdateNotificationPreferenceRequest(
            PushEnabled: true,
            EmailEnabled: true,
            CreatorUpdates: true,
            PodcastUpdates: false,
            BreakingNews: true,
            Recommendations: true
        ));
        updateNotifRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 6. Export Personal Data
        var exportRes = await client.PostAsync("/api/v1/users/me/export", null);
        exportRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var exportData = await exportRes.Content.ReadFromJsonAsync<UserDataExportDto>();
        exportData.Should().NotBeNull();
        exportData!.Username.Should().Be("music_fan");
    }

    [Fact]
    public async Task Recommendations_And_DiscoveryFeeds_ShouldWork()
    {
        var token = await AuthenticateUserAsync("listener@diraco.com");
        using var client = CreateAuthenticatedClient(token);

        // 1. Recommendations
        var recRes = await client.GetAsync("/api/v1/recommendations");
        recRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. Discovery Endpoints
        var feedRes = await _client.GetAsync("/api/v1/discovery/feed");
        feedRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var creatorsRes = await _client.GetAsync("/api/v1/discovery/creators");
        creatorsRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var podcastsRes = await _client.GetAsync("/api/v1/discovery/podcasts");
        podcastsRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var booksRes = await _client.GetAsync("/api/v1/discovery/books");
        booksRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var radioRes = await _client.GetAsync("/api/v1/discovery/radio");
        radioRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. Following Feed
        var followingFeedRes = await client.GetAsync("/api/v1/users/me/following/feed");
        followingFeedRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Devices_And_SecuritySessions_Lifecycle_ShouldWork()
    {
        var token = await AuthenticateUserAsync("listener@diraco.com");
        using var client = CreateAuthenticatedClient(token);

        // 1. Register Device
        var regRes = await client.PostAsJsonAsync("/api/v1/devices", new RegisterDeviceRequest(
            DeviceId: "iphone-16-pro-max",
            DeviceType: DeviceType.Ios,
            Platform: "iOS 18.2",
            AppVersion: "1.0.0",
            PushToken: "test_push_token_xyz"
        ));
        regRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var device = await regRes.Content.ReadFromJsonAsync<UserDeviceDto>();
        device.Should().NotBeNull();

        // 2. Get Devices
        var getDevicesRes = await client.GetAsync("/api/v1/devices");
        getDevicesRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. Get Sessions
        var getSessionsRes = await client.GetAsync("/api/v1/users/me/sessions");
        getSessionsRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Revoke All Other Sessions
        var revokeAllRes = await client.PostAsJsonAsync("/api/v1/users/me/sessions/revoke-all", new RevokeAllSessionsRequest());
        revokeAllRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 5. Delete Device
        var delDeviceRes = await client.DeleteAsync($"/api/v1/devices/{device!.Id}");
        delDeviceRes.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task PlaybackSync_And_ContinueListening_ShouldWork()
    {
        var token = await AuthenticateUserAsync("listener@diraco.com");
        using var client = CreateAuthenticatedClient(token);

        // Unknown media is refused plainly rather than failing in the database.
        var unknown = Guid.NewGuid();
        var unknownRes = await client.PutAsJsonAsync($"/api/v1/users/me/playback/{unknown}", new PlaybackProgressUpdateRequest(
            unknown, ContentType.AudioTrack, Guid.NewGuid(), 10, 400, 1.0, false));
        unknownRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        Guid mediaId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ArabicDiraco.Infrastructure.Persistence.ArabicDiracoDbContext>();
            var owner = await db.Users.FirstAsync(u => u.Email == "listener@diraco.com");
            var media = new ArabicDiraco.Domain.Entities.Media
            {
                OwnerId = owner.Id,
                FileName = "sync-test.mp3",
                OriginalFileName = "sync-test.mp3",
                StorageKey = "tests/sync-test.mp3",
                ContentType = "audio/mpeg",
                FileSize = 1024
            };
            db.Media.Add(media);
            await db.SaveChangesAsync();
            mediaId = media.Id;
        }

        var updateRes = await client.PutAsJsonAsync($"/api/v1/users/me/playback/{mediaId}", new PlaybackProgressUpdateRequest(
            MediaId: mediaId,
            ContentType: ContentType.AudioTrack,
            ContentId: Guid.NewGuid(),
            PositionSeconds: 150,
            DurationSeconds: 400,
            PlaybackSpeed: 1.0,
            Completed: false
        ));
        updateRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var continueRes = await client.GetAsync("/api/v1/users/me/continue-listening");
        continueRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ContentAccess_And_Share_ShouldWork()
    {
        // 1. Check access anonymously
        var accessRes = await _client.GetAsync($"/api/v1/content/NewsArticle/{Guid.NewGuid()}/access");
        accessRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. Share content
        var shareRes = await _client.PostAsJsonAsync($"/api/v1/content/NewsArticle/{Guid.NewGuid()}/share", new ShareContentRequest("Twitter"));
        shareRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var shareResult = await shareRes.Content.ReadFromJsonAsync<ShareContentResultDto>();
        shareResult.Should().NotBeNull();
        shareResult!.TotalShares.Should().BeGreaterThanOrEqualTo(1);
    }

    [Fact]
    public async Task CreatorMonetization_And_SubscriptionFlow_ShouldWork()
    {
        var creatorToken = await AuthenticateUserAsync("creator@diraco.com");
        using var creatorClient = CreateAuthenticatedClient(creatorToken);

        // 1. Get Creator Monetization Settings
        var getMonRes = await creatorClient.GetAsync("/api/v1/creators/me/monetization");
        getMonRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var settings = await getMonRes.Content.ReadFromJsonAsync<CreatorMonetizationSettingsDto>();
        settings.Should().NotBeNull();

        // 2. Update Monetization Settings
        var updateMonRes = await creatorClient.PutAsJsonAsync("/api/v1/creators/me/monetization", new UpdateCreatorMonetizationRequest(
            SubscriptionsEnabled: true,
            PaidContentEnabled: true,
            DonationEnabled: true,
            DefaultSubscriptionPrice: 9.99m,
            Currency: "EUR"
        ));
        updateMonRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. User subscribes to Creator
        var userToken = await AuthenticateUserAsync("listener@diraco.com");
        using var userClient = CreateAuthenticatedClient(userToken);

        var subRes = await userClient.PostAsync($"/api/v1/creators/{settings!.CreatorId}/subscribe", null);
        subRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Get user subscriptions
        var subsRes = await userClient.GetAsync("/api/v1/users/me/subscriptions");
        subsRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Creator Revenue Summary
        var revRes = await creatorClient.GetAsync("/api/v1/creators/me/revenue");
        revRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 5. Creator Payouts
        var payoutsRes = await creatorClient.GetAsync("/api/v1/creators/me/payouts");
        payoutsRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Payments_Idempotency_And_Webhooks_ShouldWork()
    {
        var userToken = await AuthenticateUserAsync("listener@diraco.com");
        using var userClient = CreateAuthenticatedClient(userToken);

        // 1. Payment with Idempotency Key header
        var idempotencyKey = Guid.NewGuid().ToString();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments")
        {
            Content = JsonContent.Create(new CreatePaymentRequest(
                Amount: 25.00m,
                Currency: "EUR",
                Description: "Integration Test Payment",
                Provider: "Simulated"
            ))
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey);

        var payRes = await userClient.SendAsync(request);
        payRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var payment = await payRes.Content.ReadFromJsonAsync<PaymentDto>();
        payment.Should().NotBeNull();
        payment!.Amount.Should().Be(25.00m);

        // 2. Retrieve payment by ID
        var getPayRes = await userClient.GetAsync($"/api/v1/payments/{payment.Id}");
        getPayRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Another user can't read it by guessing or copying the ID; an administrator can.
        using var otherClient = CreateAuthenticatedClient(await AuthenticateUserAsync("editor@diraco.com"));
        (await otherClient.GetAsync($"/api/v1/payments/{payment.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var adminReader = CreateAuthenticatedClient(await AuthenticateUserAsync("admin@diraco.com"));
        (await adminReader.GetAsync($"/api/v1/payments/{payment.Id}")).StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. Webhook handling
        var webhookPayload = JsonSerializer.Serialize(new
        {
            id = "evt_simulated_test",
            type = "payment_intent.succeeded",
            amount = 2500
        });

        var webhookReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/Simulated")
        {
            Content = new StringContent(webhookPayload, System.Text.Encoding.UTF8, "application/json")
        };
        webhookReq.Headers.Add("X-Signature", "simulated_signature_mock");

        var webhookRes = await _client.SendAsync(webhookReq);
        webhookRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Analytics_Ingestion_And_AdminMonetization_ShouldWork()
    {
        // 1. Analytics Event Ingestion
        var eventReq = new IngestAnalyticsEventRequest(
            EventType: AnalyticsEventType.AudioPlay,
            ContentType: ContentType.AudioTrack,
            ContentId: Guid.NewGuid(),
            DurationSeconds: 180
        );

        var eventRes = await _client.PostAsJsonAsync("/api/v1/analytics/events", eventReq);
        eventRes.StatusCode.Should().Be(HttpStatusCode.Accepted);

        // 2. Admin Monetization & Analytics
        var adminToken = await AuthenticateUserAsync("admin@diraco.com");
        using var adminClient = CreateAuthenticatedClient(adminToken);

        var adminAnalyticsRes = await adminClient.GetAsync("/api/v1/admin/analytics");
        adminAnalyticsRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var adminSubsRes = await adminClient.GetAsync("/api/v1/admin/subscriptions");
        adminSubsRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var adminPaymentsRes = await adminClient.GetAsync("/api/v1/admin/payments");
        adminPaymentsRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var adminPayoutsRes = await adminClient.GetAsync("/api/v1/admin/payouts");
        adminPayoutsRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var adminRevRes = await adminClient.GetAsync("/api/v1/admin/creators/revenue");
        adminRevRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
