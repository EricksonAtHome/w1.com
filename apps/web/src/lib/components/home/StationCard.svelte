<script lang="ts">
  import { playbackController } from '$lib/stores/player';
  import type { RadioStation } from '@arabicdiraco/sdk';

  export let station: RadioStation;
</script>

<div class="station-card">
  <div class="station-top">
    <div class="station-badge">
      <span class="pulse-dot"></span> LIVE
    </div>
    <span class="station-listeners">{station.listenerCount || 0} listening</span>
  </div>
  <div class="station-body">
    <h3 class="station-name"><a href="/radio/{station.slug}">{station.name}</a></h3>
    {#if station.genre}
      <span class="station-genre">{station.genre}</span>
    {/if}
    {#if station.currentProgram}
      <p class="station-program">{station.currentProgram}</p>
    {/if}
  </div>
  <button
    type="button"
    class="station-play-btn"
    on:click={() => playbackController.playTrack({
      id: station.id,
      title: station.name,
      creator: station.currentProgram || 'Arabic Diraco Radio',
      artworkUrl: station.logoUrl,
      streamUrl: station.streamUrl,
      type: 'radio',
      durationSeconds: 0
    })}
    aria-label="Tune in to {station.name}"
  >
    <svg width="18" height="18" viewBox="0 0 24 24" fill="currentColor">
      <polygon points="5 3 19 12 5 21 5 3" />
    </svg>
    <span>Listen live</span>
  </button>
</div>

<style>
  .station-card {
    background: var(--bg-card);
    border: 1px solid var(--border-subtle);
    border-radius: 12px;
    padding: 1.15rem;
    display: flex;
    flex-direction: column;
    justify-content: space-between;
    gap: 0.9rem;
  }

  .station-top {
    display: flex;
    justify-content: space-between;
    align-items: center;
  }

  .station-badge {
    display: inline-flex;
    align-items: center;
    gap: 0.4rem;
    background: var(--danger-subtle);
    color: var(--danger);
    font-weight: 700;
    font-size: 0.75rem;
    padding: 0.2rem 0.5rem;
    border-radius: var(--radius-md);
  }

  .pulse-dot {
    width: 6px;
    height: 6px;
    border-radius: 50%;
    background: var(--danger);
    animation: pulse 1.5s infinite;
  }

  @keyframes pulse {
    0% { transform: scale(0.95); opacity: 0.8; }
    50% { transform: scale(1.4); opacity: 1; }
    100% { transform: scale(0.95); opacity: 0.8; }
  }

  .station-listeners {
    font-size: 0.75rem;
    color: var(--text-muted);
  }

  .station-name {
    font-family: var(--font-serif);
    font-size: 1.2rem;
    font-weight: 500;
    letter-spacing: -0.02em;
    color: var(--ink);
  }

  .station-genre {
    font-size: 0.75rem;
    color: var(--navy);
    font-weight: 600;
  }

  .station-program {
    font-size: 0.875rem;
    color: var(--text-secondary);
    margin-top: 0.25rem;
  }

  .station-play-btn {
    display: flex;
    align-items: center;
    justify-content: center;
    gap: 0.5rem;
    width: 100%;
    padding: 0.6rem;
    border-radius: var(--radius-md);
    background: var(--bg-secondary);
    color: var(--text-primary);
    font-weight: 600;
    font-size: 0.875rem;
  }

  .station-play-btn:hover {
    background: var(--ad-palm);
    color: #ffffff;
  }
</style>
