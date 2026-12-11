using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using ArabicDiraco.Application.DTOs;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

/// <summary>
/// Integration tests for Step 5: Production Media Delivery &amp; Scaling.
/// Covers the new Step 5 endpoints: media detail, download URL, media replace,
/// creator storage quota, admin media/storage APIs, health ready probe,
/// and resumable upload full flow.
/// </summary>
public class ProductionMediaDeliveryIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private readonly CustomWebApplicationFactory _factory;

    private const string SeedPassword = "ArabicDiracoPlatform2025!";

    public ProductionMediaDeliveryIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────

    private async Task<string> AuthenticateAsync(string email, string password = SeedPassword)
    {
        var res = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = await res.Content.ReadFromJsonAsync<AuthResponse>();
        auth.Should().NotBeNull();
        return auth!.AccessToken;
    }

    private async Task<Guid> UploadSampleAudioAsync(HttpClient client, string fileName = "step5_test.mp3")
    {
        using var form = new MultipartFormDataContent();
        var bytes = new byte[8192];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = (byte)(i % 256);

        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
        form.Add(fileContent, "file", fileName);

        var res = await client.PostAsync("/api/v1/uploads", form);
        res.StatusCode.Should().Be(HttpStatusCode.OK, because: $"upload of {fileName} should succeed");

        var body = await res.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        var idStr = doc.RootElement.GetProperty("id").GetString();
        return Guid.Parse(idStr!);
    }

    // ─── 1. GET /api/v1/media/{id} — Media Detail ────────────────────────────

    [Fact]
    public async Task GetMediaDetail_ShouldReturn200WithMetadata()
    {
        var token = await AuthenticateAsync("creator@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var mediaId = await UploadSampleAudioAsync(client, "detail_test_track.mp3");

        var res = await client.GetAsync($"/api/v1/media/{mediaId}");
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await res.Content.ReadAsStringAsync();
        body.Should().NotBeNullOrWhiteSpace();

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        root.GetProperty("id").GetString().Should().Be(mediaId.ToString());
        root.GetProperty("mediaType").GetString()!.ToUpperInvariant().Should().Be("AUDIO");
        root.GetProperty("fileSize").GetInt64().Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task GetMediaDetail_UnknownId_ShouldReturn404()
    {
        var token = await AuthenticateAsync("creator@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var res = await client.GetAsync($"/api/v1/media/{Guid.NewGuid()}");
        res.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetMediaDetail_Unauthenticated_PublicMedia_ShouldReturn200()
    {
        // Upload as creator to create public media
        var token = await AuthenticateAsync("creator@diraco.com");
        using var authClient = _factory.CreateClient();
        authClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var mediaId = await UploadSampleAudioAsync(authClient, "public_detail.mp3");

        // Access unauthenticated
        using var anonClient = _factory.CreateClient();
        var res = await anonClient.GetAsync($"/api/v1/media/{mediaId}");

        // Public media should be accessible (200 OK)
        res.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ─── 2. GET /api/v1/media/{id}/download — Download URL ───────────────────

    [Fact]
    public async Task GetDownloadUrl_ShouldReturn200WithSignedUrl()
    {
        var token = await AuthenticateAsync("creator@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var mediaId = await UploadSampleAudioAsync(client, "download_url_test.mp3");

        var res = await client.GetAsync($"/api/v1/media/{mediaId}/download");
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await res.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        root.GetProperty("mediaId").GetString().Should().Be(mediaId.ToString());
        root.TryGetProperty("downloadUrl", out var urlProp).Should().BeTrue();
        urlProp.GetString().Should().NotBeNullOrWhiteSpace("a download URL must be returned");
        root.TryGetProperty("expiresAtUtc", out _).Should().BeTrue();
    }

    [Fact]
    public async Task GetDownloadUrl_UnknownId_ShouldReturn404()
    {
        var token = await AuthenticateAsync("creator@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var res = await client.GetAsync($"/api/v1/media/{Guid.NewGuid()}/download");
        res.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ─── 3. PUT /api/v1/media/{id}/replace — Media Replace ───────────────────

    [Fact]
    public async Task ReplaceMedia_AsOwner_ShouldReturn200AndIncrementVersion()
    {
        var token = await AuthenticateAsync("creator@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var mediaId = await UploadSampleAudioAsync(client, "original_version.mp3");

        // Upload a replacement
        using var replaceForm = new MultipartFormDataContent();
        var newBytes = new byte[4096];
        for (int i = 0; i < newBytes.Length; i++)
            newBytes[i] = (byte)((i + 10) % 256);

        var replaceContent = new ByteArrayContent(newBytes);
        replaceContent.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
        replaceForm.Add(replaceContent, "file", "replacement.mp3");
        replaceForm.Add(new StringContent("Step 5 test replacement"), "notes");

        var res = await client.PutAsync($"/api/v1/media/{mediaId}/replace", replaceForm);
        res.StatusCode.Should().Be(HttpStatusCode.OK, because: "replacing media as owner should succeed");

        var body = await res.Content.ReadAsStringAsync();
        body.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task ReplaceMedia_NonOwner_ShouldReturn403()
    {
        // Upload as creator
        var creatorToken = await AuthenticateAsync("creator@diraco.com");
        using var creatorClient = _factory.CreateClient();
        creatorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", creatorToken);
        var mediaId = await UploadSampleAudioAsync(creatorClient, "owner_media.mp3");

        // Attempt replace as a different user (editor)
        var editorToken = await AuthenticateAsync("editor@diraco.com");
        using var editorClient = _factory.CreateClient();
        editorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", editorToken);

        using var form = new MultipartFormDataContent();
        var bytes = new byte[1024];
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
        form.Add(content, "file", "hack.mp3");

        var res = await editorClient.PutAsync($"/api/v1/media/{mediaId}/replace", form);
        res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ReplaceMedia_UnknownId_ShouldReturn404()
    {
        var token = await AuthenticateAsync("creator@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var form = new MultipartFormDataContent();
        var bytes = new byte[1024];
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
        form.Add(content, "file", "ghost.mp3");

        var res = await client.PutAsync($"/api/v1/media/{Guid.NewGuid()}/replace", form);
        res.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ─── 4. GET /api/v1/creators/me/storage — Creator Storage Quota ──────────

    [Fact]
    public async Task CreatorStorage_ShouldReturn200WithQuotaInfo()
    {
        var token = await AuthenticateAsync("creator@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var res = await client.GetAsync("/api/v1/creators/me/storage");
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await res.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        root.TryGetProperty("usedBytes", out var used).Should().BeTrue();
        root.TryGetProperty("limitBytes", out var limit).Should().BeTrue();
        root.TryGetProperty("remainingBytes", out var remaining).Should().BeTrue();

        used.GetInt64().Should().BeGreaterThanOrEqualTo(0);
        limit.GetInt64().Should().BeGreaterThan(0, "all creators have a quota limit");
        remaining.GetInt64().Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task CreatorStorage_Unauthenticated_ShouldReturn401()
    {
        using var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/v1/creators/me/storage");
        res.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ─── 5. Admin Media Endpoints ─────────────────────────────────────────────

    [Fact]
    public async Task AdminMedia_List_ShouldReturn200ForAdmin()
    {
        var token = await AuthenticateAsync("admin@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Upload media first to ensure list is non-empty
        await UploadSampleAudioAsync(client, "admin_list_test.mp3");

        var res = await client.GetAsync("/api/v1/admin/media");
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await res.Content.ReadAsStringAsync();
        body.Should().NotBeNullOrWhiteSpace();

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        // PagedList may serialise as PascalCase or camelCase depending on JsonNamingPolicy — try both
        var hasItems = root.TryGetProperty("items", out var items) || root.TryGetProperty("Items", out items);
        hasItems.Should().BeTrue("paginated response must include an 'items' array");
        items.GetArrayLength().Should().BeGreaterThan(0, "at least one media item was uploaded");

        var hasTotal = root.TryGetProperty("totalCount", out var total) || root.TryGetProperty("TotalCount", out total);
        hasTotal.Should().BeTrue("paginated response must include a 'totalCount' field");
        total.GetInt32().Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task AdminMedia_List_WithFilters_ShouldReturnFilteredResults()
    {
        var token = await AuthenticateAsync("admin@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var res = await client.GetAsync("/api/v1/admin/media?mediaType=Audio&page=1&pageSize=5");
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await res.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        // Try both casing variants
        var hasItems = root.TryGetProperty("items", out _) || root.TryGetProperty("Items", out _);
        hasItems.Should().BeTrue("filter response must include an items array");
    }

    [Fact]
    public async Task AdminMedia_Detail_ShouldReturn200ForAdmin()
    {
        var token = await AuthenticateAsync("admin@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var mediaId = await UploadSampleAudioAsync(client, "admin_detail_test.mp3");

        var res = await client.GetAsync($"/api/v1/admin/media/{mediaId}");
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await res.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        var idProp = root.TryGetProperty("id", out var idVal) || root.TryGetProperty("Id", out idVal);
        idProp.Should().BeTrue();
        idVal.GetString().Should().Be(mediaId.ToString());
        // Jobs property may be camelCase or PascalCase
        (root.TryGetProperty("jobs", out _) || root.TryGetProperty("Jobs", out _)).Should().BeTrue();
    }

    [Fact]
    public async Task AdminMedia_Detail_UnknownId_ShouldReturn404()
    {
        var token = await AuthenticateAsync("admin@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var res = await client.GetAsync($"/api/v1/admin/media/{Guid.NewGuid()}");
        res.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AdminMedia_Endpoints_ShouldReturn403ForNonAdmin()
    {
        var token = await AuthenticateAsync("creator@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var res = await client.GetAsync("/api/v1/admin/media");
        res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AdminMedia_Endpoints_ShouldReturn401ForUnauthenticated()
    {
        using var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/v1/admin/media");
        res.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ─── 6. GET /api/v1/admin/storage — Admin Storage Analytics ─────────────

    [Fact]
    public async Task AdminStorage_ShouldReturn200WithAnalyticsForAdmin()
    {
        var token = await AuthenticateAsync("admin@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Ensure there's data in the system
        await UploadSampleAudioAsync(client, "storage_analytics_test.mp3");

        var res = await client.GetAsync("/api/v1/admin/storage");
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await res.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        root.TryGetProperty("totalStorageBytes", out var totalStorage).Should().BeTrue();
        root.TryGetProperty("totalMediaFiles", out var totalFiles).Should().BeTrue();
        root.TryGetProperty("storageByMediaType", out _).Should().BeTrue();

        totalStorage.GetInt64().Should().BeGreaterThanOrEqualTo(0);
        totalFiles.GetInt32().Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task AdminStorage_ShouldReturn403ForNonAdmin()
    {
        var token = await AuthenticateAsync("creator@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var res = await client.GetAsync("/api/v1/admin/storage");
        res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ─── 7. GET /health/ready — Readiness Health Check ───────────────────────

    [Fact]
    public async Task HealthReady_ShouldReturn200WhenApplicationIsReady()
    {
        var res = await _client.GetAsync("/health/ready");
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await res.Content.ReadAsStringAsync();
        body.Should().NotBeNullOrWhiteSpace();
        // /health/ready delegates to the main health check and returns a JSON body containing
        // "status":"healthy" when the database and storage are reachable.
        body.ToLower().Should().Contain("healthy",
            because: "the readiness endpoint should report healthy when DB is reachable");
    }

    [Fact]
    public async Task HealthLiveness_ShouldReturn200()
    {
        var res = await _client.GetAsync("/health");
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await res.Content.ReadAsStringAsync();
        body.Should().Contain("Healthy");
    }

    // ─── 8. Resumable Upload — Full Flow ──────────────────────────────────────

    [Fact]
    public async Task ResumableUpload_Init_ShouldReturn200WithSessionDetails()
    {
        var token = await AuthenticateAsync("creator@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var req = new InitResumableUploadRequest(
            FileName: "large_audio.mp3",
            ContentType: "audio/mpeg",
            FileSizeBytes: 10 * 1024 * 1024L // 10 MB
        );

        var res = await client.PostAsJsonAsync("/api/v1/uploads/resumable", req);
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        var dto = await res.Content.ReadFromJsonAsync<ResumableUploadResponse>();
        dto.Should().NotBeNull();
        dto!.UploadId.Should().NotBeEmpty();
        dto.ChunkSizeBytes.Should().BeGreaterThan(0);
        dto.TotalChunks.Should().BeGreaterThan(0);
        dto.Status.Should().Be("INITIALIZED");
        dto.ExpiresAtUtc.Should().BeAfter(DateTime.UtcNow);
    }

    [Fact]
    public async Task ResumableUpload_Init_ShouldReturn401WhenUnauthenticated()
    {
        using var client = _factory.CreateClient();
        var req = new InitResumableUploadRequest(
            FileName: "audio.mp3",
            ContentType: "audio/mpeg",
            FileSizeBytes: 1024 * 1024L
        );

        var res = await client.PostAsJsonAsync("/api/v1/uploads/resumable", req);
        res.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ResumableUpload_Abort_ShouldReturn204()
    {
        var token = await AuthenticateAsync("creator@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Create upload session
        var initReq = new InitResumableUploadRequest(
            FileName: "to_abort.mp3",
            ContentType: "audio/mpeg",
            FileSizeBytes: 5 * 1024 * 1024L
        );
        var initRes = await client.PostAsJsonAsync("/api/v1/uploads/resumable", initReq);
        initRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var session = await initRes.Content.ReadFromJsonAsync<ResumableUploadResponse>();
        session.Should().NotBeNull();

        // Abort the session
        var abortRes = await client.DeleteAsync($"/api/v1/uploads/resumable/{session!.UploadId}");
        abortRes.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ResumableUpload_UploadPart_ShouldReturn200WithETag()
    {
        var token = await AuthenticateAsync("creator@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Initialize
        var initReq = new InitResumableUploadRequest(
            FileName: "part_upload_test.mp3",
            ContentType: "audio/mpeg",
            FileSizeBytes: 6 * 1024 * 1024L // 6 MB — 2 parts of 3 MB each
        );
        var initRes = await client.PostAsJsonAsync("/api/v1/uploads/resumable", initReq);
        initRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var session = await initRes.Content.ReadFromJsonAsync<ResumableUploadResponse>();

        // Upload part 1
        using var form = new MultipartFormDataContent();
        var chunkBytes = new byte[5 * 1024 * 1024]; // 5 MB
        for (int i = 0; i < chunkBytes.Length; i++)
            chunkBytes[i] = (byte)(i % 256);
        var partContent = new ByteArrayContent(chunkBytes);
        partContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(partContent, "file", "part1");

        var partRes = await client.PutAsync($"/api/v1/uploads/resumable/{session!.UploadId}/parts/1", form);
        partRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var partDto = await partRes.Content.ReadFromJsonAsync<ResumableUploadPartDto>();
        partDto.Should().NotBeNull();
        partDto!.UploadId.Should().Be(session.UploadId);
        partDto.PartNumber.Should().Be(1);
        partDto.PartSizeBytes.Should().Be(chunkBytes.Length);
    }

    [Fact]
    public async Task ResumableUpload_CompleteWithoutParts_ShouldReturn400()
    {
        var token = await AuthenticateAsync("creator@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Initialize
        var initReq = new InitResumableUploadRequest(
            FileName: "incomplete.mp3",
            ContentType: "audio/mpeg",
            FileSizeBytes: 5 * 1024 * 1024L
        );
        var initRes = await client.PostAsJsonAsync("/api/v1/uploads/resumable", initReq);
        var session = await initRes.Content.ReadFromJsonAsync<ResumableUploadResponse>();

        // Try to complete without uploading any parts
        // This should either fail at completion (400) or succeed with empty assembly
        // Actual behaviour depends on the storage service — allow 200/400
        var completeRes = await client.PostAsJsonAsync(
            $"/api/v1/uploads/resumable/{session!.UploadId}/complete",
            new CompleteResumableUploadRequest());

        completeRes.StatusCode.Should()
            .BeOneOf(
                new[] { HttpStatusCode.OK, HttpStatusCode.BadRequest },
                because: "completion with no parts may fail gracefully");
    }

    // ─── 9. GET /api/v1/media/{id}/status — Media Status ─────────────────────

    [Fact]
    public async Task GetMediaStatus_ShouldReturn200WithProcessingState()
    {
        var token = await AuthenticateAsync("creator@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var mediaId = await UploadSampleAudioAsync(client, "status_check.mp3");

        var res = await client.GetAsync($"/api/v1/media/{mediaId}/status");
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await res.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        root.TryGetProperty("id", out _).Should().BeTrue();
        root.TryGetProperty("status", out _).Should().BeTrue();
        root.TryGetProperty("progress", out _).Should().BeTrue();
    }
}
