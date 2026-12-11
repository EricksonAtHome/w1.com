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

public class PlatformDiscoveryIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private readonly CustomWebApplicationFactory _factory;
    private const string SeedPassword = "ArabicDiracoPlatform2025!";

    public PlatformDiscoveryIntegrationTests(CustomWebApplicationFactory factory)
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
    public async Task Creator_ProfileAndContent_Workflow_ShouldWork()
    {
        // 1. Authenticate as creator
        var creatorToken = await AuthenticateUserAsync("creator1@diraco.com");
        var creatorClient = CreateAuthenticatedClient(creatorToken);

        // 2. Update creator profile
        var updateRes = await creatorClient.PutAsJsonAsync("/api/v1/creators/me", new UpdateCreatorProfileRequest(
            "Alice Wonder", "creator1", "Updated bio for testing", null, null, "https://alice.com", "San Francisco"
        ));
        var err = await updateRes.Content.ReadAsStringAsync();
        updateRes.StatusCode.Should().Be(HttpStatusCode.OK, because: err);
        var updatedProfile = await updateRes.Content.ReadFromJsonAsync<CreatorProfileSummaryDto>();
        updatedProfile.Should().NotBeNull();
        updatedProfile!.DisplayName.Should().Be("Alice Wonder");

        // 3. Get /creators/me
        var meRes = await creatorClient.GetAsync("/api/v1/creators/me");
        meRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Get /creators/me/dashboard
        var dashRes = await creatorClient.GetAsync("/api/v1/creators/me/dashboard");
        dashRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var dashboard = await dashRes.Content.ReadFromJsonAsync<CreatorDashboardDto>();
        dashboard.Should().NotBeNull();

        // 5. Get /creators/me/content
        var contentRes = await creatorClient.GetAsync("/api/v1/creators/me/content");
        contentRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 6. Public access: GET /creators and GET /creators/{username}
        var listRes = await _client.GetAsync("/api/v1/creators?query=Alice");
        listRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var pubProfileRes = await _client.GetAsync("/api/v1/creators/creator1");
        pubProfileRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var pubProfile = await pubProfileRes.Content.ReadFromJsonAsync<CreatorDetailDto>();
        pubProfile.Should().NotBeNull();
        pubProfile!.Username.Should().Be("creator1");
    }

    [Fact]
    public async Task Creator_VerificationWorkflow_ShouldRequireAdminApproval()
    {
        var creatorToken = await AuthenticateUserAsync("creator2@diraco.com");
        var creatorClient = CreateAuthenticatedClient(creatorToken);

        // 1. Request verification
        var reqRes = await creatorClient.PostAsJsonAsync("/api/v1/creators/me/verification", new RequestVerificationRequest("Please verify my verified journalist credentials."));
        var reqErr = await reqRes.Content.ReadAsStringAsync();
        reqRes.StatusCode.Should().Be(HttpStatusCode.OK, because: reqErr);

        // Check verification status is Pending
        var meRes = await creatorClient.GetAsync("/api/v1/creators/me");
        var profile = await meRes.Content.ReadFromJsonAsync<CreatorProfileSummaryDto>();
        profile.Should().NotBeNull();
        profile!.VerificationStatus.Should().Be(VerificationStatus.Pending);

        // 2. Admin inspects pending verifications
        var adminToken = await AuthenticateUserAsync("admin@diraco.com");
        var adminClient = CreateAuthenticatedClient(adminToken);

        var pendingRes = await adminClient.GetAsync("/api/v1/admin/verification");
        pendingRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var pendingList = await pendingRes.Content.ReadFromJsonAsync<PagedList<CreatorVerificationRequestDto>>();
        pendingList.Should().NotBeNull();
        pendingList!.Items.Should().Contain(r => r.CreatorProfileId == profile.Id);

        // 3. Admin approves verification
        var verifyRes = await adminClient.PostAsJsonAsync($"/api/v1/admin/creators/{profile.Id}/verify", new { notes = "Approved based on portfolio." });
        verifyRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Verify status is now Verified
        var meVerifiedRes = await creatorClient.GetAsync("/api/v1/creators/me");
        var verifiedProfile = await meVerifiedRes.Content.ReadFromJsonAsync<CreatorProfileSummaryDto>();
        verifiedProfile.Should().NotBeNull();
        verifiedProfile!.VerificationStatus.Should().Be(VerificationStatus.Verified);
        verifiedProfile.IsVerified.Should().BeTrue();
    }

    [Fact]
    public async Task Social_FollowAndUnfollow_Creator_ShouldPreventDuplicates()
    {
        var userToken = await AuthenticateUserAsync("user1@diraco.com");
        var userClient = CreateAuthenticatedClient(userToken);

        // Get creator2 id
        var creatorPub = await _client.GetFromJsonAsync<CreatorDetailDto>("/api/v1/creators/creator2");
        creatorPub.Should().NotBeNull();
        var creatorUserId = creatorPub!.UserId;

        // 1. Follow creator
        var followRes = await userClient.PostAsync($"/api/v1/creators/{creatorUserId}/follow", null);
        followRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Duplicate follow call should be idempotent / success
        var followAgainRes = await userClient.PostAsync($"/api/v1/creators/{creatorUserId}/follow", null);
        followAgainRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. Check /api/v1/users/me/following
        var followingRes = await userClient.GetAsync("/api/v1/users/me/following");
        followingRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var followingList = await followingRes.Content.ReadFromJsonAsync<FollowingListDto>();
        followingList.Should().NotBeNull();
        followingList!.Creators.Should().Contain(c => c.UserId == creatorUserId);

        // 3. Check /api/v1/creators/{id}/followers
        var followersRes = await _client.GetAsync($"/api/v1/creators/{creatorUserId}/followers");
        followersRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var followersList = await followersRes.Content.ReadFromJsonAsync<PagedList<FollowDto>>();
        followersList.Should().NotBeNull();
        followersList!.Items.Should().Contain(f => f.FolloweeId == creatorUserId);

        // 4. Unfollow creator
        var unfollowRes = await userClient.DeleteAsync($"/api/v1/creators/{creatorUserId}/follow");
        unfollowRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Check no longer in following list
        var followingAfterRes = await userClient.GetAsync("/api/v1/users/me/following");
        var followingAfter = await followingAfterRes.Content.ReadFromJsonAsync<FollowingListDto>();
        followingAfter!.Creators.Should().NotContain(c => c.UserId == creatorUserId);
    }

    [Fact]
    public async Task Social_Likes_AcrossMedia_ShouldWork()
    {
        var userToken = await AuthenticateUserAsync("user1@diraco.com");
        var userClient = CreateAuthenticatedClient(userToken);

        // 1. Get an existing news article
        var newsRes = await _client.GetAsync("/api/v1/news");
        newsRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var news = await newsRes.Content.ReadFromJsonAsync<PagedList<ArticleDto>>();
        news.Should().NotBeNull();
        news!.Items.Should().NotBeEmpty();
        var articleId = news.Items.First().Id;

        // 2. Like article via /api/v1/articles/{id}/like
        var likeRes = await userClient.PostAsync($"/api/v1/articles/{articleId}/like", null);
        likeRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. Unlike article
        var unlikeRes = await userClient.DeleteAsync($"/api/v1/articles/{articleId}/like");
        unlikeRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Bookmarks_SavedItems_Workflow_ShouldWork()
    {
        var userToken = await AuthenticateUserAsync("user1@diraco.com");
        var userClient = CreateAuthenticatedClient(userToken);

        // 1. Get an article
        var news = await _client.GetFromJsonAsync<PagedList<ArticleDto>>("/api/v1/news");
        var articleId = news!.Items.First().Id;

        // 2. Save/bookmark article
        var saveRes = await userClient.PostAsJsonAsync("/api/v1/saved", new CreateSavedItemRequest(ContentType.NewsArticle, articleId));
        saveRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var savedItem = await saveRes.Content.ReadFromJsonAsync<SavedItemDto>();
        savedItem.Should().NotBeNull();
        savedItem!.ContentId.Should().Be(articleId);

        // 3. View saved items via /api/v1/saved and /api/v1/users/me/saved
        var getSavedRes = await userClient.GetAsync("/api/v1/saved");
        getSavedRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var savedList = await getSavedRes.Content.ReadFromJsonAsync<PagedList<SavedItemDto>>();
        savedList!.Items.Should().Contain(s => s.ContentId == articleId);

        var meSavedRes = await userClient.GetAsync("/api/v1/users/me/saved?type=NewsArticle");
        meSavedRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Remove saved item
        var deleteRes = await userClient.DeleteAsync($"/api/v1/saved/{savedItem.Id}");
        deleteRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Verify removed
        var getSavedAfter = await userClient.GetFromJsonAsync<PagedList<SavedItemDto>>("/api/v1/saved");
        getSavedAfter!.Items.Should().NotContain(s => s.Id == savedItem.Id);
    }

    [Fact]
    public async Task Collections_Workflow_CreateUpdateItemsDelete_ShouldWork()
    {
        var userToken = await AuthenticateUserAsync("user1@diraco.com");
        var userClient = CreateAuthenticatedClient(userToken);

        // 1. Create collection
        var createRes = await userClient.PostAsJsonAsync("/api/v1/collections", new CreateCollectionRequest(
            "My Study Collection", "Curated articles and podcasts", null, true
        ));
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var col = await createRes.Content.ReadFromJsonAsync<CollectionDto>();
        col.Should().NotBeNull();

        // 2. Update collection
        var updateRes = await userClient.PutAsJsonAsync($"/api/v1/collections/{col!.Id}", new UpdateCollectionRequest(
            "My Updated Study Collection", "Updated description", null, true
        ));
        updateRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var updatedCol = await updateRes.Content.ReadFromJsonAsync<CollectionDto>();
        updatedCol!.Title.Should().Be("My Updated Study Collection");

        // 3. Add item to collection
        var news = await _client.GetFromJsonAsync<PagedList<ArticleDto>>("/api/v1/news");
        var articleId = news!.Items.First().Id;

        var addItemRes = await userClient.PostAsJsonAsync($"/api/v1/collections/{col.Id}/items", new AddCollectionItemRequest(
            ContentType.NewsArticle, articleId
        ));
        addItemRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Delete collection
        var deleteRes = await userClient.DeleteAsync($"/api/v1/collections/{col.Id}");
        deleteRes.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Comments_ModerationRules_ShouldRejectSpamAndAllowCleanComments()
    {
        var userToken = await AuthenticateUserAsync("user1@diraco.com");
        var userClient = CreateAuthenticatedClient(userToken);

        var news = await _client.GetFromJsonAsync<PagedList<ArticleDto>>("/api/v1/news");
        var articleId = news!.Items.First().Id;

        // 1. Prohibited spam keyword rejection
        var spamRes = await userClient.PostAsJsonAsync("/api/v1/comments", new CreateCommentRequest(
            ContentType.NewsArticle, articleId, null, "Hello free-tokens buy-crypto-now check this out"
        ));
        spamRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 2. Clean valid comment creation
        var cleanRes = await userClient.PostAsJsonAsync("/api/v1/comments", new CreateCommentRequest(
            ContentType.NewsArticle, articleId, null, "This is an insightful article, thank you for writing it!"
        ));
        cleanRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var comment = await cleanRes.Content.ReadFromJsonAsync<CommentDto>();
        comment.Should().NotBeNull();
        comment!.Content.Should().Be("This is an insightful article, thank you for writing it!");

        // 3. Edit comment
        var editRes = await userClient.PutAsJsonAsync($"/api/v1/comments/{comment.Id}", new UpdateCommentRequest(
            "Edited: This is an exceptionally insightful article!"
        ));
        editRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var editedComment = await editRes.Content.ReadFromJsonAsync<CommentDto>();
        editedComment!.IsEdited.Should().BeTrue();

        // 4. Delete comment
        var deleteRes = await userClient.DeleteAsync($"/api/v1/comments/{comment.Id}");
        deleteRes.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Discovery_FeedTrendingAndFeatured_ShouldReturnValidContent()
    {
        // 1. Discovery feed
        var feedRes = await _client.GetAsync("/api/v1/discovery/feed");
        feedRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var feed = await feedRes.Content.ReadFromJsonAsync<DiscoveryFeedDto>();
        feed.Should().NotBeNull();
        feed!.Trending.Should().NotBeNull();
        feed.ForYou.Should().NotBeNull();
        feed.Recent.Should().NotBeNull();

        // 2. Trending
        var trendRes = await _client.GetAsync("/api/v1/discovery/trending?window=week");
        trendRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var trending = await trendRes.Content.ReadFromJsonAsync<List<TrendingItemDto>>();
        trending.Should().NotBeNull();

        // 3. Featured
        var featRes = await _client.GetAsync("/api/v1/discovery/featured");
        featRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Recommendations
        var recRes = await _client.GetAsync("/api/v1/discovery/recommendations");
        recRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var recs = await recRes.Content.ReadFromJsonAsync<List<RecommendationItemDto>>();
        recs.Should().NotBeNull();
    }

    [Fact]
    public async Task Search_AdvancedFilters_ShouldReturnResults()
    {
        // 1. Search with category and type filter
        var searchRes = await _client.GetAsync("/api/v1/search?q=Global&type=news");
        searchRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. Breaking news endpoint
        var breakingRes = await _client.GetAsync("/api/v1/news/breaking");
        breakingRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Admin_ContentReportingAndModerationQueue_ShouldWork()
    {
        var userToken = await AuthenticateUserAsync("user1@diraco.com");
        var userClient = CreateAuthenticatedClient(userToken);

        var news = await _client.GetFromJsonAsync<PagedList<ArticleDto>>("/api/v1/news");
        var articleId = news!.Items.First().Id;

        // 1. User reports content
        var reportRes = await userClient.PostAsJsonAsync("/api/v1/reports", new CreateReportRequest(
            ContentType.NewsArticle, articleId, ReportReason.Misinformation, "False information reported in article."
        ));
        reportRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var report = await reportRes.Content.ReadFromJsonAsync<ContentReportDto>();
        report.Should().NotBeNull();

        // 2. Moderator checks admin moderation queue
        var modToken = await AuthenticateUserAsync("moderator@diraco.com");
        var modClient = CreateAuthenticatedClient(modToken);

        var queueRes = await modClient.GetAsync("/api/v1/admin/moderation");
        queueRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. Moderator resolves report
        var resolveRes = await modClient.PostAsJsonAsync($"/api/v1/admin/moderation/{report!.Id}/decision", new ResolveReportRequest(
            ModerationStatus.Approved, "Reviewed by moderation team. Content verified accurate."
        ));
        resolveRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SecurityIsolation_UserCannotModifyOtherUsersContent()
    {
        var user1Token = await AuthenticateUserAsync("user1@diraco.com");
        var user1Client = CreateAuthenticatedClient(user1Token);

        var user2Token = await AuthenticateUserAsync("user2@diraco.com");
        var user2Client = CreateAuthenticatedClient(user2Token);

        // User 1 creates a collection
        var createColRes = await user1Client.PostAsJsonAsync("/api/v1/collections", new CreateCollectionRequest(
            "User 1 Private Collection", "Confidential", null, false
        ));
        createColRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var col = await createColRes.Content.ReadFromJsonAsync<CollectionDto>();

        // User 2 tries to update User 1's collection -> must be rejected (BadRequest / Unauthorized)
        var hackUpdateRes = await user2Client.PutAsJsonAsync($"/api/v1/collections/{col!.Id}", new UpdateCollectionRequest(
            "Hacked Collection Title", null, null, false
        ));
        hackUpdateRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // User 2 tries to delete User 1's collection -> must be rejected
        var hackDeleteRes = await user2Client.DeleteAsync($"/api/v1/collections/{col.Id}");
        hackDeleteRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Cleanup by User 1
        var cleanRes = await user1Client.DeleteAsync($"/api/v1/collections/{col.Id}");
        cleanRes.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
