<script lang="ts">
  import { formatCompact, formatPrice } from '$lib/markets/format';
  import type { BrokeragePriceBar } from '@arabicdiraco/sdk';

  /** Daily bars, oldest first, as the API gives them. */
  export let bars: BrokeragePriceBar[];
  export let label = 'Price chart';

  // drawn at the real width of the box, so the axis text keeps its size on phones
  let boxWidth = 800;
  $: W = Math.max(280, Math.round(boxWidth) || 800);
  $: PRICE_H = W < 600 ? 200 : 260;
  const VOL_H = 52;
  const GAP = 10;
  const BOTTOM = 24;
  $: H = PRICE_H + GAP + VOL_H + BOTTOM;

  $: axisLabel = (v: number) => (Math.abs(v) >= 1000 ? `$${Math.round(v).toLocaleString('en-US')}` : formatPrice(v));
  $: labelWidth = Math.max(...bars.map((b) => axisLabel(b.high).length), 5) * 7.2 + 14;
  $: PAD = { top: 22, right: labelWidth, left: 4 };

  $: lowest = Math.min(...bars.map((b) => b.low));
  $: highest = Math.max(...bars.map((b) => b.high));
  $: span = highest - lowest || Math.abs(highest) * 0.01 || 1;
  $: lo = lowest - span * 0.06;
  $: hi = highest + span * 0.06;
  $: maxVolume = Math.max(...bars.map((b) => b.volume), 1);

  $: plotW = W - PAD.left - PAD.right;
  $: slot = plotW / Math.max(bars.length, 1);
  $: body = Math.max(1, Math.min(14, slot * 0.62));
  $: cx = (i: number) => PAD.left + slot * (i + 0.5);
  $: y = (v: number) => PAD.top + (1 - (v - lo) / (hi - lo)) * (PRICE_H - PAD.top);
  $: volTop = PRICE_H + GAP;
  $: vy = (v: number) => volTop + VOL_H - (v / maxVolume) * VOL_H;
  $: ticks = [hi - (hi - lo) * 0.1, (hi + lo) / 2, lo + (hi - lo) * 0.1];
  $: middle = Math.floor((bars.length - 1) / 2);

  let hover: number | null = null;
  let svg: SVGSVGElement;
  $: active = bars[hover ?? bars.length - 1];
  $: activeIndex = hover ?? bars.length - 1;
  $: previous = activeIndex > 0 ? bars[activeIndex - 1] : null;
  $: dayChange = active && previous && previous.close ? ((active.close - previous.close) / previous.close) * 100 : null;

  const day = (iso: string, long = false) =>
    new Date(`${iso}T12:00:00Z`).toLocaleDateString('en-GB', long ? { weekday: 'short', day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' } : { day: 'numeric', month: 'short', year: '2-digit', timeZone: 'UTC' });
  const pct = (v: number | null) => (v === null ? '' : `${v > 0 ? '+' : v < 0 ? '−' : ''}${Math.abs(v).toFixed(2)}%`);

  function move(e: PointerEvent) {
    if (!svg || bars.length < 2) return;
    const r = svg.getBoundingClientRect();
    const px = ((e.clientX - r.left) / r.width) * W;
    hover = Math.max(0, Math.min(bars.length - 1, Math.floor((px - PAD.left) / slot)));
  }

  function key(e: KeyboardEvent) {
    if (e.key !== 'ArrowLeft' && e.key !== 'ArrowRight' && e.key !== 'Home' && e.key !== 'End') return;
    e.preventDefault();
    if (e.key === 'Home') hover = 0;
    else if (e.key === 'End') hover = bars.length - 1;
    else hover = Math.max(0, Math.min(bars.length - 1, (hover ?? bars.length - 1) + (e.key === 'ArrowLeft' ? -1 : 1)));
  }
</script>

{#if bars.length > 1}
  <div class="candles" bind:clientWidth={boxWidth}>
    <div class="readout" aria-live="polite">
      <span class="when">{day(active.day, true)}</span>
      <span><abbr title="Open">O</abbr> {formatPrice(active.open)}</span>
      <span><abbr title="High">H</abbr> {formatPrice(active.high)}</span>
      <span><abbr title="Low">L</abbr> {formatPrice(active.low)}</span>
      <span><abbr title="Close">C</abbr> <strong>{formatPrice(active.close)}</strong></span>
      {#if dayChange !== null}<span class={dayChange >= 0 ? 'mk-up' : 'mk-down'}>{pct(dayChange)}</span>{/if}
      {#if active.volume > 0}<span class="vol">Vol {formatCompact(active.volume, false)}</span>{/if}
    </div>
    <svg
      bind:this={svg}
      viewBox="0 0 {W} {H}"
      role="slider"
      aria-label="{label}: {bars.length} trading days from {day(bars[0].day)} to {day(bars[bars.length - 1].day)}. Use the arrow keys to read each day."
      aria-valuemin={0}
      aria-valuemax={bars.length - 1}
      aria-valuenow={activeIndex}
      aria-valuetext="{day(active.day, true)}: open {formatPrice(active.open)}, high {formatPrice(active.high)}, low {formatPrice(active.low)}, close {formatPrice(active.close)}"
      tabindex="0"
      class:thin={body < 3}
      on:pointermove={move}
      on:pointerleave={() => (hover = null)}
      on:keydown={key}
      on:blur={() => (hover = null)}
    >
      {#each ticks as t}
        <line class="grid" x1={PAD.left} x2={W - PAD.right} y1={y(t)} y2={y(t)} />
        <text class="tick" x={W - PAD.right + 8} y={y(t) + 4}>{axisLabel(t)}</text>
      {/each}

      {#each bars as b, i (b.day)}
        {@const up = b.close >= b.open}
        <g class:up class:down={!up} class:dim={hover !== null && hover !== i}>
          <line class="wick" x1={cx(i)} x2={cx(i)} y1={y(b.high)} y2={y(b.low)} />
          <rect class="body" x={cx(i) - body / 2} width={body} y={y(Math.max(b.open, b.close))} height={Math.max(1, Math.abs(y(b.open) - y(b.close)))} rx={body > 4 ? 1 : 0} />
          <rect class="volume" x={cx(i) - body / 2} width={body} y={vy(b.volume)} height={volTop + VOL_H - vy(b.volume)} />
        </g>
      {/each}

      <text class="tick" x={PAD.left} y={H - 6}>{day(bars[0].day)}</text>
      {#if bars.length > 20}<text class="tick mid" x={cx(middle)} y={H - 6}>{day(bars[middle].day)}</text>{/if}
      <text class="tick end" x={W - PAD.right} y={H - 6}>{day(bars[bars.length - 1].day)}</text>
      <text class="tick" x={W - PAD.right + 8} y={volTop + 12}>Volume</text>

      {#if hover !== null}
        <line class="cross" x1={cx(hover)} x2={cx(hover)} y1={PAD.top - 6} y2={volTop + VOL_H} />
      {/if}
    </svg>
  </div>
{:else}
  <p class="no-chart">No chart data for this period.</p>
{/if}

<style>
  .candles {
    position: relative;
  }

  .readout {
    display: flex;
    flex-wrap: wrap;
    gap: 0.25rem 0.85rem;
    min-height: 1.4rem;
    margin-bottom: 0.25rem;
    font-size: 0.8125rem;
    color: var(--ad-muted);
    font-variant-numeric: tabular-nums;
  }

  .readout .when {
    color: var(--ad-text);
    font-weight: 600;
  }

  .readout strong {
    color: var(--ad-text);
  }

  .readout abbr {
    text-decoration: none;
    font-weight: 600;
  }

  svg {
    display: block;
    width: 100%;
    height: auto;
    touch-action: pan-y;
    outline: none;
    border-radius: 0.5rem;
  }

  svg:focus-visible {
    box-shadow: 0 0 0 2px var(--ad-sky);
  }

  .grid {
    stroke: var(--ad-line);
    stroke-width: 1;
  }

  .up {
    --c: var(--mk-up);
  }

  .down {
    --c: var(--mk-down);
  }

  .wick {
    stroke: var(--c);
    stroke-width: 1;
    vector-effect: non-scaling-stroke;
  }

  .body {
    fill: var(--c);
  }

  /* rising days are hollow, falling days filled; thin candles are filled either way */
  .up .body {
    fill: #fff;
    stroke: var(--c);
    stroke-width: 1;
    vector-effect: non-scaling-stroke;
  }

  .thin .up .body {
    fill: var(--c);
  }

  .volume {
    fill: var(--c);
    opacity: 0.28;
  }

  .dim {
    opacity: 0.45;
  }

  .tick {
    font-size: 12px;
    fill: var(--ad-muted);
  }

  .tick.mid {
    text-anchor: middle;
  }

  .tick.end {
    text-anchor: end;
  }

  .cross {
    stroke: var(--ad-muted);
    stroke-dasharray: 3 3;
  }

  .no-chart {
    padding: 3rem 0;
    text-align: center;
    color: var(--ad-muted);
  }
</style>
