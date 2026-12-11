<script lang="ts">
  import CoverArt from './CoverArt.svelte';
  import Waveform from './Waveform.svelte';
  import { playbackController, playerStore, type PlayableTrack } from '$lib/stores/player';

  /** Big "now playing" panel: round cover with a progress ring, waveform and controls. */
  export let track: PlayableTrack;
  export let kicker = '';
  export let byline = '';
  export let image: string | undefined = undefined;
  export let live = false;
  export let queue: PlayableTrack[] | undefined = undefined;

  $: isCurrent = $playerStore.currentTrack?.id === track.id;
  $: isPlaying = isCurrent && $playerStore.isPlaying;
  $: duration = isCurrent && $playerStore.duration ? $playerStore.duration : track.durationSeconds || 0;
  $: position = isCurrent ? $playerStore.currentTime : 0;
  $: progress = live ? (isPlaying ? 1 : 0) : duration ? Math.min(1, position / duration) : 0;
  $: rate = isCurrent ? $playerStore.playbackRate : 1;

  // ring geometry (viewBox 0..100)
  const R = 47;
  const C = 2 * Math.PI * R;
  $: dash = C * progress;
  $: knobAngle = progress * 2 * Math.PI - Math.PI / 2;

  function fmt(s: number): string {
    if (!s || !isFinite(s)) return '0:00';
    const h = Math.floor(s / 3600);
    const m = Math.floor((s % 3600) / 60);
    const sec = Math.floor(s % 60).toString().padStart(2, '0');
    return h ? `${h}:${m.toString().padStart(2, '0')}:${sec}` : `${m}:${sec}`;
  }

  function play() {
    if (isCurrent) playbackController.togglePlay();
    else playbackController.playTrack(track, queue);
  }

  function seekTo(frac: number) {
    if (!isCurrent) {
      playbackController.playTrack(track, queue);
      return;
    }
    playbackController.seek(frac * duration);
  }

  const rates = [1, 1.25, 1.5, 2, 0.75];
  function cycleRate() {
    if (!isCurrent) return;
    const next = rates[(rates.indexOf(rate) + 1) % rates.length] ?? 1;
    playbackController.setPlaybackRate(next);
  }
</script>

<section class="panel" aria-label="Player">
  <div class="disc-col">
    <div class="disc">
      <svg class="ring" viewBox="0 0 100 100" aria-hidden="true">
        <circle cx="50" cy="50" r={R} class="ring-track" />
        {#if progress > 0}
          <circle
            cx="50" cy="50" r={R}
            class="ring-fill"
            stroke-dasharray="{dash} {C}"
            transform="rotate(-90 50 50)"
          />
          {#if !live}
            <circle cx={50 + R * Math.cos(knobAngle)} cy={50 + R * Math.sin(knobAngle)} r="2.6" class="ring-knob" />
          {/if}
        {/if}
      </svg>
      <div class="disc-art">
        <CoverArt title={track.title} {image} round />
      </div>
    </div>

    <div class="actions">
      <slot name="actions" />
    </div>
  </div>

  <div class="info-col">
    {#if kicker}<p class="kicker">{kicker}</p>{/if}
    <h1 class="title">{track.title}</h1>
    {#if byline}<p class="byline">{byline}</p>{/if}

    <div class="scrub">
      {#if live}
        <span class="live-pill"><span class="dot"></span>LIVE</span>
        <Waveform seed={track.id} animated={isPlaying} progress={0} />
        <span class="time">{isPlaying ? 'On air' : 'Paused'}</span>
      {:else}
        <span class="time">{fmt(position)}</span>
        <Waveform seed={track.id} {progress} on:seek={(e) => seekTo(e.detail)} label="Seek in {track.title}" />
        <span class="time">{fmt(duration)}</span>
      {/if}
    </div>

    <div class="controls">
      {#if !live}
        <button type="button" class="ctl" on:click={() => isCurrent && playbackController.skip(-10)} aria-label="Back 10 seconds" disabled={!isCurrent}>
          <svg viewBox="0 0 24 24"><path d="M3 12a9 9 0 1 0 3-6.7" /><path d="M3 4v4.5h4.5" /><text x="12" y="15.5" text-anchor="middle">10</text></svg>
        </button>
      {/if}

      <button type="button" class="play" on:click={play} aria-label={isPlaying ? 'Pause' : 'Play'}>
        {#if isPlaying}
          <svg viewBox="0 0 24 24"><rect x="6.5" y="5" width="3.8" height="14" rx="1" /><rect x="13.7" y="5" width="3.8" height="14" rx="1" /></svg>
        {:else}
          <svg viewBox="0 0 24 24"><path d="M8 5.5v13a1 1 0 0 0 1.5.86l10.2-6.5a1 1 0 0 0 0-1.72L9.5 4.64A1 1 0 0 0 8 5.5z" /></svg>
        {/if}
      </button>

      {#if !live}
        <button type="button" class="ctl" on:click={() => isCurrent && playbackController.skip(10)} aria-label="Forward 10 seconds" disabled={!isCurrent}>
          <svg viewBox="0 0 24 24"><path d="M21 12a9 9 0 1 1-3-6.7" /><path d="M21 4v4.5h-4.5" /><text x="12" y="15.5" text-anchor="middle">10</text></svg>
        </button>
        <button type="button" class="rate" on:click={cycleRate} aria-label="Playback speed" disabled={!isCurrent}>{rate}x</button>
      {/if}
    </div>
  </div>
</section>

<style>
  .panel {
    display: grid;
    grid-template-columns: minmax(0, 22rem) minmax(0, 1fr);
    gap: 3.5rem;
    align-items: center;
    padding: 2.5rem;
    background: #ffffff;
    border: 1px solid var(--ad-line);
    border-radius: 1rem;
  }

  .disc-col,
  .info-col {
    min-width: 0;
  }

  .disc-col {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 1.25rem;
  }

  .disc {
    position: relative;
    width: 100%;
    aspect-ratio: 1;
  }

  .ring {
    position: absolute;
    inset: 0;
    width: 100%;
    height: 100%;
    overflow: visible;
  }

  .ring-track {
    fill: none;
    stroke: #e6e9ed;
    stroke-width: 1.6;
  }

  .ring-fill {
    fill: none;
    stroke: var(--ad-navy);
    stroke-width: 1.6;
    stroke-linecap: round;
    transition: stroke-dasharray 0.3s linear;
  }

  .ring-knob {
    fill: #ffffff;
    stroke: var(--ad-navy);
    stroke-width: 1.4;
  }

  .disc-art {
    position: absolute;
    inset: 9%;
  }

  .actions {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    padding: 0.375rem 0.75rem;
    background: var(--ad-band);
    border-radius: 0.75rem;
  }

  .actions:empty {
    display: none;
  }

  .kicker {
    margin: 0 0 0.5rem;
    font-size: 0.8125rem;
    font-weight: 600;
    letter-spacing: 0.06em;
    text-transform: uppercase;
    color: var(--ad-muted);
  }

  .title {
    margin: 0;
    font-family: var(--ad-heading-font);
    font-size: clamp(1.75rem, 3.2vw, 2.75rem);
    font-weight: 800;
    line-height: 1.1;
    color: var(--ad-navy);
  }

  .byline {
    margin: 0.625rem 0 0;
    font-size: 1rem;
    color: var(--ad-muted);
  }

  .scrub {
    display: flex;
    align-items: center;
    gap: 1rem;
    margin-top: 2.25rem;
  }

  .time {
    flex: 0 0 auto;
    min-width: 3rem;
    font-size: 0.875rem;
    font-variant-numeric: tabular-nums;
    color: var(--ad-muted);
  }

  .time:last-child {
    text-align: right;
  }

  .live-pill {
    flex: 0 0 auto;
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

  .live-pill .dot {
    width: 0.4375rem;
    height: 0.4375rem;
    border-radius: 50%;
    background: #ffffff;
  }

  .controls {
    display: flex;
    align-items: center;
    gap: 1.75rem;
    margin-top: 2rem;
  }

  .ctl,
  .rate,
  .play {
    border: 0;
    background: none;
    padding: 0;
    cursor: pointer;
    color: var(--ad-navy);
  }

  .ctl:disabled,
  .rate:disabled {
    opacity: 0.4;
    cursor: default;
  }

  .ctl svg {
    width: 2rem;
    height: 2rem;
    fill: none;
    stroke: currentColor;
    stroke-width: 1.5;
    stroke-linecap: round;
    stroke-linejoin: round;
  }

  .ctl text {
    fill: currentColor;
    stroke: none;
    font-size: 6.5px;
    font-weight: 700;
    font-family: var(--ad-heading-font);
  }

  .play {
    display: grid;
    place-items: center;
    width: 4.5rem;
    height: 4.5rem;
    border-radius: 50%;
    background: var(--ad-navy);
    color: #ffffff;
    box-shadow: 0 10px 24px rgba(16, 18, 24, 0.25);
    transition: background 0.15s ease, transform 0.15s ease;
  }

  .play:hover {
    background: var(--ad-palm);
    transform: scale(1.04);
  }

  .play svg {
    width: 1.75rem;
    height: 1.75rem;
    fill: currentColor;
  }

  .rate {
    min-width: 2.75rem;
    font-size: 0.9375rem;
    font-weight: 700;
  }

  @media (max-width: 860px) {
    .panel {
      grid-template-columns: minmax(0, 1fr);
      gap: 2rem;
      padding: 1.5rem;
      text-align: center;
    }

    .disc-col {
      max-width: 18rem;
      margin: 0 auto;
      width: 100%;
    }

    .controls {
      justify-content: center;
    }
  }

  @media (max-width: 480px) {
    .panel {
      padding: 1.25rem 1rem;
    }

    .disc-col {
      max-width: 15rem;
    }

    .scrub {
      gap: 0.5rem;
      margin-top: 1.5rem;
    }

    .time {
      min-width: 2.5rem;
      font-size: 0.8125rem;
    }

    .controls {
      gap: 1.25rem;
      margin-top: 1.5rem;
    }
  }

  /* Phones: the player runs edge to edge with square corners (DESIGN.md). */
  @media (max-width: 640px) {
    .panel {
      margin-inline: -1.25rem;
      padding: 1.5rem 1.25rem;
      border-radius: 0;
      border-inline: 0;
    }
  }
</style>
