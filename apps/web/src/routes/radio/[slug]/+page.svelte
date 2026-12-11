<script lang="ts">
  import { onMount, onDestroy } from 'svelte';
  import SeoHead from '$components/common/SeoHead.svelte';
  import ShareButton from '$components/social/ShareButton.svelte';
  import CoverArt from '$components/audio/CoverArt.svelte';
  import PlayerPanel from '$components/audio/PlayerPanel.svelte';
  import { createRadioHub } from '$lib/services/signalr';
  import { playbackController, playerStore, type PlayableTrack } from '$lib/stores/player';
  import type { RadioStation } from '@arabicdiraco/sdk';

  export let data;

  $: station = data.station;

  // Reactive `station` is not set yet while the component starts, so read the initial values from data.
  let liveListeners = data.station.listenerCount || 0;
  let currentTrackTitle = data.station.nowPlayingTrack || '';
  let currentArtist = '';
  let hubClient: ReturnType<typeof createRadioHub> = null;

  onMount(() => {
    hubClient = createRadioHub({
      onNowPlaying: (event) => {
        if (event.stationId === station.id) {
          currentTrackTitle = event.trackTitle;
          currentArtist = event.artistName || '';
        }
      },
      onListenerCount: (stationId, count) => {
        if (stationId === station.id) liveListeners = count;
      }
    });
    hubClient?.joinStation(station.id);
  });

  onDestroy(() => {
    if (hubClient) {
      hubClient.leaveStation(station.id);
      hubClient.disconnect();
    }
  });

  $: nowPlaying = currentArtist ? `${currentArtist} — ${currentTrackTitle}` : currentTrackTitle;
  $: track = {
    id: station.id,
    title: station.name,
    creator: nowPlaying || station.currentProgram || 'Arabic Diraco Radio',
    artworkUrl: station.logoUrl,
    streamUrl: station.streamUrl,
    type: 'radio',
    durationSeconds: 0
  } satisfies PlayableTrack;

  function tuneIn(s: RadioStation) {
    if ($playerStore.currentTrack?.id === s.id) return playbackController.togglePlay();
    playbackController.playTrack({
      id: s.id,
      title: s.name,
      creator: s.currentProgram || s.nowPlayingTrack || 'Arabic Diraco Radio',
      artworkUrl: s.logoUrl,
      streamUrl: s.streamUrl,
      type: 'radio',
      durationSeconds: 0
    });
  }

  function listeners(n: number): string {
    return n >= 1000 ? `${(n / 1000).toFixed(1).replace(/\.0$/, '')}k` : `${n}`;
  }
</script>

<SeoHead
  title="{station.name} — Live Arabic Diraco Radio"
  description="Listen live to {station.name}. {station.description || 'Broadcasting 24/7 in real-time audio.'}"
  image={station.logoUrl}
  type="website"
/>

<div class="au-page">
  <a href="/radio" class="ad-back">Back to Radio</a>

  <div class="player-wrap">
    <PlayerPanel
      {track}
      live
      image={station.logoUrl}
      kicker={[station.genre, `${listeners(liveListeners)} listening`].filter(Boolean).join(' · ')}
      byline={station.currentProgram || ''}
    >
      <svelte:fragment slot="actions">
        <ShareButton title={station.name} url="https://diraco.com/radio/{station.slug}" />
      </svelte:fragment>
    </PlayerPanel>
  </div>

  <div class="station-body">
    <section class="about">
      {#if nowPlaying}
        <p class="now"><span class="now-label">Now playing</span>{nowPlaying}</p>
      {/if}
      {#if station.description}
        <h2 class="au-section-title">About this station</h2>
        <p class="desc">{station.description}</p>
      {/if}
    </section>

    {#if data.others.length}
      <section aria-labelledby="more-h">
        <div class="au-section-head">
          <h2 class="au-section-title" id="more-h">More stations</h2>
          <a class="au-see-all" href="/radio">See all</a>
        </div>
        <ul class="au-list one">
          {#each data.others as s}
            {@const on = $playerStore.isPlaying && $playerStore.currentTrack?.id === s.id}
            <li class="au-row">
              <div class="au-row-art"><CoverArt title={s.name} image={s.logoUrl} /></div>
              <div class="au-row-main">
                <h3 class="au-row-title"><a href="/radio/{s.slug}">{s.name}</a></h3>
                <p class="au-meta"><span>{s.currentProgram || s.genre || 'Live'}</span><span class="sep"></span><span>{listeners(s.listenerCount ?? 0)} listening</span></p>
              </div>
              <button type="button" class="au-round sm" class:ghost={!on} on:click={() => tuneIn(s)} aria-label={on ? `Pause ${s.name}` : `Tune in to ${s.name}`}>
                {#if on}
                  <svg viewBox="0 0 24 24" fill="currentColor"><rect x="6.5" y="5" width="3.8" height="14" rx="1" /><rect x="13.7" y="5" width="3.8" height="14" rx="1" /></svg>
                {:else}
                  <svg viewBox="0 0 24 24" fill="currentColor"><path d="M8 5v14l11-7z" /></svg>
                {/if}
              </button>
            </li>
          {/each}
        </ul>
      </section>
    {/if}
  </div>
</div>

<style>
  .player-wrap {
    margin-top: 1rem;
  }

  .station-body {
    display: grid;
    grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
    gap: 3rem;
    margin-top: 3rem;
  }

  .now {
    margin: 0 0 2rem;
    padding: 1rem 1.25rem;
    border-radius: 0.75rem;
    background: var(--ad-band);
    font-size: 1rem;
    font-weight: 600;
    color: var(--ad-navy);
  }

  .now-label {
    display: block;
    margin-bottom: 0.25rem;
    font-size: 0.75rem;
    font-weight: 600;
    letter-spacing: 0.06em;
    text-transform: uppercase;
    color: var(--ad-muted);
  }

  .desc {
    margin: 0.75rem 0 0;
    font-size: 1rem;
    line-height: 1.7;
    color: var(--ad-text);
  }

  .au-list.one {
    grid-template-columns: minmax(0, 1fr);
  }

  @media (max-width: 860px) {
    .station-body {
      grid-template-columns: minmax(0, 1fr);
      gap: 2rem;
      margin-top: 2rem;
    }
  }
</style>
