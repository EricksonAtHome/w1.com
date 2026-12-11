using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using ArabicDiraco.Application.DTOs;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

public class Step7SecurityIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private const string SeedPassword = "ArabicDiracoPlatform2025!";

    public Step7SecurityIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<string> AuthenticateAsync(string email, string password = SeedPassword)
    {
        var res = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = await res.Content.ReadFromJsonAsync<AuthResponse>();
        auth.Should().NotBeNull();
        return auth!.AccessToken;
    }

    [Fact]
    public async Task HealthChecks_LiveAndReady_ShouldReturn200()
    {
        var liveRes = await _client.GetAsync("/health/live");
        liveRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var readyRes = await _client.GetAsync("/health/ready");
        readyRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var healthRes = await _client.GetAsync("/health");
        healthRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task CorrelationId_ShouldGenerateAndPropagateXRequestId()
    {
        // 1. Without incoming header -> generates one
        var res1 = await _client.GetAsync("/health");
        res1.Headers.Contains("X-Request-ID").Should().BeTrue();
        var generatedId = res1.Headers.GetValues("X-Request-ID").First();
        generatedId.Should().NotBeNullOrWhiteSpace();

        // 2. With incoming header -> echoes client header
        var clientReqId = "client-trace-id-abc-12345";
        using var req = new HttpRequestMessage(HttpMethod.Get, "/health");
        req.Headers.Add("X-Request-ID", clientReqId);

        var res2 = await _client.SendAsync(req);
        res2.Headers.Contains("X-Request-ID").Should().BeTrue();
        res2.Headers.GetValues("X-Request-ID").First().Should().Be(clientReqId);
    }

    [Fact]
    public async Task SecurityHeaders_ShouldBePresentOnResponses()
    {
        var res = await _client.GetAsync("/health");
        res.Headers.Contains("X-Content-Type-Options").Should().BeTrue();
        res.Headers.GetValues("X-Content-Type-Options").First().Should().Be("nosniff");

        res.Headers.Contains("X-Frame-Options").Should().BeTrue();
        res.Headers.GetValues("X-Frame-Options").First().Should().Be("DENY");
    }

    [Fact]
    public async Task AdminJobs_NonAdmin_ShouldReturnForbidden()
    {
        var subscriberToken = await AuthenticateAsync("listener@diraco.com");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/jobs/dead-letter");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", subscriberToken);

        var res = await _client.SendAsync(req);
        res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AdminJobs_Admin_ShouldReturnOk()
    {
        var adminToken = await AuthenticateAsync("admin@diraco.com");
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/jobs/dead-letter");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var res = await _client.SendAsync(req);
        res.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SessionRevocation_RevokeAllSecuritySessions_ShouldSucceed()
    {
        var token = await AuthenticateAsync("creator@diraco.com");
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/users/me/security/revoke-all");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var res = await _client.SendAsync(req);
        res.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Search_BoundedQuery_ShouldReturn200()
    {
        var longQuery = new string('a', 500); // Exceeds 200 chars
        var res = await _client.GetAsync($"/api/v1/search?q={longQuery}&pageSize=500");
        res.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
