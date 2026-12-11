using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

public class EndToEndIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private readonly CustomWebApplicationFactory _factory;

    private const string SeedPassword = "ArabicDiracoPlatform2025!";

    public EndToEndIntegrationTests(CustomWebApplicationFactory factory)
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

    [Fact]
    public async Task HealthEndpoint_ShouldReturnHealthy()
    {
        var response = await _client.GetAsync("/health");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("Healthy");
        content.Should().Contain("Arabic Diraco");
    }

    // 1. Registration Test
    [Fact]
    public async Task Test01_Registration_ShouldCreateUserAndTokens()
    {
        var unique = Guid.NewGuid().ToString("N")[..8];
        var req = new RegisterRequest($"reg_{unique}@diraco.com", $"reg_{unique}", "P@ssword1234!", $"Reg User {unique}");

        var res = await _client.PostAsJsonAsync("/api/v1/auth/register", req);
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        var data = await res.Content.ReadFromJsonAsync<AuthResponse>();
        data.Should().NotBeNull();
        data!.AccessToken.Should().NotBeNullOrWhiteSpace();
        data.RefreshToken.Should().NotBeNullOrWhiteSpace();
        data.User.Email.Should().Be(req.Email.ToLower());
        data.User.Name.Should().Be(req.DisplayName);
    }

    // 2. Login Test
    [Fact]
    public async Task Test02_Login_ShouldAuthenticateAndReturnTokens()
    {
        var token = await AuthenticateUserAsync("admin@diraco.com");
        token.Should().NotBeNullOrWhiteSpace();
    }

    // 3. Authorization Protection Test
    [Fact]
    public async Task Test03_Authorization_ProtectedEndpoints_ShouldRequireAuthentication()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        var res = await client.GetAsync("/api/v1/users/me");
        res.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // 4. News Creation & Publishing / Submission Test
    [Fact]
    public async Task Test04_NewsCreation_EditorCanPublish_CreatorCanSubmit()
    {
        // 4.1 Editor publishes professional news
        var editorToken = await AuthenticateUserAsync("editor@diraco.com");
        using var editorClient = _factory.CreateClient();
        editorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", editorToken);

        var unique = Guid.NewGuid().ToString("N")[..6];
        var editorArticleReq = new CreateArticleRequest(
            $"Editor Exclusive Breaking News {unique}",
            "Summary of breaking news item.",
            "Detailed content of the professional breaking news article.",
            null, null, "Arabic Diraco News", true, true, true, null, null, new() { "news", "breaking" }
        );

        var editorRes = await editorClient.PostAsJsonAsync("/api/v1/news", editorArticleReq);
        editorRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var createdArticle = await editorRes.Content.ReadFromJsonAsync<ArticleDto>();
        createdArticle.Should().NotBeNull();
        createdArticle!.Status.Should().Be(ContentPublishStatus.Published);
        createdArticle.IsBreakingNews.Should().BeTrue();

        // 4.2 Creator submits community article for moderation
        var creatorToken = await AuthenticateUserAsync("creator@diraco.com");
        using var creatorClient = _factory.CreateClient();
        creatorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", creatorToken);

        var creatorArticleReq = new CreateArticleRequest(
            $"Community Investigation {unique}",
            "Community investigative piece.",
            "Full investigative reporting text.",
            null, null, null, false, false, false, null, null, new() { "investigation" }
        );

        var creatorRes = await creatorClient.PostAsJsonAsync("/api/v1/news", creatorArticleReq);
        creatorRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var submittedArticle = await creatorRes.Content.ReadFromJsonAsync<ArticleDto>();
        submittedArticle.Should().NotBeNull();
        submittedArticle!.Status.Should().Be(ContentPublishStatus.Submitted);
    }

    // 5. Podcast Creation Test
    [Fact]
    public async Task Test05_PodcastCreation_CreatorCanCreatePodcast()
    {
        var creatorToken = await AuthenticateUserAsync("creator@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", creatorToken);

        var unique = Guid.NewGuid().ToString("N")[..6];
        var req = new CreatePodcastRequest(
            $"Weekend Tech Pulse {unique}",
            "A weekly deep dive into engineering architecture and distributed systems.",
            "https://cdn.diraco.com/images/podcasts/pulse.jpg",
            "en", "https://diraco.com/pulse", "Alex Vance", "Technology", "Software", false
        );

        var res = await client.PostAsJsonAsync("/api/v1/podcasts", req);
        res.StatusCode.Should().Be(HttpStatusCode.Created);

        var podcast = await res.Content.ReadFromJsonAsync<PodcastDto>();
        podcast.Should().NotBeNull();
        podcast!.Title.Should().Be(req.Title);
    }

    // 6. Episode Creation Test
    [Fact]
    public async Task Test06_EpisodeCreation_CreatorCanAddEpisodeToPodcast()
    {
        var creatorToken = await AuthenticateUserAsync("creator@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", creatorToken);

        // 1. Create podcast
        var unique = Guid.NewGuid().ToString("N")[..6];
        var podRes = await client.PostAsJsonAsync("/api/v1/podcasts", new CreatePodcastRequest(
            $"Audio Engineering Show {unique}", "Podcast show description", null, "en", null, "Host", "Tech", null, false
        ));
        var podcast = await podRes.Content.ReadFromJsonAsync<PodcastDto>();

        // 2. Add episode
        var epReq = new CreateEpisodeRequest(
            "Episode 1: Architecture In Practice",
            "Deep dive show notes and transcript details.",
            "https://cdn.diraco.com/audio/ep1.mp3",
            null, 1, 1, 1850, 45000000, false, null, "Alex Vance", null
        );

        var epRes = await client.PostAsJsonAsync($"/api/v1/podcasts/{podcast!.Id}/episodes", epReq);
        epRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var ep = await epRes.Content.ReadFromJsonAsync<PodcastEpisodeDto>();
        ep.Should().NotBeNull();
        ep!.PodcastId.Should().Be(podcast.Id);
        ep.DurationSeconds.Should().Be(1850);
    }

    // 7. Audio Upload Test
    [Fact]
    public async Task Test07_AudioUpload_ValidAudioFile_ShouldStoreMetadata()
    {
        var token = await AuthenticateUserAsync("alex@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var form = new MultipartFormDataContent();
        var fakeMp3Bytes = new byte[1024]; // 1KB sample payload
        var fileContent = new ByteArrayContent(fakeMp3Bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
        form.Add(fileContent, "file", "ambient_master.mp3");

        var res = await client.PostAsync("/api/v1/uploads/audio", form);
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        using var jsonDoc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync());
        var root = jsonDoc.RootElement;
        root.GetProperty("success").GetBoolean().Should().BeTrue();
        root.GetProperty("originalFileName").GetString().Should().Be("ambient_master.mp3");
        root.GetProperty("contentType").GetString().Should().Be("audio/mpeg");
    }

    // 8. Ownership Protection Test
    [Fact]
    public async Task Test08_OwnershipProtection_OtherCreatorCannotModifyPodcast()
    {
        // 1. Creator 1 creates a podcast
        var creator1Token = await AuthenticateUserAsync("creator@diraco.com");
        using var creator1Client = _factory.CreateClient();
        creator1Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", creator1Token);

        var podRes = await creator1Client.PostAsJsonAsync("/api/v1/podcasts", new CreatePodcastRequest(
            $"Private Creator Show {Guid.NewGuid().ToString("N")[..6]}", "Description", null, "en", null, "Creator 1", "Tech", null, false
        ));
        var podcast = await podRes.Content.ReadFromJsonAsync<PodcastDto>();

        // 2. Creator 2 tries to modify Creator 1's podcast
        var creator2Token = await AuthenticateUserAsync("alex@diraco.com");
        using var creator2Client = _factory.CreateClient();
        creator2Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", creator2Token);

        var updateReq = new UpdatePodcastRequest(
            "Hijacked Show Title", "Attempted takeover", null, "en", null, "Creator 2", "Tech", null, false
        );

        var updateRes = await creator2Client.PutAsJsonAsync($"/api/v1/podcasts/{podcast!.Id}", updateReq);
        updateRes.StatusCode.Should().BeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized);

        var errContent = await updateRes.Content.ReadAsStringAsync();
        errContent.Should().Contain("Unauthorized");
    }

    // 9. Book and Chapter Creation Test
    [Fact]
    public async Task Test09_BookCreation_ShouldCreateBookAndChapters()
    {
        var editorToken = await AuthenticateUserAsync("editor@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", editorToken);

        var unique = Guid.NewGuid().ToString("N")[..6];
        var bookReq = new CreateBookRequest(
            $"Distributed Systems Handbook {unique}",
            "A definitive reference guide on building robust software platforms.",
            "Arabic Diraco Engineering Team", "Arabic Diraco Publishing", null, "en", null, "978-0-123456-78-9", "Technology", MediaType.Document, null, null
        );

        var bookRes = await client.PostAsJsonAsync("/api/v1/books", bookReq);
        bookRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var book = await bookRes.Content.ReadFromJsonAsync<BookDto>();
        book.Should().NotBeNull();

        // Add Chapter 1
        var chReq = new CreateChapterRequest(1, "Chapter 1: The Foundations of Architecture", "In the beginning of distributed design, modularity is essential...");
        var chRes = await client.PostAsJsonAsync($"/api/v1/books/{book!.Id}/chapters", chReq);
        chRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var chapter = await chRes.Content.ReadFromJsonAsync<BookChapterDto>();
        chapter.Should().NotBeNull();
        chapter!.ChapterNumber.Should().Be(1);
    }

    // 10. Playlist Creation & Management Test
    [Fact]
    public async Task Test10_PlaylistCreation_ShouldCreateAndManageItems()
    {
        var token = await AuthenticateUserAsync("listener@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // 1. Create playlist
        var unique = Guid.NewGuid().ToString("N")[..6];
        var createReq = new CreatePlaylistRequest($"Weekend Chill Mix {unique}", "My favorite ambient tracks", null, true, false);
        var createRes = await client.PostAsJsonAsync("/api/v1/playlists", createReq);
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var playlist = await createRes.Content.ReadFromJsonAsync<PlaylistDto>();
        playlist.Should().NotBeNull();

        // 2. Add audio item
        var audioId = Guid.NewGuid();
        var addRes = await client.PostAsJsonAsync($"/api/v1/playlists/{playlist!.Id}/audio", new AddPlaylistItemRequest(ContentType.AudioTrack, audioId));
        addRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. Rename playlist
        var updateReq = new UpdatePlaylistRequest($"Updated Chill Mix {unique}", "Updated playlist notes", null, true);
        var updateRes = await client.PutAsJsonAsync($"/api/v1/playlists/{playlist.Id}", updateReq);
        updateRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Delete playlist
        var deleteRes = await client.DeleteAsync($"/api/v1/playlists/{playlist.Id}");
        deleteRes.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    // 11. Likes Test (POST and DELETE /api/v1/content/{type}/{id}/like)
    [Fact]
    public async Task Test11_Likes_AddAndRemoveLike_ShouldPreventDuplicates()
    {
        var token = await AuthenticateUserAsync("listener@diraco.com");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var contentId = Guid.NewGuid();

        // 1. Add Like
        var addRes = await client.PostAsync($"/api/v1/content/article/{contentId}/like", null);
        addRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. Add Duplicate Like (should be idempotent)
        var dupRes = await client.PostAsync($"/api/v1/content/article/{contentId}/like", null);
        dupRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. Remove Like
        var delRes = await client.DeleteAsync($"/api/v1/content/article/{contentId}/like");
        delRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // 12. Search Test (GET /api/v1/search?q=...)
    [Fact]
    public async Task Test12_Search_ShouldReturnFormattedResultsArray()
    {
        var searchRes = await _client.GetAsync("/api/v1/search?q=technology");
        searchRes.StatusCode.Should().Be(HttpStatusCode.OK);

        using var jsonDoc = await JsonDocument.ParseAsync(await searchRes.Content.ReadAsStreamAsync());
        var root = jsonDoc.RootElement;
        root.TryGetProperty("results", out var resultsElem).Should().BeTrue();
        resultsElem.ValueKind.Should().Be(JsonValueKind.Array);
    }
}
