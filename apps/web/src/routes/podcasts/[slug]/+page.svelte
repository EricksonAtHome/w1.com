<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import FollowButton from '$components/social/FollowButton.svelte';
  import EmptyState from '$components/common/EmptyState.svelte';
  import CoverArt from '$components/audio/CoverArt.svelte';
  import PlayerPanel from '$components/audio/PlayerPanel.svelte';
  import { playbackController, playerStore, type PlayableTrack } from '$lib/stores/player';
  import type { PodcastEpisode } from '@arabicdiraco/sdk';

  export let data;

  $: podcast = data.podcast;
  $: host = podcast.authorName || podcast.creator?.displayName || 'Arabic Diraco Creator';
  $: schema = {
    '@context': 'https://schema.org',
    '@type': 'PodcastSeries',
    'name': podcast.title,
    'description': podcast.description,
    'url': `https://diraco.com/podcasts/${podcast.slug}`,
    'image': podcast.coverImageUrl,
    'author': { '@type': 'Person', 'name': host }
  };

  function toTrack(e: PodcastEpisode): PlayableTrack {
    return {
      id: e.id,
      title: e.title,
      creator: podcast.title,
      artworkUrl: e.coverImageUrl || podcast.coverImageUrl,
      streamUrl: e.audioStreamUrl || `/api/v1/episodes/${e.id}/audio`,
      type: 'podcast',
      durationSeconds: e.durationSeconds || 0,
      episodeNumber: e.episodeNumber,
      podcastSlug: podcast.slug
    };
  }

  $: episodes = (data.episodes ?? []) as PodcastEpisode[];
  $: queue = episodes.map(toTrack);
  $: latest = episodes[0];

  function minutes(seconds: number): string {
    return `${Math.max(1, Math.round((seconds || 0) / 60))} min`;
  }

  function formatDate(d: string): string {
    return d ? new Date(d).toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' }) : '';
  }

  function playEpisode(ep: PodcastEpisode) {
    if ($playerStore.currentTrack?.id === ep.id) return playbackController.togglePlay();
    playbackController.playTrack(toTrack(ep), queue);
  }
</script>

<SeoHead
  title="{podcast.title} — Arabic Diraco Podcasts"
  description={podcast.description || `Listen to ${podcast.title} on Arabic Diraco.`}
  image={podcast.coverImageUrl}
  type="website"
  {schema}
/>

<div class="au-page">
  <a href="/podcasts" class="ad-back">Back to Podcasts</a>

  <header class="show">
    <div class="show-art"><CoverArt title={podcast.title} image={podcast.coverImageUrl} /></div>
    <div class="show-info">
      {#if podcast.category}<p class="show-kicker">{podcast.category}</p>{/if}
      <h1 class="show-title">{podcast.title}</h1>
      <p class="show-host">Hosted by <strong>{host}</strong></p>
      {#if podcast.description}<p class="show-desc">{podcast.description}</p>{/if}
      <div class="show-actions">
        {#if podcast.creatorId}<FollowButton creatorId={podcast.creatorId} />{/if}
        {#if podcast.rssFeedUrl}
          <a href={podcast.rssFeedUrl} target="_blank" rel="noopener noreferrer" class="rss">RSS feed</a>
        {/if}
        <span class="show-stats">{data.totalCount || episodes.length} episodes</span>
      </div>
    </div>
  </header>

  {#if latest}
    <section class="au-section" aria-label="Latest episode">
      <div class="au-section-head"><h2 class="au-section-title">Latest episode</h2></div>
      <PlayerPanel
        track={toTrack(latest)}
        {queue}
        image={latest.coverImageUrl || podcast.coverImageUrl}
        kicker={podcast.title}
        byline="By {host}"
      />
    </section>
  {/if}

  <section class="au-section" aria-labelledby="eps-h">
    <div class="au-section-head">
      <h2 class="au-section-title" id="eps-h">All episodes</h2>
    </div>

    {#if episodes.length}
      <ul class="au-list one">
        {#each episodes as ep}
          {@const on = $playerStore.isPlaying && $playerStore.currentTrack?.id === ep.id}
          <li class="au-row" class:on>
            <div class="au-row-art"><CoverArt title={ep.title} image={ep.coverImageUrl || podcast.coverImageUrl} /></div>
            <div class="au-row-main">
              <h3 class="au-row-title"><a href="/podcasts/{podcast.slug}/episodes/{ep.slug || ep.id}">{ep.title}</a></h3>
              <p class="au-meta">
                {#if ep.episodeNumber}<span>Ep. {ep.episodeNumber}</span><span class="sep"></span>{/if}
                <span>{formatDate(ep.publishedAtUtc)}</span><span class="sep"></span><span>{minutes(ep.durationSeconds)}</span>
              </p>
            </div>
            <button type="button" class="au-round sm" class:ghost={!on} on:click={() => playEpisode(ep)} aria-label={on ? `Pause ${ep.title}` : `Play ${ep.title}`}>
              {#if on}
                <svg viewBox="0 0 24 24" fill="currentColor"><rect x="6.5" y="5" width="3.8" height="14" rx="1" /><rect x="13.7" y="5" width="3.8" height="14" rx="1" /></svg>
              {:else}
                <svg viewBox="0 0 24 24" fill="currentColor"><path d="M8 5v14l11-7z" /></svg>
              {/if}
            </button>
          </li>
        {/each}
      </ul>
    {:else}
      <EmptyState
        title="No Episodes Released"
        description="This show has not published any episodes yet. Subscribe to be notified of new releases."
      />
    {/if}
  </section>
</div>

<style>
  .show {
    display: grid;
    grid-template-columns: 14rem minmax(0, 1fr);
    gap: 2.5rem;
    align-items: center;
    margin-top: 1rem;
  }

  .show-kicker {
    margin: 0;
    font-size: 0.8125rem;
    font-weight: 600;
    letter-spacing: 0.06em;
    text-transform: uppercase;
    color: var(--ad-muted);
  }

  .show-title {
    margin: 0.375rem 0 0;
    font-family: 'Archivo', var(--ad-heading-font);
    font-stretch: 112%;
    font-size: clamp(2rem, 4.5vw, 3.25rem);
    font-weight: 800;
    line-height: 1;
    color: var(--ad-navy);
  }

  .show-host {
    margin: 0.75rem 0 0;
    color: var(--ad-muted);
  }

  .show-host strong {
    color: var(--ad-navy);
  }

  .show-desc {
    margin: 1rem 0 0;
    max-width: 40rem;
    line-height: 1.6;
    color: var(--ad-text);
  }

  .show-actions {
    display: flex;
    align-items: center;
    flex-wrap: wrap;
    gap: 1rem;
    margin-top: 1.25rem;
  }

  .rss {
    font-size: 0.9375rem;
    font-weight: 600;
    color: var(--ad-palm);
  }

  .show-stats {
    font-size: 0.9375rem;
    color: var(--ad-muted);
  }

  .au-list.one {
    grid-template-columns: minmax(0, 1fr);
  }

  .au-row.on {
    background: var(--ad-band);
  }

  @media (max-width: 640px) {
    .show {
      grid-template-columns: 7.5rem minmax(0, 1fr);
      gap: 1.25rem;
      align-items: start;
    }

    .show-desc {
      grid-column: 1 / -1;
    }
  }
</style>
