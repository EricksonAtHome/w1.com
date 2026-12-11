using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using ArabicDiraco.Application.DTOs;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

public class Step8IntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private const string SeedPassword = "ArabicDiracoPlatform2025!";

    public Step8IntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<string> AuthenticateAsync(string email = "listener@diraco.com", string password = SeedPassword)
    {
        var res = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = await res.Content.ReadFromJsonAsync<AuthResponse>();
        auth.Should().NotBeNull();
        return auth!.AccessToken;
    }

    [Fact]
    public async Task StatusEndpoint_ShouldReturnOperationalStatus()
    {
        var res = await _client.GetAsync("/api/v1/status");
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        var status = await res.Content.ReadFromJsonAsync<ApiStatusDto>();
        status.Should().NotBeNull();
        status!.Status.Should().Be("operational");
        status.Services.Should().ContainKey("api");
        status.Services["api"].Should().Be("operational");
    }

    [Fact]
    public async Task DeveloperAccount_Lifecycle_ShouldSucceed()
    {
        var token = await AuthenticateAsync();
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/developers/me");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var res = await _client.SendAsync(req);
        // Either already seeded or can create
        if (res.StatusCode == HttpStatusCode.NotFound)
        {
            using var createReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/developers");
            createReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            createReq.Content = JsonContent.Create(new CreateDeveloperAccountRequest("Test Dev", "Acme", "https://example.com", "Testing API"));

            var createRes = await _client.SendAsync(createReq);
            createRes.StatusCode.Should().Be(HttpStatusCode.Created);
        }
        else
        {
            res.StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task DeveloperApplication_And_ApiKey_ServerToServer_ShouldSucceedWithHeaders()
    {
        var token = await AuthenticateAsync();

        // 1. Create Application
        using var appReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/developers/me/apps");
        appReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        appReq.Content = JsonContent.Create(new CreateDeveloperApplicationRequest(
            Name: "Integration Test App",
            Description: "App for automated testing",
            Website: "https://test.com",
            CallbackUrl: "https://test.com/cb",
            Environment: "Production",
            ClientType: "Confidential"
        ));

        var appRes = await _client.SendAsync(appReq);
        appRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var appCreated = await appRes.Content.ReadFromJsonAsync<CreatedApplicationResponse>();
        appCreated.Should().NotBeNull();
        var appId = appCreated!.Application.Id;

        // 2. Rotate Client Secret
        using var rotReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/developers/me/apps/{appId}/rotate-secret");
        rotReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var rotRes = await _client.SendAsync(rotReq);
        rotRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var rotData = await rotRes.Content.ReadFromJsonAsync<RotateClientSecretResponse>();
        rotData.Should().NotBeNull();
        rotData!.ClientSecret.Should().StartWith("arabicdiraco_sec_");

        // 3. Create API Key
        using var keyReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/developers/me/apps/{appId}/keys");
        keyReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        keyReq.Content = JsonContent.Create(new CreateApiKeyRequest(
            Name: "Backend Integration Key",
            Environment: "Production",
            Scopes: "news:read,podcasts:read",
            ExpiresAtUtc: DateTime.UtcNow.AddDays(30)
        ));

        var keyRes = await _client.SendAsync(keyReq);
        keyRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var keyCreated = await keyRes.Content.ReadFromJsonAsync<CreatedApiKeyResponse>();
        keyCreated.Should().NotBeNull();
        var plainKey = keyCreated!.PlainTextApiKey;
        plainKey.Should().StartWith("arabicdiraco_live_");

        // 4. Invoke API using X-API-Key
        using var apiReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/news");
        apiReq.Headers.Add("X-API-Key", plainKey);

        var apiRes = await _client.SendAsync(apiReq);
        apiRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Verify Rate Limit headers
        apiRes.Headers.Contains("X-RateLimit-Limit").Should().BeTrue();
        apiRes.Headers.Contains("X-RateLimit-Remaining").Should().BeTrue();
    }

    [Fact]
    public async Task OAuth_AuthorizationCode_PKCE_Flow_ShouldIssueAndRefreshToken()
    {
        var userToken = await AuthenticateAsync();

        // 1. Consent submission with PKCE
        var verifier = "random_test_pkce_code_verifier_1234567890_abcdefghij";
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(Encoding.ASCII.GetBytes(verifier));
        var challenge = Convert.ToBase64String(hash).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        using var consentReq = new HttpRequestMessage(HttpMethod.Post, "/oauth/authorize");
        consentReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", userToken);
        consentReq.Content = JsonContent.Create(new OAuthConsentRequest(
            ClientId: "arabicdiraco_app_acme_prod_client", // seeded client
            RedirectUri: "https://acme-media.example.com/oauth/callback",
            Scope: "news:read podcasts:read",
            State: "state_123",
            CodeChallenge: challenge,
            CodeChallengeMethod: "S256",
            Approved: true
        ));

        var consentRes = await _client.SendAsync(consentReq);
        consentRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var consent = await consentRes.Content.ReadFromJsonAsync<OAuthConsentResponse>();
        consent.Should().NotBeNull();
        consent!.Code.Should().NotBeNullOrWhiteSpace();

        // 2. Token Exchange with code_verifier
        var tokenExchangeParams = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = "arabicdiraco_app_acme_prod_client",
            ["code"] = consent.Code!,
            ["redirect_uri"] = "https://acme-media.example.com/oauth/callback",
            ["code_verifier"] = verifier
        };

        var tokenRes = await _client.PostAsync("/oauth/token", new FormUrlEncodedContent(tokenExchangeParams));
        tokenRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var tokens = await tokenRes.Content.ReadFromJsonAsync<OAuthTokenResponse>();
        tokens.Should().NotBeNull();
        tokens!.AccessToken.Should().NotBeNullOrWhiteSpace();
        tokens.RefreshToken.Should().NotBeNullOrWhiteSpace();

        // 3. Refresh Token Exchange
        var refreshParams = new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = tokens.RefreshToken!
        };

        var refreshRes = await _client.PostAsync("/oauth/token", new FormUrlEncodedContent(refreshParams));
        refreshRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var newTokens = await refreshRes.Content.ReadFromJsonAsync<OAuthTokenResponse>();
        newTokens.Should().NotBeNull();
        newTokens!.AccessToken.Should().NotBeNullOrWhiteSpace();

        // 4. Token Revocation
        var revokeParams = new Dictionary<string, string>
        {
            ["token"] = newTokens.RefreshToken!,
            ["token_type_hint"] = "refresh_token"
        };
        var revokeRes = await _client.PostAsync("/oauth/revoke", new FormUrlEncodedContent(revokeParams));
        revokeRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Webhook_Lifecycle_And_TestTrigger_ShouldSucceed()
    {
        var token = await AuthenticateAsync();

        // Get developer apps to obtain an ID
        using var appsReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/developers/me/apps");
        appsReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var appsRes = await _client.SendAsync(appsReq);
        var apps = await appsRes.Content.ReadFromJsonAsync<List<DeveloperApplicationDto>>();
        apps.Should().NotBeNull();
        apps!.Count.Should().BeGreaterThan(0);
        var appId = apps[0].Id;

        // 1. Create Webhook Endpoint
        using var createHook = new HttpRequestMessage(HttpMethod.Post, "/api/v1/developers/me/webhooks");
        createHook.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        createHook.Content = JsonContent.Create(new CreateWebhookEndpointRequest(
            ApplicationId: appId,
            Url: "https://example.com/my-test-webhook",
            Events: new List<string> { "article.published", "episode.published" }
        ));

        var hookRes = await _client.SendAsync(createHook);
        hookRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var hookCreated = await hookRes.Content.ReadFromJsonAsync<CreatedWebhookEndpointResponse>();
        hookCreated.Should().NotBeNull();
        hookCreated!.Secret.Should().StartWith("whsec_");
        var hookId = hookCreated.Endpoint.Id;

        // 2. Trigger Test Webhook
        using var testReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/developers/me/webhooks/{hookId}/test");
        testReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        testReq.Content = JsonContent.Create(new TestWebhookRequest("test.event"));

        var testRes = await _client.SendAsync(testReq);
        testRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var delivery = await testRes.Content.ReadFromJsonAsync<WebhookDeliveryDto>();
        delivery.Should().NotBeNull();
        delivery!.EventType.Should().Be("test.event");
        delivery.Status.Should().Be("PENDING");
    }

    [Fact]
    public async Task DeveloperUsage_And_Analytics_ShouldReturnSummary()
    {
        var token = await AuthenticateAsync();

        // 1. Usage summary
        using var usageReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/developers/me/usage");
        usageReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var usageRes = await _client.SendAsync(usageReq);
        usageRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var usage = await usageRes.Content.ReadFromJsonAsync<DeveloperUsageDto>();
        usage.Should().NotBeNull();
        usage!.RequestsLimit.Should().BeGreaterThan(0);

        // 2. Analytics
        using var analyticsReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/developers/me/analytics?period=7d");
        analyticsReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var analyticsRes = await _client.SendAsync(analyticsReq);
        analyticsRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var analytics = await analyticsRes.Content.ReadFromJsonAsync<DeveloperAnalyticsDto>();
        analytics.Should().NotBeNull();
        analytics!.QuotaLimit.Should().Be(100000);
    }

    [Fact]
    public async Task Sandbox_CreateTestUser_ShouldSucceed()
    {
        var testEmail = $"sandbox_user_{Guid.NewGuid():N}@test.diraco.internal";
        var res = await _client.PostAsJsonAsync("/api/v1/sandbox/test-users", new SandboxTestUserRequest(
            Email: testEmail,
            Password: "Password123!",
            DisplayName: "Sandbox Tester",
            Role: "User"
        ));

        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var user = await res.Content.ReadFromJsonAsync<SandboxTestUserResponse>();
        user.Should().NotBeNull();
        user!.Email.Should().Be(testEmail);
        user.Token.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Creators_Export_ShouldReturnPortfolioData()
    {
        // Authenticate as creator
        var token = await AuthenticateAsync("creator1@diraco.com");

        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/creators/me/export");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var res = await _client.SendAsync(req);
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        var export = await res.Content.ReadFromJsonAsync<CreatorExportDto>();
        export.Should().NotBeNull();
        export!.DisplayName.Should().NotBeNullOrWhiteSpace();
    }
}
