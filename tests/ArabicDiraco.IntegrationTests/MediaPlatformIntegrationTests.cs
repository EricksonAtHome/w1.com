using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

public class MediaPlatformIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private readonly CustomWebApplicationFactory _factory;
    private const string SeedPassword = "ArabicDiracoPlatform2025!";

    public MediaPlatformIntegrationTests(CustomWebApplicationFactory factory)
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

    private async Task<MediaUploadResponse> UploadAudioAsync(HttpClient client, string fileName = "sample_test_track.mp3")
    {
        using var form = new MultipartFormDataContent();
        var fakeAudioBytes = new byte[8192];
        for (int i = 0; i < fakeAudioBytes.Length; i++)
            fakeAudioBytes[i] = (byte)(i % 256);

        var fileContent = new ByteArrayContent(fakeAudioBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
        form.Add(fileContent, "file", fileName);

        var uploadRes = await client.PostAsync("/api/v1/uploads", form);
        uploadRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var response = await uploadRes.Content.ReadFromJsonAsync<MediaUploadResponse>();
        response.Should().NotBeNull();
        return response!;
    }

    /// <summary>
    /// The media worker runs in the test host and may claim a freshly uploaded file at any moment, then set it
    /// to Processing, Ready or Failed. Wait until the worker has no hold on the file's jobs (cancelling the ones it
    /// has not claimed yet), then mark the file ready, so the test's own status is not overwritten afterwards.
    /// </summary>
    private async Task SettleMediaAsReadyAsync(Guid mediaId, double? durationSeconds = null)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            var jobs = db.MediaProcessingJobs.Where(j => j.MediaId == mediaId).ToList();
            if (jobs.Any(j => j.Status == JobStatus.PROCESSING))
            {
                DateTime.UtcNow.Should().BeBefore(deadline, "the media worker should finish a job within a minute");
                await Task.Delay(200);
                continue;
            }

            foreach (var job in jobs.Where(j => j.Status is JobStatus.QUEUED or JobStatus.RETRYABLE))
                job.Status = JobStatus.CANCELLED;

            var media = await db.Media.FindAsync(mediaId);
            media.Should().NotBeNull();
            media!.Status = MediaStatus.Ready;
            if (durationSeconds.HasValue)
                media.Duration = durationSeconds.Value;
            await db.SaveChangesAsync();

            // The worker may have claimed a job between the read and the save: check once more.
            await Task.Delay(300);
            using var checkScope = _factory.Services.CreateScope();
            var checkDb = checkScope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            var stillHeld = checkDb.MediaProcessingJobs.Any(j => j.MediaId == mediaId && (j.Status == JobStatus.PROCESSING || j.Status == JobStatus.QUEUED || j.Status == JobStatus.RETRYABLE));
            var ready = (await checkDb.Media.FindAsync(mediaId))!.Status == MediaStatus.Ready;
            if (!stillHeld && ready)
                return;
        }
    }

    [Fact]
    public async Task Upload_Validation_ShouldRejectUnauthenticatedOrInvalidFiles()
    {
        using var unauthClient = _factory.CreateClient();

        // 1. Unauthenticated request
        using var form1 = new MultipartFormDataContent();
        form1.Add(new ByteArrayContent(new byte[100]), "file", "test.mp3");
        var unauthRes = await unauthClient.PostAsync("/api/v1/uploads", form1);
        unauthRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 2. Disallowed extension
        var token = await AuthenticateUserAsync("creator@diraco.com");
        using var authClient = _factory.CreateClient();
        authClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var form2 = new MultipartFormDataContent();
        form2.Add(new ByteArrayContent(new byte[100]), "file", "malicious_script.exe");
        var exeRes = await authClient.PostAsync("/api/v1/uploads", form2);
        exeRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 3. Empty file
        using var form3 = new MultipartFormDataContent();
        form3.Add(new ByteArrayContent(Array.Empty<byte>()), "file", "empty.mp3");
        var emptyRes = await authClient.PostAsync("/api/v1/uploads", form3);
        emptyRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Upload_And_CheckStatus_ShouldCreateMediaAndTrackProcessing()
    {
        var token = await AuthenticateUserAsync("creator@diraco.com");
        using var authClient = _factory.CreateClient();
        authClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var uploadResult = await UploadAudioAsync(authClient, "morning_signal.mp3");
        uploadResult.Id.Should().NotBeEmpty();
        uploadResult.MediaType.Should().Be("AUDIO");

        // Query status endpoint
        var statusRes = await authClient.GetAsync($"/api/v1/uploads/{uploadResult.Id}");
        statusRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var statusDto = await statusRes.Content.ReadFromJsonAsync<MediaStatusDto>();
        statusDto.Should().NotBeNull();
        statusDto!.Id.Should().Be(uploadResult.Id);
        statusDto.MediaType.Should().Be("AUDIO");
        statusDto.FileSize.Should().Be(8192);
    }

    [Fact]
    public async Task StreamMedia_WithRangeHeader_ShouldReturn206PartialContent()
    {
        var token = await AuthenticateUserAsync("creator@diraco.com");
        using var authClient = _factory.CreateClient();
        authClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var uploadResult = await UploadAudioAsync(authClient, "range_test_audio.mp3");

        // Request partial range: bytes 0-100
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/media/{uploadResult.Id}/stream");
        request.Headers.Range = new RangeHeaderValue(0, 100);

        var response = await authClient.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        response.Content.Headers.ContentRange.Should().NotBeNull();
        response.Content.Headers.ContentRange!.From.Should().Be(0);
        response.Content.Headers.ContentRange!.To.Should().Be(100);

        var bytes = await response.Content.ReadAsByteArrayAsync();
        bytes.Length.Should().Be(101);
    }

    [Fact]
    public async Task PrivateMedia_ShouldPreventUnauthorizedStreaming()
    {
        var creatorToken = await AuthenticateUserAsync("creator@diraco.com");
        using var creatorClient = _factory.CreateClient();
        creatorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", creatorToken);

        var upload = await UploadAudioAsync(creatorClient, "exclusive_confidential.mp3");

        // Update media to Private in database
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            var media = await db.Media.FindAsync(upload.Id);
            if (media != null)
            {
                media.Visibility = Visibility.Private;
                await db.SaveChangesAsync();
            }
        }

        // Another user (editor) attempts to stream private media
        var otherToken = await AuthenticateUserAsync("editor@diraco.com");
        using var otherClient = _factory.CreateClient();
        otherClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", otherToken);

        var unauthStreamRes = await otherClient.GetAsync($"/api/v1/media/{upload.Id}/stream");
        unauthStreamRes.StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.NotFound, HttpStatusCode.Forbidden);

        // Owner streams successfully
        var ownerStreamRes = await creatorClient.GetAsync($"/api/v1/media/{upload.Id}/stream");
        ownerStreamRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DeleteMedia_ShouldEnforceOwnershipAndCleanUp()
    {
        var creatorToken = await AuthenticateUserAsync("creator@diraco.com");
        using var creatorClient = _factory.CreateClient();
        creatorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", creatorToken);

        var upload = await UploadAudioAsync(creatorClient, "to_be_deleted.mp3");

        // Non-owner attempts delete
        var otherToken = await AuthenticateUserAsync("editor@diraco.com");
        using var otherClient = _factory.CreateClient();
        otherClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", otherToken);

        var forbiddenDelete = await otherClient.DeleteAsync($"/api/v1/media/{upload.Id}");
        forbiddenDelete.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Owner deletes
        var ownerDelete = await creatorClient.DeleteAsync($"/api/v1/media/{upload.Id}");
        ownerDelete.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Subsequent stream attempt returns 404
        var afterStream = await creatorClient.GetAsync($"/api/v1/media/{upload.Id}/stream");
        afterStream.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PlayTracking_And_CreatorAnalytics_ShouldRecordAndReportMilestones()
    {
        var creatorToken = await AuthenticateUserAsync("creator@diraco.com");
        using var creatorClient = _factory.CreateClient();
        creatorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", creatorToken);

        var upload = await UploadAudioAsync(creatorClient, "track_for_analytics.mp3");

        // Record playback milestone
        var playRequest = new RecordPlayRequest(
            DurationPlayed: 120.5,
            Completed: true,
            PlaybackMilestone: "Completed",
            SessionId: "session_xyz_123"
        );

        var playRes = await creatorClient.PostAsJsonAsync($"/api/v1/media/{upload.Id}/play", playRequest);
        playRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Check creator listener analytics
        var analyticsRes = await creatorClient.GetAsync("/api/v1/creators/me/analytics");
        analyticsRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await analyticsRes.Content.ReadAsStringAsync();
        body.Should().Contain("totalPlays");
        body.Should().Contain("uniqueListeners");
        body.Should().Contain("completionRate");
        body.Should().Contain("totalListeningHours");
    }

    [Fact]
    public async Task CreatorMediaLibrary_ShouldReturnPaginatedMedia()
    {
        var creatorToken = await AuthenticateUserAsync("creator@diraco.com");
        using var creatorClient = _factory.CreateClient();
        creatorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", creatorToken);

        await UploadAudioAsync(creatorClient, "library_track_1.mp3");

        var libRes = await creatorClient.GetAsync("/api/v1/creators/me/media?page=1&pageSize=10");
        libRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await libRes.Content.ReadAsStringAsync();
        body.Should().Contain("items");
        body.Should().Contain("totalCount");
    }

    [Fact]
    public async Task EpisodeAudioEndpoint_ShouldSupportRangeRequests()
    {
        var creatorToken = await AuthenticateUserAsync("creator@diraco.com");
        using var creatorClient = _factory.CreateClient();
        creatorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", creatorToken);

        // Upload audio and mark it ready once the background worker has let go of it
        var upload = await UploadAudioAsync(creatorClient, "podcast_ep_audio.mp3");
        await SettleMediaAsReadyAsync(upload.Id, durationSeconds: 180.0);

        // Create podcast
        var unique = Guid.NewGuid().ToString("N")[..6];
        var podReq = new CreatePodcastRequest(
            Title: $"Tech Insights {unique}",
            Description: "A podcast about deep tech",
            Category: "Technology"
        );
        var podRes = await creatorClient.PostAsJsonAsync("/api/v1/podcasts", podReq);
        podRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var podDto = await podRes.Content.ReadFromJsonAsync<PodcastDto>();

        // Create episode with AudioMediaId
        var epReq = new CreateEpisodeRequest(
            Title: $"Episode 1: AI Future {unique}",
            Description: "Discussion on future models",
            AudioMediaId: upload.Id,
            Status: ContentPublishStatus.Published
        );
        var epRes = await creatorClient.PostAsJsonAsync($"/api/v1/podcasts/{podDto!.Id}/episodes", epReq);
        epRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var epDto = await epRes.Content.ReadFromJsonAsync<PodcastEpisodeDto>();

        // Stream episode audio: GET /api/v1/episodes/{id}/audio with Range
        using var rangeReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/episodes/{epDto!.Id}/audio");
        rangeReq.Headers.Range = new RangeHeaderValue(0, 50);

        var streamRes = await creatorClient.SendAsync(rangeReq);
        streamRes.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        streamRes.Content.Headers.ContentRange.Should().NotBeNull();
        streamRes.Content.Headers.ContentRange!.From.Should().Be(0);
        streamRes.Content.Headers.ContentRange!.To.Should().Be(50);
    }

    [Fact]
    public async Task BookDownloadEndpoint_ShouldDownloadBookFile()
    {
        var adminToken = await AuthenticateUserAsync("admin@diraco.com");
        using var adminClient = _factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        // Upload book file (epub/pdf) & set ready
        using var form = new MultipartFormDataContent();
        var bookBytes = Encoding.UTF8.GetBytes("EPUB mock document content for Arabic Diraco backend testing.");
        var fileContent = new ByteArrayContent(bookBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/epub+zip");
        form.Add(fileContent, "file", "arabicdiraco_handbook.epub");

        var uploadRes = await adminClient.PostAsync("/api/v1/uploads", form);
        uploadRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var upload = await uploadRes.Content.ReadFromJsonAsync<MediaUploadResponse>();

        upload.Should().NotBeNull();
        await SettleMediaAsReadyAsync(upload!.Id);

        // Create book
        var unique = Guid.NewGuid().ToString("N")[..6];
        var bookReq = new CreateBookRequest(
            Title: $"Arabic Diraco Architectural Guide {unique}",
            Description: "Clean Architecture guidelines",
            AuthorNames: "Arabic Diraco Core Team",
            Format: MediaType.Epub,
            BookFileMediaId: upload!.Id
        );
        var bookRes = await adminClient.PostAsJsonAsync("/api/v1/books", bookReq);
        bookRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var bookDto = await bookRes.Content.ReadFromJsonAsync<BookDto>();

        // Download book: GET /api/v1/books/{id}/download
        var dlRes = await adminClient.GetAsync($"/api/v1/books/{bookDto!.Id}/download");
        dlRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var dlBytes = await dlRes.Content.ReadAsByteArrayAsync();
        dlBytes.Should().BeEquivalentTo(bookBytes);
    }
}
