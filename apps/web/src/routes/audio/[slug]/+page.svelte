<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import LikeButton from '$components/social/LikeButton.svelte';
  import SaveButton from '$components/social/SaveButton.svelte';
  import ShareButton from '$components/social/ShareButton.svelte';
  import CommentSection from '$components/social/CommentSection.svelte';
  import { playbackController, playerStore } from '$lib/stores/player';

  export let data;

  $: track = data.track;
  $: isPlaying = $playerStore.isPlaying && $playerStore.currentTrack?.id === track.id;

  function formatDuration(seconds: number): string {
    if (!seconds) return '0:00';
    const m = Math.floor(seconds / 60);
    const s = Math.floor(seconds % 60);
    return `${m}:${s.toString().padStart(2, '0')}`;
  }

  function handlePlay() {
    if (isPlaying) {
      playbackController.togglePlay();
    } else {
      playbackController.playTrack({
        id: track.id,
        title: track.title,
        creator: track.artist || track.creator?.displayName || 'Arabic Diraco Artist',
        artworkUrl: track.coverImageUrl,
        streamUrl: track.streamUrl || `/api/v1/audio/${track.id}/stream`,
        type: 'audio',
        durationSeconds: track.durationSeconds || 0
      });
    }
  }
</script>

<SeoHead
  title="{track.title} — {track.artist || 'Arabic Diraco Audio'}"
  description="{track.title} by {track.artist || 'Arabic Diraco Artist'}. Stream in studio-quality sound on Arabic Diraco."
  image={track.coverImageUrl}
  type="music.song"
/>

<div class="ad-band ad-band--detail">
  <div class="ad-band-inner">
    <a href="/audio" class="ad-back">Back to Audio</a>
    <header class="track-hero">
      <div class="track-art-box">
        <img
          src={track.coverImageUrl || '/favicon.svg'}
          alt={track.title}
          class="track-art"
        />
      </div>

      <div class="track-meta-content">
        {#if track.genre}
          <span class="track-genre">{track.genre}</span>
        {/if}

        <h1 class="track-title">{track.title}</h1>

        <p class="track-artist">
          by <strong>{track.artist || track.creator?.displayName || 'Arabic Diraco Artist'}</strong>
        </p>

        <div class="track-stats">
          <span>{formatDuration(track.durationSeconds)} duration</span>
          {#if track.playCount}
            <span>• {track.playCount.toLocaleString()} plays</span>
          {/if}
        </div>

        <div class="action-row">
          <button
            type="button"
            class="play-track-btn"
            on:click={handlePlay}
            aria-label={isPlaying ? 'Pause track' : 'Play track'}
          >
            {#if isPlaying}
              <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
                <rect x="6" y="4" width="4" height="16" />
                <rect x="14" y="4" width="4" height="16" />
              </svg>
              <span>Pause</span>
            {:else}
              <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
                <polygon points="5 3 19 12 5 21 5 3" />
              </svg>
              <span>Play Track</span>
            {/if}
          </button>

          <div class="social-bar">
            <LikeButton
              contentId={track.id}
              contentType="AudioTrack"
              count={track.likeCount || 0}
              isLiked={track.isLiked || false}
            />
            <SaveButton
              contentId={track.id}
              contentType="AudioTrack"
              isSaved={track.isSaved || false}
            />
            <ShareButton
              title={track.title}
              url="https://diraco.com/audio/{track.id}"
            />
          </div>
        </div>
      </div>
    </header>
  </div>
</div>

<div class="container track-page">
  <!-- Track Description / Liner Notes -->
  {#if track.description}
    <section class="description-section">
      <h2 class="section-heading">Liner Notes</h2>
      <p class="description-text">{track.description}</p>
    </section>
  {/if}

  <!-- Comments -->
  <CommentSection
    contentId={track.id}
    contentType="AudioTrack"
    comments={data.comments}
  />
</div>

<style>
  .track-page {
    max-width: 860px;
    padding-top: 1.5rem;
    padding-bottom: 5rem;
  }

  .track-hero {
    display: flex;
    flex-direction: column;
    gap: 2rem;
    margin-bottom: 3rem;
    padding: 2rem;
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-xl);
  }

  @media (min-width: 640px) {
    .track-hero {
      flex-direction: row;
      align-items: center;
      gap: 2.5rem;
    }
  }

  .track-art-box {
    width: 200px;
    height: 200px;
    flex-shrink: 0;
    border-radius: var(--radius-lg);
    overflow: hidden;
    background: var(--bg-secondary);
    box-shadow: var(--shadow-lg);
  }

  .track-art {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  /* Phones: large square cover in the middle, like a music app */
  @media (max-width: 639px) {
    .track-art-box {
      width: min(78vw, 300px);
      height: auto;
      aspect-ratio: 1;
      margin: 0.5rem auto 0;
      border-radius: 12px;
      box-shadow: 0 12px 32px rgba(16, 18, 24, 0.22), 0 2px 6px rgba(16, 18, 24, 0.12);
    }
  }

  .track-meta-content {
    display: flex;
    flex-direction: column;
    gap: 0.5rem;
    flex: 1;
  }

  .track-genre {
    font-size: 0.75rem;
    font-weight: 700;
    text-transform: uppercase;
    color: var(--accent);
    letter-spacing: 0.05em;
  }

  .track-title {
    font-size: 2rem;
    font-weight: 900;
    color: var(--text-primary);
    line-height: 1.2;
    letter-spacing: -0.02em;
  }

  .track-artist {
    font-size: 1.0625rem;
    color: var(--text-secondary);
  }

  .track-stats {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    font-size: 0.8125rem;
    color: var(--text-muted);
  }

  .action-row {
    display: flex;
    align-items: center;
    flex-wrap: wrap;
    gap: 1rem;
    margin-top: 0.75rem;
  }

  .play-track-btn {
    display: inline-flex;
    align-items: center;
    gap: 0.6rem;
    padding: 0.75rem 1.75rem;
    background: var(--accent);
    color: #FFFFFF;
    font-weight: 700;
    font-size: 0.9375rem;
    border-radius: var(--radius-md);
    transition: transform 0.15s ease, background 0.15s ease;
  }

  .play-track-btn:hover {
    transform: scale(1.02);
    background: var(--accent-hover);
  }

  .social-bar {
    display: flex;
    align-items: center;
    gap: 0.5rem;
  }

  .description-section {
    margin: 3rem 0;
    padding-top: 2rem;
    border-top: 1px solid var(--border-color);
  }

  .section-heading {
    font-size: 1.25rem;
    font-weight: 800;
    color: var(--text-primary);
    margin-bottom: 1rem;
  }

  .description-text {
    font-size: 1.0625rem;
    line-height: 1.7;
    color: var(--text-secondary);
    white-space: pre-line;
  }
</style>
