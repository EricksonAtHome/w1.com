<script lang="ts">
  import { playbackController, playerStore, type PlayableTrack } from '$lib/stores/player';

  export let id: string | undefined = undefined;
  export let title: string | undefined = undefined;
  export let creator: string | undefined = undefined;
  export let artworkUrl: string | undefined = undefined;
  export let type: 'podcast' | 'audio' | 'radio' | 'book' | string = 'audio';
  export let href: string | undefined = undefined;
  export let streamUrl: string | undefined = undefined;
  export let durationSeconds: number = 0;
  export let badge: string | undefined = undefined;
  export let variant: 'card' | 'bare' = 'card';

  export let track: PlayableTrack | undefined = undefined;
  export let queue: PlayableTrack[] | undefined = undefined;

  $: resolvedId = id || track?.id || '';
  $: resolvedTitle = title || track?.title || '';
  $: resolvedCreator = creator || track?.creator || '';
  $: resolvedArtwork = artworkUrl || track?.artworkUrl;
  $: resolvedType = (type || track?.type || 'audio') as 'podcast' | 'audio' | 'radio' | 'book';
  $: resolvedHref = href || (
    resolvedType === 'book' ? `/books/${resolvedId}` :
    resolvedType === 'podcast' ? `/podcasts/${resolvedId}` :
    resolvedType === 'radio' ? `/radio/${resolvedId}` :
    `/audio/${resolvedId}`
  );
  $: resolvedDuration = durationSeconds || track?.durationSeconds || 0;
  $: resolvedStreamUrl = streamUrl || track?.streamUrl || (
    resolvedType === 'audio' ? `/api/v1/audio/${resolvedId}/stream` :
    resolvedType === 'podcast' ? `/api/v1/episodes/${resolvedId}/audio` :
    ''
  );

  $: isCurrent = $playerStore.currentTrack?.id === resolvedId;
  $: isPlaying = isCurrent && $playerStore.isPlaying;
  $: isPlayable = resolvedType !== 'book' && (resolvedStreamUrl || track);

  function handlePlayClick(e: Event) {
    e.preventDefault();
    e.stopPropagation();
    if (!isPlayable) return;

    if (isCurrent) {
      playbackController.togglePlay();
    } else {
      const playable: PlayableTrack = track || {
        id: resolvedId,
        title: resolvedTitle,
        creator: resolvedCreator,
        artworkUrl: resolvedArtwork,
        streamUrl: resolvedStreamUrl,
        type: resolvedType === 'radio' ? 'radio' : resolvedType === 'podcast' ? 'podcast' : 'audio',
        durationSeconds: resolvedDuration
      };
      playbackController.playTrack(playable, queue);
    }
  }

  function formatDuration(secs: number): string {
    if (!secs || isNaN(secs)) return '';
    const m = Math.floor(secs / 60);
    const s = Math.floor(secs % 60);
    return `${m}:${s.toString().padStart(2, '0')}`;
  }
</script>

<div class="media-card" class:playing={isPlaying} class:bare={variant === 'bare'}>
  <div class="media-artwork-wrapper">
    <a href={resolvedHref} class="artwork-link" tabindex="-1" aria-hidden="true">
      {#if resolvedArtwork}
        <img src={resolvedArtwork} alt="" class="media-artwork" loading="lazy" />
      {:else}
        <div class="media-artwork-fallback">
          <svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
            <path d="M9 18V5l12-2v13" />
            <circle cx="6" cy="18" r="3" />
            <circle cx="18" cy="16" r="3" />
          </svg>
        </div>
      {/if}
    </a>

    {#if badge}
      <span class="card-badge">{badge}</span>
    {/if}

    {#if isPlayable}
      <!-- Instant Play Overlay Button -->
      <button
        type="button"
        class="play-overlay-btn"
        on:click={handlePlayClick}
        aria-label={isPlaying ? `Pause ${resolvedTitle}` : `Play ${resolvedTitle}`}
      >
        {#if isPlaying}
          <svg width="20" height="20" viewBox="0 0 24 24" fill="currentColor">
            <rect x="6" y="4" width="4" height="16" rx="1" />
            <rect x="14" y="4" width="4" height="16" rx="1" />
          </svg>
        {:else}
          <svg width="20" height="20" viewBox="0 0 24 24" fill="currentColor">
            <polygon points="5 3 19 12 5 21 5 3" />
          </svg>
        {/if}
      </button>
    {/if}
  </div>

  <div class="media-details">
    <h4 class="media-title">
      <a href={resolvedHref} title={resolvedTitle}>{resolvedTitle}</a>
    </h4>
    <div class="media-meta">
      <span class="media-creator">{resolvedCreator}</span>
      {#if resolvedDuration > 0}
        <span class="media-dot">•</span>
        <span class="media-duration">{formatDuration(resolvedDuration)}</span>
      {/if}
    </div>
  </div>
</div>

<style>
  .media-card {
    display: flex;
    flex-direction: column;
    gap: 0.75rem;
    padding: 0.85rem;
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-lg);
    transition: box-shadow 0.15s ease;
  }

  .media-card:hover {
    box-shadow: var(--shadow-md);
  }

  .media-card.bare {
    padding: 0;
    background: transparent;
    border: none;
    border-radius: 0;
  }

  .media-card.bare:hover {
    box-shadow: none;
  }

  .media-card.bare .media-artwork-wrapper {
    border-radius: 10px;
  }

  .media-card.bare .media-title {
    white-space: normal;
    display: -webkit-box;
    -webkit-line-clamp: 2;
    line-clamp: 2;
    -webkit-box-orient: vertical;
  }

  .media-artwork-wrapper {
    position: relative;
    width: 100%;
    aspect-ratio: 1 / 1;
    border-radius: var(--radius-md);
    overflow: hidden;
    background: var(--bg-tertiary);
  }

  .artwork-link {
    display: block;
    width: 100%;
    height: 100%;
  }

  .media-artwork {
    width: 100%;
    height: 100%;
    object-fit: cover;
    transition: transform 0.2s ease;
  }

  .media-card:hover .media-artwork {
    transform: scale(1.03);
  }

  .media-artwork-fallback {
    width: 100%;
    height: 100%;
    display: flex;
    align-items: center;
    justify-content: center;
    color: var(--text-muted);
  }

  .card-badge {
    position: absolute;
    top: 0.5rem;
    left: 0.5rem;
    background: rgba(0, 0, 0, 0.75);
    color: #FFFFFF;
    font-size: 0.6875rem;
    font-weight: 700;
    text-transform: uppercase;
    padding: 0.2rem 0.5rem;
    border-radius: var(--radius-md);
    backdrop-filter: blur(4px);
  }

  .play-overlay-btn {
    position: absolute;
    bottom: 0.6rem;
    right: 0.6rem;
    width: 40px;
    height: 40px;
    border-radius: 50%;
    background: var(--accent);
    color: #FFFFFF;
    display: flex;
    align-items: center;
    justify-content: center;
    box-shadow: var(--shadow-md);
    opacity: 0;
    transform: translateY(6px);
    transition: all 0.2s ease;
  }

  .media-card:hover .play-overlay-btn, .media-card.playing .play-overlay-btn {
    opacity: 1;
    transform: translateY(0);
  }

  .media-title {
    font-size: 0.9375rem;
    font-weight: 600;
    color: var(--text-primary);
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  .media-title a:hover {
    color: var(--accent);
  }

  .media-meta {
    display: flex;
    align-items: center;
    gap: 0.35rem;
    font-size: 0.75rem;
    color: var(--text-secondary);
  }

  .media-creator {
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
</style>
