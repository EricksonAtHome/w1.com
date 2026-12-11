<script lang="ts">
  import { createEventDispatcher } from 'svelte';

  /** Decorative waveform that doubles as a seek bar. */
  export let seed = 'arabic-diraco';
  export let progress = 0; // 0..1
  export let bars = 56;
  export let animated = false; // live radio: bars move instead of showing progress
  export let label = 'Seek';

  const dispatch = createEventDispatcher<{ seek: number }>();

  function rand(i: number): number {
    let h = 2166136261;
    const s = `${seed}:${i}`;
    for (let k = 0; k < s.length; k++) h = Math.imul(h ^ s.charCodeAt(k), 16777619);
    return ((h >>> 0) % 1000) / 1000;
  }

  $: heights = Array.from({ length: bars }, (_, i) => {
    const wave = 0.45 + 0.35 * Math.sin(i / 3.1) * Math.cos(i / 7.3);
    return Math.max(0.14, Math.min(1, wave + (rand(i) - 0.5) * 0.7));
  });

  let el: HTMLDivElement;
  function onClick(e: MouseEvent) {
    if (animated || !el) return;
    const r = el.getBoundingClientRect();
    dispatch('seek', Math.min(1, Math.max(0, (e.clientX - r.left) / r.width)));
  }

  function onKey(e: KeyboardEvent) {
    if (animated) return;
    if (e.key === 'ArrowRight') dispatch('seek', Math.min(1, progress + 0.02));
    if (e.key === 'ArrowLeft') dispatch('seek', Math.max(0, progress - 0.02));
  }
</script>

<!-- svelte-ignore a11y-no-noninteractive-tabindex -->
<div
  class="wave"
  class:animated
  bind:this={el}
  on:click={onClick}
  on:keydown={onKey}
  role={animated ? 'img' : 'slider'}
  tabindex={animated ? undefined : 0}
  aria-label={animated ? 'Live audio' : label}
  aria-valuemin={animated ? undefined : 0}
  aria-valuemax={animated ? undefined : 100}
  aria-valuenow={animated ? undefined : Math.round(progress * 100)}
>
  {#each heights as h, i}
    <span
      class="bar"
      class:played={!animated && i / bars < progress}
      style="height: {Math.round(h * 100)}%; animation-delay: {(-rand(i + 99) * 1.2).toFixed(2)}s"
    ></span>
  {/each}
</div>

<style>
  .wave {
    display: flex;
    align-items: center;
    gap: clamp(1px, 0.5%, 3px);
    height: 3.5rem;
    flex: 1 1 auto;
    width: 100%;
    min-width: 0;
    overflow: hidden;
    cursor: pointer;
    outline-offset: 4px;
  }

  .wave.animated {
    cursor: default;
  }

  .bar {
    flex: 1 1 0;
    min-width: 1px;
    border-radius: 2px;
    background: #c3cad3;
    transition: background 0.15s ease;
  }

  .bar.played,
  .animated .bar {
    background: var(--ad-navy);
  }

  .animated .bar {
    animation: pulse 1.2s ease-in-out infinite alternate;
    transform-origin: center;
  }

  @keyframes pulse {
    from { transform: scaleY(0.35); }
    to { transform: scaleY(1); }
  }

  @media (prefers-reduced-motion: reduce) {
    .animated .bar {
      animation: none;
    }
  }
</style>
