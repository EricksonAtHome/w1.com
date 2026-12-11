<script lang="ts">
  import { page } from '$app/stores';
  import SeoHead from '$components/common/SeoHead.svelte';
  import EmptyState from '$components/common/EmptyState.svelte';
  import CoverArt from '$components/audio/CoverArt.svelte';
  import Waveform from '$components/audio/Waveform.svelte';
  import { playbackController, playerStore } from '$lib/stores/player';
  import type { RadioStation } from '@arabicdiraco/sdk';

  export let data;

  $: stations = (data.stations ?? []) as RadioStation[];
  $: q = ($page.url.searchParams.get('q') ?? '').trim();
  $: genre = $page.url.searchParams.get('genre') ?? '';
  $: genres = [...new Set(stations.map((s) => s.genre).filter(Boolean))] as string[];
  $: shown = stations.filter(
    (s) =>
      (!genre || s.genre === genre) &&
      (!q || `${s.name} ${s.genre ?? ''} ${s.currentProgram ?? ''} ${s.description ?? ''}`.toLowerCase().includes(q.toLowerCase()))
  );
  $: playingId = $playerStore.currentTrack?.type === 'radio' ? $playerStore.currentTrack.id : null;
  $: featured = !q && !genre ? stations.find((s) => s.id === playingId) ?? [...stations].sort((a, b) => (b.listenerCount ?? 0) - (a.listenerCount ?? 0))[0] : undefined;

  function isOn(s: RadioStation): boolean {
    return $playerStore.isPlaying && $playerStore.currentTrack?.id === s.id;
  }

  function tuneIn(station: RadioStation) {
    if ($playerStore.currentTrack?.id === station.id) {
      playbackController.togglePlay();
      return;
    }
    playbackController.playTrack({
      id: station.id,
      title: station.name,
      creator: station.currentProgram || station.nowPlayingTrack || 'Arabic Diraco Radio',
      artworkUrl: station.logoUrl,
      streamUrl: station.streamUrl,
      type: 'radio',
      durationSeconds: 0
    });
  }

  function listeners(n: number): string {
    return n >= 1000 ? `${(n / 1000).toFixed(1).replace(/\.0$/, '')}k` : `${n}`;
  }

  const tones = [4, 1, 2, 3, 0];
</script>

<SeoHead
  title="Live Radio Broadcasts — Arabic Diraco"
  description="Tune in to live 24/7 radio stations broadcasting global news, cultural analysis, ambient sound, and independent music."
/>

<div class="au-page">
  <header class="au-hero">
    <div>
      <img class="live-badge" src="/badges/live-radio.svg" alt="" width="180" height="40" />
      <p class="au-hero-small">Tune in to</p>
      <h1 class="au-hero-big">LIVE RADIO</h1>
    </div>

  </header>

  {#if featured}
    {@const on = isOn(featured)}
    <section class="onair" aria-label="On air now">
      <div class="onair-art"><CoverArt title={featured.name} image={featured.logoUrl} round /></div>
      <div class="onair-main">
        <p class="onair-kicker">
          <span class="live"><span class="dot"></span>LIVE</span>
          <span>{listeners(featured.listenerCount ?? 0)} listening</span>
        </p>
        <h2 class="onair-name"><a href="/radio/{featured.slug}">{featured.name}</a></h2>
        {#if featured.currentProgram}<p class="onair-program">{featured.currentProgram}</p>{/if}
        {#if featured.nowPlayingTrack}<p class="onair-now">Now playing: {featured.nowPlayingTrack}</p>{/if}
        <div class="onair-play">
          <button type="button" class="au-round" on:click={() => tuneIn(featured)} aria-label={on ? 'Pause' : `Tune in to ${featured.name}`}>
            {#if on}
              <svg viewBox="0 0 24 24" fill="currentColor"><rect x="6.5" y="5" width="3.8" height="14" rx="1" /><rect x="13.7" y="5" width="3.8" height="14" rx="1" /></svg>
            {:else}
              <svg viewBox="0 0 24 24" fill="currentColor"><path d="M8 5.5v13a1 1 0 0 0 1.5.86l10.2-6.5a1 1 0 0 0 0-1.72L9.5 4.64A1 1 0 0 0 8 5.5z" /></svg>
            {/if}
          </button>
          <div class="onair-wave"><Waveform seed={featured.id} animated={on} bars={48} /></div>
        </div>
      </div>
    </section>
  {/if}

  {#if genres.length > 1}
    <section class="au-section" aria-labelledby="genre-h">
      <div class="au-section-head">
        <h2 class="au-section-title" id="genre-h">Genres</h2>
        {#if genre || q}<a class="au-see-all" href="/radio">All stations</a>{/if}
      </div>
      <div class="genres">
        {#each genres as g, i}
          <a class="genre" class:active={genre === g} href="/radio?genre={encodeURIComponent(g)}">
            <CoverArt title={g} tone={tones[i % tones.length]}>
              <svg slot="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round"><circle cx="12" cy="12" r="2" /><path d="M16.2 7.8a6 6 0 0 1 0 8.5M7.8 16.2a6 6 0 0 1 0-8.5M19 5a10 10 0 0 1 0 14M5 19A10 10 0 0 1 5 5" /></svg>
            </CoverArt>
            <span class="genre-name">{g}</span>
            <span class="genre-count">{stations.filter((s) => s.genre === g).length} on air</span>
          </a>
        {/each}
      </div>
    </section>
  {/if}

  <section class="au-section" aria-labelledby="st-h">
    <div class="au-section-head">
      <h2 class="au-section-title" id="st-h">
        {#if q}Results for “{q}”{:else if genre}{genre} stations{:else}All stations{/if}
      </h2>
    </div>

    {#if shown.length}
      <ul class="au-list">
        {#each shown as s}
          {@const on = isOn(s)}
          <li class="au-row" class:on>
            <div class="au-row-art"><CoverArt title={s.name} image={s.logoUrl} /></div>
            <div class="au-row-main">
              <h3 class="au-row-title"><a href="/radio/{s.slug}">{s.name}</a></h3>
              <p class="au-meta">
                <span class="live sm"><span class="dot"></span>LIVE</span>
                {#if s.currentProgram}<span class="prog">{s.currentProgram}</span><span class="sep"></span>{/if}
                <span>{listeners(s.listenerCount ?? 0)} listening</span>
              </p>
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
    {:else}
      <EmptyState
        title="No Broadcasts Available"
        description={q || genre ? 'No station matches this search.' : 'There are currently no active radio stations broadcasting on Arabic Diraco.'}
      />
    {/if}
  </section>
</div>

<style>
  .live-badge {
    display: block;
    height: 2rem;
    width: auto;
    margin-bottom: 1rem;
  }

  .onair {
    display: grid;
    grid-template-columns: 15rem minmax(0, 1fr);
    gap: 2.5rem;
    align-items: center;
    padding: 2rem 2.25rem;
    border-radius: 1rem;
    background: var(--ad-band);
  }

  .onair-kicker {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    margin: 0;
    font-size: 0.875rem;
    color: var(--ad-muted);
  }

  .live {
    display: inline-flex;
    align-items: center;
    gap: 0.375rem;
    padding: 0.25rem 0.5rem;
    border-radius: 0.375rem;
    background: #d92d20;
    color: #ffffff;
    font-size: 0.75rem;
    font-weight: 800;
    letter-spacing: 0.06em;
  }

  .live .dot {
    width: 0.4375rem;
    height: 0.4375rem;
    border-radius: 50%;
    background: #ffffff;
  }

  .live.sm {
    padding: 0.125rem 0.375rem;
    font-size: 0.6875rem;
  }

  .live.sm .dot {
    width: 0.3125rem;
    height: 0.3125rem;
  }

  .onair-name {
    margin: 0.75rem 0 0;
    font-family: var(--ad-heading-font);
    font-size: clamp(1.625rem, 3vw, 2.25rem);
    font-weight: 800;
    color: var(--ad-navy);
  }

  .onair-name a {
    color: inherit;
    text-decoration: none;
  }

  .onair-program {
    margin: 0.375rem 0 0;
    font-size: 1.0625rem;
    font-weight: 600;
    color: var(--ad-text);
  }

  .onair-now {
    margin: 0.25rem 0 0;
    font-size: 0.9375rem;
    color: var(--ad-muted);
  }

  .onair-play {
    display: flex;
    align-items: center;
    gap: 1.25rem;
    margin-top: 1.5rem;
  }

  .onair-wave {
    flex: 1;
    min-width: 0;
  }

  .genres {
    display: grid;
    grid-template-columns: repeat(5, minmax(0, 1fr));
    gap: 1.25rem;
  }

  .genre {
    display: flex;
    flex-direction: column;
    color: inherit;
    text-decoration: none;
  }

  .genre :global(.cover) {
    transition: transform 0.2s ease, box-shadow 0.2s ease;
  }

  .genre:hover :global(.cover),
  .genre.active :global(.cover) {
    transform: translateY(-3px);
    box-shadow: 0 10px 24px rgba(16, 18, 24, 0.14);
  }

  .genre.active :global(.cover) {
    outline: 3px solid var(--ad-palm);
    outline-offset: 2px;
  }

  .genre-name {
    margin-top: 0.75rem;
    font-family: var(--ad-heading-font);
    font-size: 1rem;
    font-weight: 700;
    color: var(--ad-navy);
  }

  .genre-count {
    font-size: 0.8125rem;
    color: var(--ad-muted);
  }

  .prog {
    min-width: 0;
    overflow: hidden;
    white-space: nowrap;
    text-overflow: ellipsis;
  }

  .au-row.on {
    background: var(--ad-band);
  }

  @media (max-width: 900px) {
    .genres {
      display: flex;
      overflow-x: auto;
      scrollbar-width: none;
      margin: 0 -1.25rem;
      padding: 0.25rem 1.25rem 0.75rem;
    }

    .genre {
      flex: 0 0 8.5rem;
    }
  }

  @media (max-width: 640px) {
    .onair {
      grid-template-columns: minmax(0, 1fr);
      gap: 1.25rem;
      padding: 1.5rem 1.25rem;
      margin-inline: -1.25rem;
      border-radius: 0;
    }

    .onair-art {
      width: 9rem;
    }
  }
</style>
