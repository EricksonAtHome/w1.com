<script lang="ts">
  import { onMount } from 'svelte';
  import {
    playerStore,
    playbackController,
    registerAudioElement,
    onTimeUpdate,
    onEnded,
    onLoadedMetadata,
    onProgress,
    onError
  } from '$lib/stores/player';

  let audioElement: HTMLAudioElement;
  let isQueueOpen = false;
  let isSpeedMenuOpen = false;

  const speeds = [0.75, 1.0, 1.25, 1.5, 2.0];

  onMount(() => {
    if (audioElement) {
      registerAudioElement(audioElement);
    }
  });

  function formatTime(secs: number): string {
    if (isNaN(secs) || secs < 0) return '00:00';
    const h = Math.floor(secs / 3600);
    const m = Math.floor((secs % 3600) / 60);
    const s = Math.floor(secs % 60);

    if (h > 0) {
      return `${h}:${m.toString().padStart(2, '0')}:${s.toString().padStart(2, '0')}`;
    }
    return `${m.toString().padStart(2, '0')}:${s.toString().padStart(2, '0')}`;
  }

  function handleScrubberChange(e: Event) {
    const input = e.target as HTMLInputElement;
    playbackController.seek(parseFloat(input.value));
  }

  function handleVolumeChange(e: Event) {
    const input = e.target as HTMLInputElement;
    playbackController.setVolume(parseFloat(input.value));
  }
</script>

<!-- Hidden Native Audio DOM Element -->
<audio
  bind:this={audioElement}
  on:timeupdate={onTimeUpdate}
  on:ended={onEnded}
  on:loadedmetadata={onLoadedMetadata}
  on:progress={onProgress}
  on:error={onError}
  preload="auto"
></audio>

{#if $playerStore.currentTrack}
  <aside class="player-container" aria-label="Audio Player">
    <!-- Progress Scrubber Bar -->
    <div class="scrubber-bar">
      <input
        type="range"
        min="0"
        max={$playerStore.duration || 1}
        step="0.1"
        value={$playerStore.currentTime}
        on:input={handleScrubberChange}
        class="scrubber-input"
        aria-label="Seek time slider"
      />
      <div
        class="scrubber-fill"
        style="width: {($playerStore.duration > 0 ? ($playerStore.currentTime / $playerStore.duration) * 100 : 0)}%"
      ></div>
    </div>

    <div class="player-content container">
      <!-- Track Metadata -->
      <div class="track-info">
        {#if $playerStore.currentTrack.artworkUrl}
          <img src={$playerStore.currentTrack.artworkUrl} alt="" class="track-art" />
        {:else}
          <div class="track-art-fallback" aria-hidden="true">
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <path d="M9 18V5l12-2v13" />
              <circle cx="6" cy="18" r="3" />
              <circle cx="18" cy="16" r="3" />
            </svg>
          </div>
        {/if}
        <div class="track-text">
          <div class="track-title" title={$playerStore.currentTrack.title}>
            {$playerStore.currentTrack.title}
          </div>
          <div class="track-creator">
            {$playerStore.currentTrack.creator}
            {#if $playerStore.currentTrack.type === 'radio'}
              <span class="badge badge-live">LIVE</span>
            {/if}
          </div>
        </div>
      </div>

      <!-- Main Controls -->
      <div class="player-center">
        <div class="transport-controls">
          <!-- Shuffle -->
          <button
            type="button"
            class="control-btn subtle-btn"
            class:active={$playerStore.isShuffled}
            on:click={() => playbackController.toggleShuffle()}
            aria-label="Toggle Shuffle"
          >
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <path d="M16 3h5v5" />
              <path d="M4 20L21 3" />
              <path d="M21 16v5h-5" />
              <path d="M15 15l6 6" />
              <path d="M4 4l5 5" />
            </svg>
          </button>

          <!-- Skip Back 15s -->
          <button
            type="button"
            class="control-btn"
            on:click={() => playbackController.skip(-15)}
            aria-label="Skip backward 15 seconds"
          >
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <path d="M11 17l-5-5 5-5M18 17l-5-5 5-5" />
            </svg>
          </button>

          <!-- Play/Pause -->
          <button
            type="button"
            class="play-btn"
            on:click={() => playbackController.togglePlay()}
            aria-label={$playerStore.isPlaying ? 'Pause' : 'Play'}
          >
            {#if $playerStore.isLoading}
              <div class="play-spinner"></div>
            {:else if $playerStore.isPlaying}
              <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
                <rect x="6" y="4" width="4" height="16" rx="1" />
                <rect x="14" y="4" width="4" height="16" rx="1" />
              </svg>
            {:else}
              <svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor">
                <polygon points="5 3 19 12 5 21 5 3" />
              </svg>
            {/if}
          </button>

          <!-- Skip Forward 15s -->
          <button
            type="button"
            class="control-btn"
            on:click={() => playbackController.skip(15)}
            aria-label="Skip forward 15 seconds"
          >
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <path d="M13 17l5-5-5-5M6 17l5-5-5-5" />
            </svg>
          </button>

          <!-- Repeat -->
          <button
            type="button"
            class="control-btn subtle-btn"
            class:active={$playerStore.repeatMode !== 'off'}
            on:click={() => playbackController.toggleRepeat()}
            aria-label="Repeat mode: {$playerStore.repeatMode}"
          >
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <path d="m17 2 4 4-4 4" />
              <path d="M3 11v-1a4 4 0 0 1 4-4h14" />
              <path d="m7 22-4-4 4-4" />
              <path d="M21 13v1a4 4 0 0 1-4 4H3" />
            </svg>
            {#if $playerStore.repeatMode === 'one'}
              <span class="repeat-one-indicator">1</span>
            {/if}
          </button>
        </div>

        <!-- Timestamps -->
        <div class="time-display">
          <span>{formatTime($playerStore.currentTime)}</span>
          <span>/</span>
          <span>{formatTime($playerStore.duration)}</span>
        </div>
      </div>

      <!-- Right Controls: Speed, Volume, Queue -->
      <div class="player-right">
        <!-- Playback Speed -->
        <div class="speed-control">
          <button
            type="button"
            class="speed-btn"
            on:click={() => (isSpeedMenuOpen = !isSpeedMenuOpen)}
            aria-label="Playback speed: {$playerStore.playbackRate}x"
          >
            {$playerStore.playbackRate}x
          </button>
          {#if isSpeedMenuOpen}
            <div class="speed-menu">
              {#each speeds as s}
                <button
                  type="button"
                  class="speed-opt"
                  class:active={$playerStore.playbackRate === s}
                  on:click={() => {
                    playbackController.setPlaybackRate(s);
                    isSpeedMenuOpen = false;
                  }}
                >
                  {s}x
                </button>
              {/each}
            </div>
          {/if}
        </div>

        <!-- Volume -->
        <div class="volume-control">
          <button
            type="button"
            class="control-btn"
            on:click={() => playbackController.toggleMute()}
            aria-label={$playerStore.isMuted ? 'Unmute' : 'Mute'}
          >
            {#if $playerStore.isMuted || $playerStore.volume === 0}
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <path d="M11 5L6 9H2v6h4l5 4V5zM23 9l-6 6M17 9l6 6" />
              </svg>
            {:else if $playerStore.volume < 0.5}
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <path d="M11 5L6 9H2v6h4l5 4V5zM15.54 8.46a5 5 0 0 1 0 7.07" />
              </svg>
            {:else}
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <path d="M11 5L6 9H2v6h4l5 4V5zM19.07 4.93a10 10 0 0 1 0 14.14M15.54 8.46a5 5 0 0 1 0 7.07" />
              </svg>
            {/if}
          </button>
          <input
            type="range"
            min="0"
            max="1"
            step="0.05"
            value={$playerStore.isMuted ? 0 : $playerStore.volume}
            on:input={handleVolumeChange}
            class="volume-slider"
            aria-label="Volume slider"
          />
        </div>

        <!-- Queue Drawer Button -->
        <button
          type="button"
          class="queue-btn"
          class:active={isQueueOpen}
          on:click={() => (isQueueOpen = !isQueueOpen)}
          aria-label="Toggle Playback Queue ({$playerStore.queue.length} items)"
        >
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <line x1="8" y1="6" x2="21" y2="6" />
            <line x1="8" y1="12" x2="21" y2="12" />
            <line x1="8" y1="18" x2="21" y2="18" />
            <line x1="3" y1="6" x2="3.01" y2="6" />
            <line x1="3" y1="12" x2="3.01" y2="12" />
            <line x1="3" y1="18" x2="3.01" y2="18" />
          </svg>
          {#if $playerStore.queue.length > 0}
            <span class="queue-badge">{$playerStore.queue.length}</span>
          {/if}
        </button>
      </div>
    </div>

    <!-- Slide-Up Queue Drawer -->
    {#if isQueueOpen}
      <div class="queue-drawer">
        <div class="queue-header">
          <h4>Up Next ({$playerStore.queue.length})</h4>
          <button class="clear-btn" on:click={() => playbackController.clearQueue()}>Clear</button>
        </div>
        <div class="queue-list">
          {#each $playerStore.queue as item, idx}
            <div
              class="queue-item"
              class:current-playing={idx === $playerStore.queueIndex}
              on:click={() => playbackController.playTrack(item)}
              on:keydown={(e) => {
                if (e.key === 'Enter' || e.key === ' ') {
                  e.preventDefault();
                  playbackController.playTrack(item);
                }
              }}
              role="button"
              tabindex="0"
            >
              <div class="queue-item-idx">{idx + 1}</div>
              <div class="queue-item-text">
                <div class="queue-item-title">{item.title}</div>
                <div class="queue-item-creator">{item.creator}</div>
              </div>
              <button
                type="button"
                class="queue-remove"
                on:click|stopPropagation={() => playbackController.removeFromQueue(idx)}
                aria-label="Remove track from queue"
              >
                &times;
              </button>
            </div>
          {/each}
        </div>
      </div>
    {/if}
  </aside>
{/if}

<style>
  .player-container {
    position: fixed;
    bottom: 0;
    left: 0;
    right: 0;
    height: var(--player-height);
    background: var(--bg-player);
    border-top: 1px solid var(--border-color);
    box-shadow: var(--shadow-player);
    z-index: 95;
    backdrop-filter: blur(16px);
    -webkit-backdrop-filter: blur(16px);
  }

  .scrubber-bar {
    position: absolute;
    top: -3px;
    left: 0;
    right: 0;
    height: 4px;
    background: var(--border-subtle);
    cursor: pointer;
  }

  .scrubber-bar:hover {
    height: 6px;
    top: -5px;
  }

  .scrubber-input {
    position: absolute;
    top: 0;
    left: 0;
    width: 100%;
    height: 100%;
    opacity: 0;
    cursor: pointer;
    z-index: 2;
  }

  .scrubber-fill {
    position: absolute;
    top: 0;
    left: 0;
    height: 100%;
    background: var(--accent);
    pointer-events: none;
  }

  .player-content {
    height: 100%;
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 1.5rem;
  }

  .track-info {
    display: flex;
    align-items: center;
    gap: 0.85rem;
    min-width: 200px;
    max-width: 320px;
  }

  .track-art {
    width: 46px;
    height: 46px;
    border-radius: var(--radius-sm);
    object-fit: cover;
    flex-shrink: 0;
  }

  .track-art-fallback {
    width: 46px;
    height: 46px;
    border-radius: var(--radius-sm);
    background: var(--bg-tertiary);
    color: var(--text-muted);
    display: flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
  }

  .track-text {
    overflow: hidden;
  }

  .track-title {
    font-size: 0.875rem;
    font-weight: 600;
    color: var(--text-primary);
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  .track-creator {
    font-size: 0.75rem;
    color: var(--text-muted);
    display: flex;
    align-items: center;
    gap: 0.4rem;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  .player-center {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 0.2rem;
  }

  .transport-controls {
    display: flex;
    align-items: center;
    gap: 0.75rem;
  }

  .control-btn {
    width: 32px;
    height: 32px;
    display: flex;
    align-items: center;
    justify-content: center;
    color: var(--text-secondary);
    border-radius: var(--radius-full);
    transition: all 0.15s ease;
  }

  .control-btn:hover {
    color: var(--text-primary);
    background: var(--bg-tertiary);
  }

  .subtle-btn {
    color: var(--text-muted);
  }

  .subtle-btn.active {
    color: var(--accent);
  }

  .repeat-one-indicator {
    font-size: 0.65rem;
    font-weight: 800;
    position: absolute;
    bottom: 2px;
    right: 2px;
  }

  .play-btn {
    width: 40px;
    height: 40px;
    border-radius: 50%;
    background: var(--ad-palm);
    color: #ffffff;
    display: flex;
    align-items: center;
    justify-content: center;
    transition: transform 0.1s ease;
  }

  .play-btn:hover {
    transform: scale(1.05);
  }

  .play-spinner {
    width: 16px;
    height: 16px;
    border: 2px solid rgba(0, 0, 0, 0.2);
    border-top-color: currentColor;
    border-radius: 50%;
    animation: spin 0.6s linear infinite;
  }

  .time-display {
    font-size: 0.725rem;
    color: var(--text-muted);
    font-variant-numeric: tabular-nums;
    display: flex;
    gap: 0.25rem;
  }

  .player-right {
    display: flex;
    align-items: center;
    gap: 1rem;
  }

  @media (max-width: 640px) {
    .player-right {
      display: none;
    }
  }

  .speed-control {
    position: relative;
  }

  .speed-btn {
    font-size: 0.75rem;
    font-weight: 700;
    color: var(--text-secondary);
    padding: 0.25rem 0.5rem;
    border-radius: var(--radius-sm);
    background: var(--bg-secondary);
  }

  .speed-menu {
    position: absolute;
    bottom: calc(100% + 8px);
    right: 0;
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-md);
    box-shadow: var(--shadow-md);
    padding: 0.25rem;
    display: flex;
    flex-direction: column;
    min-width: 60px;
  }

  .speed-opt {
    padding: 0.35rem 0.5rem;
    font-size: 0.75rem;
    color: var(--text-secondary);
    text-align: center;
    border-radius: var(--radius-sm);
  }

  .speed-opt:hover, .speed-opt.active {
    background: var(--accent);
    color: #FFFFFF;
  }

  .volume-control {
    display: flex;
    align-items: center;
    gap: 0.4rem;
  }

  .volume-slider {
    width: 75px;
    height: 4px;
    accent-color: var(--accent);
    cursor: pointer;
  }

  .queue-btn {
    position: relative;
    width: 32px;
    height: 32px;
    display: flex;
    align-items: center;
    justify-content: center;
    color: var(--text-secondary);
  }

  .queue-btn.active {
    color: var(--accent);
  }

  .queue-badge {
    position: absolute;
    top: -2px;
    right: -2px;
    font-size: 0.65rem;
    font-weight: 700;
    background: var(--accent);
    color: #FFFFFF;
    border-radius: var(--radius-md);
    padding: 0.1rem 0.3rem;
  }

  .queue-drawer {
    position: absolute;
    bottom: var(--player-height);
    right: 1.5rem;
    width: 340px;
    max-height: 400px;
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-lg);
    box-shadow: var(--shadow-lg);
    display: flex;
    flex-direction: column;
    overflow: hidden;
  }

  .queue-header {
    padding: 0.75rem 1rem;
    display: flex;
    align-items: center;
    justify-content: space-between;
    border-bottom: 1px solid var(--border-subtle);
  }

  .queue-header h4 {
    font-size: 0.875rem;
    font-weight: 600;
  }

  .clear-btn {
    font-size: 0.75rem;
    color: var(--text-muted);
  }

  .clear-btn:hover {
    color: var(--danger);
  }

  .queue-list {
    overflow-y: auto;
    max-height: 340px;
  }

  .queue-item {
    padding: 0.6rem 0.85rem;
    display: flex;
    align-items: center;
    gap: 0.75rem;
    cursor: pointer;
    border-bottom: 1px solid var(--border-subtle);
  }

  .queue-item:hover {
    background: var(--bg-secondary);
  }

  .queue-item.current-playing {
    background: var(--accent-subtle);
  }

  .queue-item-idx {
    font-size: 0.75rem;
    color: var(--text-muted);
    width: 18px;
    text-align: center;
  }

  .queue-item-text {
    flex: 1;
    overflow: hidden;
  }

  .queue-item-title {
    font-size: 0.8125rem;
    font-weight: 500;
    color: var(--text-primary);
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  .queue-item-creator {
    font-size: 0.7rem;
    color: var(--text-muted);
  }

  .queue-remove {
    font-size: 1.1rem;
    color: var(--text-muted);
  }

  .queue-remove:hover {
    color: var(--danger);
  }

  @keyframes spin {
    to { transform: rotate(360deg); }
  }
</style>
