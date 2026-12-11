<script lang="ts">
  import { formatPrice } from '$lib/markets/format';
  import type { PricePoint } from '$lib/markets/types';

  export let points: PricePoint[];
  /** show times instead of dates on the axis (one-day charts) */
  export let intraday = false;
  export let label = 'Price chart';

  // drawn at the real width of the box, so the axis text keeps its size on phones
  let boxWidth = 800;
  $: W = Math.max(280, Math.round(boxWidth) || 800);
  $: H = W < 600 ? 220 : 280;
  // room on the right for the longest axis label
  $: axisLabel = (v: number) => (Math.abs(v) >= 1000 ? `$${Math.round(v).toLocaleString('en-US')}` : formatPrice(v));
  $: labelWidth = Math.max(...points.map((p) => axisLabel(p.price).length), 5) * 7.2 + 14;
  $: PAD = { top: 16, right: labelWidth, bottom: 28, left: 4 };

  let hover: number | null = null;
  let svg: SVGSVGElement;

  $: prices = points.map((p) => p.price);
  $: min = Math.min(...prices);
  $: max = Math.max(...prices);
  $: span = max - min || Math.abs(max) * 0.01 || 1;
  $: lo = min - span * 0.08;
  $: hi = max + span * 0.08;
  $: x = (i: number) => PAD.left + (i / Math.max(points.length - 1, 1)) * (W - PAD.left - PAD.right);
  $: y = (v: number) => PAD.top + (1 - (v - lo) / (hi - lo)) * (H - PAD.top - PAD.bottom);
  $: line = points.map((p, i) => `${i ? 'L' : 'M'}${x(i).toFixed(1)},${y(p.price).toFixed(1)}`).join('');
  $: area = points.length ? `${line}L${x(points.length - 1).toFixed(1)},${H - PAD.bottom}L${x(0).toFixed(1)},${H - PAD.bottom}Z` : '';
  $: up = points.length > 1 && points[points.length - 1].price >= points[0].price;
  $: ticks = [hi - (hi - lo) * 0.1, (hi + lo) / 2, lo + (hi - lo) * 0.1];
  $: active = hover !== null ? points[hover] : null;

  const fmtTime = (t: number, withTime: boolean) =>
    new Date(t).toLocaleString('en-GB', withTime ? { hour: '2-digit', minute: '2-digit' } : { day: 'numeric', month: 'short', year: '2-digit' });

  function move(e: PointerEvent) {
    if (!svg || points.length < 2) return;
    const r = svg.getBoundingClientRect();
    const px = ((e.clientX - r.left) / r.width) * W;
    const i = Math.round(((px - PAD.left) / (W - PAD.left - PAD.right)) * (points.length - 1));
    hover = Math.max(0, Math.min(points.length - 1, i));
  }

  function key(e: KeyboardEvent) {
    if (e.key !== 'ArrowLeft' && e.key !== 'ArrowRight') return;
    e.preventDefault();
    const start = hover ?? points.length - 1;
    hover = Math.max(0, Math.min(points.length - 1, start + (e.key === 'ArrowLeft' ? -1 : 1)));
  }
</script>

{#if points.length > 1}
  <div class="chart" class:up bind:clientWidth={boxWidth}>
    <div class="readout" aria-live="polite">
      {#if active}
        <strong>{formatPrice(active.price)}</strong>
        <span>{fmtTime(active.t, intraday)}</span>
      {/if}
    </div>
    <svg
      bind:this={svg}
      viewBox="0 0 {W} {H}"
      role="slider"
      aria-label="{label}: from {formatPrice(points[0].price)} to {formatPrice(points[points.length - 1].price)}. Use the arrow keys to read prices."
      aria-valuemin={0}
      aria-valuemax={points.length - 1}
      aria-valuenow={hover ?? points.length - 1}
      aria-valuetext="{formatPrice((active ?? points[points.length - 1]).price)}, {fmtTime((active ?? points[points.length - 1]).t, intraday)}"
      tabindex="0"
      on:pointermove={move}
      on:pointerleave={() => (hover = null)}
      on:keydown={key}
      on:blur={() => (hover = null)}
    >
      <defs>
        <linearGradient id="mk-fill" x1="0" x2="0" y1="0" y2="1">
          <stop offset="0%" class="fill-top" />
          <stop offset="100%" class="fill-bottom" />
        </linearGradient>
      </defs>
      {#each ticks as t}
        <text class="tick" x={W - PAD.right + 8} y={y(t) + 4}>{axisLabel(t)}</text>
      {/each}
      <path d={area} fill="url(#mk-fill)" />
      <path class="line" d={line} />
      <text class="tick" x={PAD.left} y={H - 8}>{fmtTime(points[0].t, intraday)}</text>
      <text class="tick end" x={W - PAD.right} y={H - 8}>{fmtTime(points[points.length - 1].t, intraday)}</text>
      {#if active && hover !== null}
        <line class="cross" x1={x(hover)} x2={x(hover)} y1={PAD.top} y2={H - PAD.bottom} />
        <circle class="dot" cx={x(hover)} cy={y(active.price)} r="5" />
      {/if}
    </svg>
  </div>
{:else}
  <p class="no-chart">No chart data for this period.</p>
{/if}

<style>
  .chart {
    --c: var(--mk-down);
    position: relative;
  }

  .chart.up {
    --c: var(--mk-up);
  }

  .readout {
    position: absolute;
    top: 0;
    left: 0.5rem;
    display: flex;
    gap: 0.5rem;
    align-items: baseline;
    min-height: 1.25rem;
    font-size: 0.85rem;
    color: var(--ad-muted);
    pointer-events: none;
  }

  .readout strong {
    color: var(--ad-text);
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

  .line {
    fill: none;
    stroke: var(--c);
    stroke-width: 2.25;
    stroke-linejoin: round;
    vector-effect: non-scaling-stroke;
  }

  .fill-top {
    stop-color: var(--c);
    stop-opacity: 0.18;
  }

  .fill-bottom {
    stop-color: var(--c);
    stop-opacity: 0;
  }

  .tick {
    font-size: 12px;
    fill: var(--ad-muted);
  }

  .tick.end {
    text-anchor: end;
  }

  .cross {
    stroke: var(--ad-muted);
    stroke-dasharray: 3 3;
  }

  .dot {
    fill: var(--c);
    stroke: #fff;
    stroke-width: 2;
  }

  .no-chart {
    padding: 3rem 0;
    text-align: center;
    color: var(--ad-muted);
  }
</style>
