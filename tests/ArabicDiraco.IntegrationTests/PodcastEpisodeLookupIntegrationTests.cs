using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Domain.Enums;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

/// <summary>
/// Episode pages link by podcast slug + episode slug. Episode slugs are only unique within one podcast,
/// so the lookup goes through the podcast, and unpublished episodes stay hidden from everyone
/// except the podcast's creator and admins.
/// </summary>
public class PodcastEpisodeLookupIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private const string SeedPassword = "ArabicDiracoPlatform2025!";

    public PodcastEpisodeLookupIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> ClientAsAsync(string email)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, SeedPassword));
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = await login.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    private static async Task<PodcastDto> CreatePodcastAsync(HttpClient creator, string title)
    {
        var res = await creator.PostAsJsonAsync("/api/v1/podcasts", new CreatePodcastRequest(title, "Episode lookup test show", Category: "Technology"));
        res.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await res.Content.ReadFromJsonAsync<PodcastDto>())!;
    }

    private static async Task<PodcastEpisodeDto> CreateEpisodeAsync(HttpClient creator, Guid podcastId, string title, ContentPublishStatus status)
    {
        var res = await creator.PostAsJsonAsync($"/api/v1/podcasts/{podcastId}/episodes", new CreateEpisodeRequest(
            Title: title,
            Description: "Episode lookup test",
            AudioFileUrl: "https://media.example.test/episode.mp3",
            DurationSeconds: 60,
            Status: status));
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await res.Content.ReadFromJsonAsync<PodcastEpisodeDto>())!;
    }

    [Fact]
    public async Task Published_episode_is_found_by_podcast_and_episode_slug_or_id_without_counting_plays()
    {
        var creator = await ClientAsAsync("creator@diraco.com");
        var unique = Guid.NewGuid().ToString("N")[..6];
        var podcast = await CreatePodcastAsync(creator, $"Lookup Show {unique}");
        var episode = await CreateEpisodeAsync(creator, podcast.Id, $"Opening Night {unique}", ContentPublishStatus.Published);
        var anonymous = _factory.CreateClient();

        foreach (var (show, ep) in new[] { (podcast.Slug, episode.Slug), (podcast.Id.ToString(), episode.Id.ToString()), (podcast.Slug, episode.Id.ToString()), (podcast.Slug.ToUpperInvariant(), episode.Slug.ToUpperInvariant()) })
        {
            var res = await anonymous.GetAsync($"/api/v1/podcasts/{Uri.EscapeDataString(show)}/episodes/{Uri.EscapeDataString(ep)}");
            res.StatusCode.Should().Be(HttpStatusCode.OK, $"{show}/{ep} names a published episode");
            var dto = await res.Content.ReadFromJsonAsync<PodcastEpisodeDto>();
            dto!.Id.Should().Be(episode.Id);
            dto.PlayCount.Should().Be(0, "opening the episode page is not a play");
        }

        (await anonymous.GetAsync($"/api/v1/podcasts/{podcast.Slug}/episodes/no-such-episode-{unique}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await anonymous.GetAsync($"/api/v1/podcasts/no-such-show-{unique}/episodes/{episode.Slug}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // The id route still counts a play unless asked not to.
        var byIdQuiet = await anonymous.GetFromJsonAsync<PodcastEpisodeDto>($"/api/v1/episodes/{episode.Id}?trackPlay=false");
        byIdQuiet!.PlayCount.Should().Be(0);
        await anonymous.GetAsync($"/api/v1/episodes/{episode.Id}");
        var afterPlay = await anonymous.GetFromJsonAsync<PodcastEpisodeDto>($"/api/v1/episodes/{episode.Id}?trackPlay=false");
        afterPlay!.PlayCount.Should().Be(1);
    }

    [Fact]
    public async Task Same_episode_slug_in_two_podcasts_resolves_within_each_podcast()
    {
        var creator = await ClientAsAsync("creator@diraco.com");
        var unique = Guid.NewGuid().ToString("N")[..6];
        var first = await CreatePodcastAsync(creator, $"First Show {unique}");
        var second = await CreatePodcastAsync(creator, $"Second Show {unique}");
        var title = $"Pilot {unique}";
        var firstEpisode = await CreateEpisodeAsync(creator, first.Id, title, ContentPublishStatus.Published);
        var secondEpisode = await CreateEpisodeAsync(creator, second.Id, title, ContentPublishStatus.Published);
        firstEpisode.Slug.Should().Be(secondEpisode.Slug);

        var anonymous = _factory.CreateClient();
        (await anonymous.GetFromJsonAsync<PodcastEpisodeDto>($"/api/v1/podcasts/{first.Slug}/episodes/{firstEpisode.Slug}"))!.Id.Should().Be(firstEpisode.Id);
        (await anonymous.GetFromJsonAsync<PodcastEpisodeDto>($"/api/v1/podcasts/{second.Slug}/episodes/{secondEpisode.Slug}"))!.Id.Should().Be(secondEpisode.Id);

        // An episode id under a podcast it does not belong to is not found.
        (await anonymous.GetAsync($"/api/v1/podcasts/{first.Slug}/episodes/{secondEpisode.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Draft_episode_is_visible_only_to_its_creator_and_admins()
    {
        var creator = await ClientAsAsync("creator@diraco.com");
        var unique = Guid.NewGuid().ToString("N")[..6];
        var podcast = await CreatePodcastAsync(creator, $"Draft Show {unique}");
        var draft = await CreateEpisodeAsync(creator, podcast.Id, $"Unreleased {unique}", ContentPublishStatus.Draft);

        var bySlug = $"/api/v1/podcasts/{podcast.Slug}/episodes/{draft.Slug}";
        var byId = $"/api/v1/episodes/{draft.Id}?trackPlay=false";

        var anonymous = _factory.CreateClient();
        (await anonymous.GetAsync(bySlug)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await anonymous.GetAsync(byId)).StatusCode.Should().Be(HttpStatusCode.NotFound, "a draft must not be readable by id either");

        var listener = await ClientAsAsync("listener@diraco.com");
        (await listener.GetAsync(bySlug)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await listener.GetAsync(byId)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await creator.GetAsync(bySlug)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await creator.GetAsync(byId)).StatusCode.Should().Be(HttpStatusCode.OK);

        var admin = await ClientAsAsync("admin@diraco.com");
        (await admin.GetAsync(bySlug)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await admin.GetAsync(byId)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
