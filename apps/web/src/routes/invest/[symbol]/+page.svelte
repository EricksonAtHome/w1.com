<script lang="ts">
  import { onDestroy, onMount } from 'svelte';
  import { invalidate } from '$app/navigation';
  import SeoHead from '$components/common/SeoHead.svelte';
  import MarketTabs from '$components/markets/MarketTabs.svelte';
  import AssetMark from '$components/markets/AssetMark.svelte';
  import PriceChart from '$components/markets/PriceChart.svelte';
  import CandleChart from '$components/invest/CandleChart.svelte';
  import { formatChange, formatCompact, formatPercent, formatPrice, trend } from '$lib/markets/format';
  import type { BrokerageInstrumentDetail } from '@arabicdiraco/sdk';

  export let data;

  const RANGES = [
    { key: '1M', days: 21, text: 'the past month' },
    { key: '3M', days: 63, text: 'the past 3 months' },
    { key: '6M', days: 126, text: 'the past 6 months' },
    { key: '1Y', days: 260, text: 'the past year' }
  ] as const;
  let range: (typeof RANGES)[number] = RANGES[1];
  let style: 'candles' | 'line' = 'candles';

  $: detail = data.detail as BrokerageInstrumentDetail;
  $: i = detail.instrument;
  $: q = i.quote;
  $: bars = detail.bars.slice(-range.days);
  $: today = detail.bars[detail.bars.length - 1];
  $: points = bars.map((b) => ({ t: Date.parse(`${b.day}T21:00:00Z`), price: b.close }));
  $: rangeChange = bars.length > 1 && bars[0].open ? ((bars[bars.length - 1].close - bars[0].open) / bars[0].open) * 100 : null;
  $: step = i.priceTick.toLocaleString('en-US', { style: 'currency', currency: i.currency || 'USD', minimumFractionDigits: 2, maximumFractionDigits: 4 });
  $: unit = i.quantityDecimals ? `${(1 / 10 ** i.quantityDecimals).toFixed(i.quantityDecimals)} share` : 'Whole shares';

  const time = (iso: string) => new Date(iso).toLocaleString('en-GB', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });

  let timer: ReturnType<typeof setInterval> | undefined;
  onMount(() => {
    timer = setInterval(() => {
      if (document.visibilityState === 'visible') invalidate('invest:instrument');
    }, 20_000);
  });
  onDestroy(() => clearInterval(timer));
</script>

<SeoHead title="{i.name} ({i.symbol}) — Practice investing — Arabic Diraco" description="Simulated practice price and chart of {i.name} ({i.symbol}). No real money is involved." />

<div class="au-page">
  <MarketTabs />

  <a class="back" href="/invest">← Practice market</a>

  <header class="head">
    <AssetMark kind="stock" symbol={i.symbol} size={56} />
    <div class="title">
      <p class="sym">{i.symbol} · {i.kind === 'etf' ? 'ETF' : 'Stock'} · {i.exchange}</p>
      <h1>{i.name}</h1>
    </div>
    <span class="tag">Simulated</span>
  </header>

  {#if q}
    <div class="price-row">
      <span class="price">{formatPrice(q.price)}</span>
      {#if q.change != null}<span class="chg mk-{trend(q.change)}">{formatChange(q.change)} ({formatPercent(q.changePercent)}) today</span>{/if}
    </div>
    <p class="mk-note asof">Practice price at {time(q.atUtc)} · US dollars · not a real market price</p>
  {:else}
    <p class="mk-note">No practice price yet.</p>
  {/if}
  {#if i.status === 'halted'}
    <p class="halted" role="status">Trading in {i.symbol} is halted in the practice market. Orders wait until it trades again.</p>
  {/if}

  <section class="chart-card" aria-labelledby="chart-h">
    <div class="chart-head">
      <h2 id="chart-h">Price history</h2>
      <div class="controls">
        <div class="seg" role="radiogroup" aria-label="Chart style">
          <button type="button" role="radio" aria-checked={style === 'candles'} on:click={() => (style = 'candles')}>Candles</button>
          <button type="button" role="radio" aria-checked={style === 'line'} on:click={() => (style = 'line')}>Line</button>
        </div>
        <div class="seg" role="radiogroup" aria-label="Chart period">
          {#each RANGES as r}
            <button type="button" role="radio" aria-checked={range.key === r.key} on:click={() => (range = r)}>{r.key}</button>
          {/each}
        </div>
      </div>
    </div>
    {#if rangeChange !== null}
      <p class="range-chg"><span class="mk-{trend(rangeChange)}">{formatPercent(rangeChange)}</span> over {range.text}</p>
    {/if}
    {#if style === 'candles'}
      <CandleChart {bars} label="{i.name} practice prices per day" />
    {:else}
      <PriceChart {points} label="{i.name} practice closing prices" />
    {/if}
  </section>

  <div class="grid">
    <section aria-labelledby="stats-h">
      <h2 class="au-section-title" id="stats-h">Key figures</h2>
      <dl class="stats">
        {#if today}
          <div><dt>Today's open</dt><dd>{formatPrice(today.open)}</dd></div>
          <div><dt>Today's range</dt><dd>{formatPrice(today.low)} – {formatPrice(today.high)}</dd></div>
        {/if}
        <div><dt>Previous close</dt><dd>{formatPrice(q?.previousClose)}</dd></div>
        <div><dt>52-week range</dt><dd>{formatPrice(detail.low52w)} – {formatPrice(detail.high52w)}</dd></div>
        <div><dt>Average volume</dt><dd>{formatCompact(detail.averageVolume, false)}</dd></div>
      </dl>
    </section>

    <section aria-labelledby="facts-h">
      <h2 class="au-section-title" id="facts-h">About this instrument</h2>
      <dl class="stats">
        {#if i.sector}<div><dt>Sector</dt><dd>{i.sector}</dd></div>{/if}
        <div><dt>Exchange code</dt><dd>{i.exchange}</dd></div>
        {#if i.isin}<div><dt>ISIN</dt><dd class="mono">{i.isin}</dd></div>{/if}
        <div><dt>Smallest order</dt><dd>{unit}</dd></div>
        <div><dt>Price step</dt><dd>{step}</dd></div>
      </dl>
      {#if data.realMarket}
        <p class="real">The real {i.symbol} price can be very different. <a href={data.realMarket}>See real market data</a>.</p>
      {/if}
    </section>
  </div>

  <section class="trade" aria-labelledby="trade-h">
    <h2 id="trade-h">Practice trading</h2>
    <p>
      Buying and selling with practice money needs a practice account. Opening one from this website is the next step we are building;
      the practice market, orders and ledger behind it already work.
    </p>
  </section>

  <p class="mk-note disclaimer">Arabic Diraco does not offer real trading, brokerage or investment services. Practice prices are simulated and are not investment advice.</p>
</div>

<style>
  .back {
    display: inline-block;
    margin-bottom: 1rem;
    color: var(--ad-muted);
    font-size: 0.9rem;
    font-weight: 600;
    text-decoration: none;
  }

  .back:hover {
    color: var(--ad-navy);
  }

  .head {
    display: flex;
    align-items: center;
    gap: 1rem;
  }

  .title {
    flex: 1;
    min-width: 0;
  }

  .sym {
    margin: 0;
    font-size: 0.875rem;
    font-weight: 700;
    color: var(--ad-muted);
  }

  h1 {
    margin: 0.1rem 0 0;
    font-family: var(--ad-heading-font);
    font-size: clamp(1.6rem, 3.5vw, 2.25rem);
    color: var(--ad-navy);
    line-height: 1.1;
  }

  .tag {
    flex: none;
    padding: 0.3rem 0.75rem;
    border-radius: 999px;
    background: var(--ad-band);
    color: var(--ad-ink);
    font-size: 0.8125rem;
    font-weight: 700;
  }

  .price-row {
    display: flex;
    align-items: baseline;
    flex-wrap: wrap;
    gap: 0.25rem 1rem;
    margin-top: 1.5rem;
    font-variant-numeric: tabular-nums;
  }

  .price {
    font-family: 'Archivo', var(--ad-heading-font);
    font-size: clamp(2.25rem, 5vw, 3rem);
    font-weight: 800;
    color: var(--ad-navy);
  }

  .chg {
    font-size: 1.1rem;
    font-weight: 700;
  }

  .asof {
    margin-top: 0.25rem;
  }

  .halted {
    margin: 1rem 0 0;
    padding: 0.75rem 1rem;
    border-radius: 0.75rem;
    background: var(--ad-band);
    font-size: 0.9rem;
  }

  .chart-card {
    margin-top: 2rem;
  }

  .chart-head {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 0.75rem 1rem;
    flex-wrap: wrap;
  }

  .chart-head h2 {
    margin: 0;
    font-size: 1.1rem;
    color: var(--ad-navy);
  }

  .controls {
    display: flex;
    gap: 0.5rem;
    flex-wrap: wrap;
  }

  .seg {
    display: flex;
    gap: 0.25rem;
    padding: 0.25rem;
    border-radius: 999px;
    background: var(--ad-band);
  }

  .seg button {
    padding: 0.35rem 0.8rem;
    border: 0;
    border-radius: 999px;
    background: none;
    color: var(--ad-navy);
    font: inherit;
    font-size: 0.8125rem;
    font-weight: 700;
    cursor: pointer;
  }

  .seg button[aria-checked='true'] {
    background: #fff;
    box-shadow: 0 1px 3px rgba(16, 18, 24, 0.12);
  }

  .seg button:focus-visible {
    outline: 2px solid var(--ad-sky);
  }

  .range-chg {
    margin: 0.5rem 0 1rem;
    font-size: 0.875rem;
    color: var(--ad-muted);
  }

  .range-chg span {
    font-weight: 700;
  }

  .grid {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 2.5rem;
    margin-top: 3rem;
  }

  .stats {
    display: grid;
    margin: 1rem 0 0;
  }

  .stats div {
    display: flex;
    justify-content: space-between;
    gap: 1rem;
    padding: 0.7rem 0;
    border-bottom: 1px solid var(--ad-line);
  }

  dt {
    color: var(--ad-muted);
  }

  dd {
    margin: 0;
    font-weight: 700;
    color: var(--ad-text);
    font-variant-numeric: tabular-nums;
    text-align: right;
  }

  .mono {
    font-family: ui-monospace, SFMono-Regular, Menlo, monospace;
    font-weight: 600;
  }

  .real {
    margin: 1rem 0 0;
    font-size: 0.9rem;
    color: var(--ad-muted);
  }

  .real a {
    color: var(--ad-palm);
    font-weight: 600;
  }

  .trade {
    margin-top: 3rem;
    padding: 1.5rem;
    border-radius: 1rem;
    background: var(--ad-band);
  }

  .trade h2 {
    margin: 0 0 0.5rem;
    font-size: 1.1rem;
    color: var(--ad-navy);
  }

  .trade p {
    margin: 0;
    line-height: 1.6;
    color: var(--ad-text);
  }

  .disclaimer {
    margin-top: 3rem;
  }

  @media (max-width: 860px) {
    .grid {
      grid-template-columns: minmax(0, 1fr);
    }
  }

  @media (max-width: 520px) {
    .head {
      gap: 0.75rem;
    }
  }
</style>
