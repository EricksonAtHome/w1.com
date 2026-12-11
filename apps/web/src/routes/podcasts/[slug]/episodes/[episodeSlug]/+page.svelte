<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import LikeButton from '$components/social/LikeButton.svelte';
  import SaveButton from '$components/social/SaveButton.svelte';
  import ShareButton from '$components/social/ShareButton.svelte';
  import CommentSection from '$components/social/CommentSection.svelte';
  import CoverArt from '$components/audio/CoverArt.svelte';
  import PlayerPanel from '$components/audio/PlayerPanel.svelte';
  import { playbackController, playerStore, type PlayableTrack } from '$lib/stores/player';
  import type { PodcastEpisode } from '@arabicdiraco/sdk';

  export let data;

  $: episode = data.episode;
  $: podcast = data.podcast;
  $: host = episode.hosts || podcast.authorName || podcast.creator?.displayName || 'Arabic Diraco';

  let activeTab: 'notes' | 'transcript' = 'notes';

  $: schema = {
    '@context': 'https://schema.org',
    '@type': 'PodcastEpisode',
    'name': episode.title,
    'description': episode.description,
    'datePublished': episode.publishedAtUtc,
    'timeRequired': `PT${Math.floor(episode.durationSeconds || 0)}S`,
    'partOfSeries': {
      '@type': 'PodcastSeries',
      'name': podcast.title,
      'url': `https://diraco.com/podcasts/${podcast.slug}`
    }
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

  $: more = (data.more ?? []) as PodcastEpisode[];
  $: queue = [toTrack(episode), ...more.map(toTrack)];

  function playOther(ep: PodcastEpisode) {
    if ($playerStore.currentTrack?.id === ep.id) return playbackController.togglePlay();
    playbackController.playTrack(toTrack(ep), queue);
  }

  function minutes(seconds: number): string {
    return `${Math.max(1, Math.round((seconds || 0) / 60))} min`;
  }

  $: dateText = episode.publishedAtUtc
    ? new Date(episode.publishedAtUtc).toLocaleDateString('en-US', { month: 'long', day: 'numeric', year: 'numeric' })
    : '';
</script>

<SeoHead
  title="{episode.title} — {podcast.title} | Arabic Diraco"
  description={episode.description || episode.title}
  image={episode.coverImageUrl || podcast.coverImageUrl}
  type="article"
  publishedTime={episode.publishedAtUtc}
  {schema}
/>

<div class="au-page">
  <a href="/podcasts/{podcast.slug}" class="ad-back">Back to {podcast.title}</a>

  <div class="player-wrap">
    <PlayerPanel
      track={toTrack(episode)}
      {queue}
      image={episode.coverImageUrl || podcast.coverImageUrl}
      kicker="{podcast.title}{episode.episodeNumber ? ` · Episode ${episode.episodeNumber}` : ''}"
      byline="By {host}{dateText ? ` · ${dateText}` : ''}"
    >
      <svelte:fragment slot="actions">
        <LikeButton contentId={episode.id} contentType="PodcastEpisode" count={episode.likeCount || 0} isLiked={episode.isLiked || false} />
        <SaveButton contentId={episode.id} contentType="PodcastEpisode" isSaved={episode.isSaved || false} />
        <ShareButton title={episode.title} url="https://diraco.com/podcasts/{podcast.slug}/episodes/{episode.slug || episode.id}" />
      </svelte:fragment>
    </PlayerPanel>
  </div>

  <div class="ep-body">
    <div class="ep-main">
      <div class="tabs" role="tablist">
        <button type="button" role="tab" aria-selected={activeTab === 'notes'} class:active={activeTab === 'notes'} on:click={() => (activeTab = 'notes')}>Episode notes</button>
        {#if episode.transcript || episode.transcriptText}
          <button type="button" role="tab" aria-selected={activeTab === 'transcript'} class:active={activeTab === 'transcript'} on:click={() => (activeTab = 'transcript')}>Transcript</button>
        {/if}
      </div>

      <div class="tab-pane">
        {#if activeTab === 'notes'}
          <p class="text">{episode.description || 'No show notes provided for this episode.'}</p>
        {:else}
          <p class="text">{episode.transcript || episode.transcriptText}</p>
        {/if}
      </div>

      <CommentSection contentId={episode.id} contentType="PodcastEpisode" comments={data.comments} />
    </div>

    {#if more.length}
      <aside aria-labelledby="next-h">
        <div class="au-section-head">
          <h2 class="au-section-title" id="next-h">Up next</h2>
          <a class="au-see-all" href="/podcasts/{podcast.slug}">See all</a>
        </div>
        <ul class="au-list one">
          {#each more as ep}
            {@const on = $playerStore.isPlaying && $playerStore.currentTrack?.id === ep.id}
            <li class="au-row">
              <div class="au-row-art"><CoverArt title={ep.title} image={ep.coverImageUrl || podcast.coverImageUrl} /></div>
              <div class="au-row-main">
                <h3 class="au-row-title"><a href="/podcasts/{podcast.slug}/episodes/{ep.slug || ep.id}">{ep.title}</a></h3>
                <p class="au-meta">{#if ep.episodeNumber}<span>Ep. {ep.episodeNumber}</span><span class="sep"></span>{/if}<span>{minutes(ep.durationSeconds)}</span></p>
              </div>
              <button type="button" class="au-round sm" class:ghost={!on} on:click={() => playOther(ep)} aria-label={on ? `Pause ${ep.title}` : `Play ${ep.title}`}>
                {#if on}
                  <svg viewBox="0 0 24 24" fill="currentColor"><rect x="6.5" y="5" width="3.8" height="14" rx="1" /><rect x="13.7" y="5" width="3.8" height="14" rx="1" /></svg>
                {:else}
                  <svg viewBox="0 0 24 24" fill="currentColor"><path d="M8 5v14l11-7z" /></svg>
                {/if}
              </button>
            </li>
          {/each}
        </ul>
      </aside>
    {/if}
  </div>
</div>

<style>
  .player-wrap {
    margin-top: 1rem;
  }

  .ep-body {
    display: grid;
    grid-template-columns: minmax(0, 1fr) minmax(0, 24rem);
    gap: 3rem;
    margin-top: 3rem;
  }

  .tabs {
    display: flex;
    gap: 1.5rem;
    border-bottom: 1px solid var(--ad-line);
  }

  .tabs button {
    padding: 0 0 0.75rem;
    border: 0;
    border-bottom: 3px solid transparent;
    background: none;
    font-family: var(--ad-heading-font);
    font-size: 1rem;
    font-weight: 700;
    color: var(--ad-muted);
    cursor: pointer;
  }

  .tabs button.active {
    color: var(--ad-navy);
    border-bottom-color: var(--ad-palm);
  }

  .tab-pane {
    padding: 1.25rem 0 2rem;
  }

  .text {
    margin: 0;
    white-space: pre-line;
    font-size: 1rem;
    line-height: 1.75;
    color: var(--ad-text);
  }

  .au-list.one {
    grid-template-columns: minmax(0, 1fr);
  }

  @media (max-width: 900px) {
    .ep-body {
      grid-template-columns: minmax(0, 1fr);
      gap: 2rem;
      margin-top: 2rem;
    }
  }
</style>
