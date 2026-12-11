<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import MarketTabs from '$components/markets/MarketTabs.svelte';
  import AssetMark from '$components/markets/AssetMark.svelte';
  import PriceChart from '$components/markets/PriceChart.svelte';
  import WatchButton from '$components/markets/WatchButton.svelte';
  import { formatChange, formatCompact, formatPercent, formatPrice, seriesChange, tradingDay, trend } from '$lib/markets/format';
  import { STOCK_RANGES } from '$lib/markets/types';

  export let data;

  $: q = data.quote;
  $: p = data.profile;
  $: rangeChange = seriesChange(data.chart);
  $: site = p?.homepage ? p.homepage.replace(/^https?:\/\/(www\.)?/, '').replace(/\/$/, '') : '';
  let more = false;
</script>

<SeoHead title="{data.name} ({data.symbol}) — Markets — Arabic Diraco" description="Price, chart and company profile of {data.name} ({data.symbol})." />

<div class="au-page">
  <MarketTabs />

  <header class="head">
    <AssetMark kind="stock" symbol={data.symbol} size={56} />
    <div class="title">
      <p class="sym">{data.symbol}{p?.exchange ? ` · ${p.exchange.replace(/^X/, '')}` : ''}</p>
      <h1>{data.name}</h1>
    </div>
    <div class="act">
      <WatchButton kind="stock" symbol={data.symbol} name={data.name} watched={data.watched} />
    </div>
  </header>

  {#if q}
    <div class="price-row">
      <span class="price">{formatPrice(q.price)}</span>
      <span class="chg mk-{trend(q.change)}">{formatChange(q.change)} ({formatPercent(q.changePercent)})</span>
    </div>
    <p class="mk-note asof">Close of {tradingDay(q.asOf)} · US dollars</p>
  {:else}
    <p class="mk-note">No recent price for this stock.</p>
  {/if}

  <section class="chart-card" aria-labelledby="chart-h">
    <div class="chart-head">
      <h2 id="chart-h">Price history</h2>
      <nav class="ranges" aria-label="Chart period">
        {#each STOCK_RANGES as r}
          <a href="?range={r}" data-sveltekit-noscroll data-sveltekit-replacestate aria-current={data.range === r ? 'true' : undefined}>{r}</a>
        {/each}
      </nav>
    </div>
    {#if rangeChange !== null}
      <p class="range-chg">
        <span class="mk-{trend(rangeChange)}">{formatPercent(rangeChange)}</span> over {data.range === '1Y' ? 'the past year' : `the past ${data.range.replace('M', '')} month${data.range === '1M' ? '' : 's'}`}
      </p>
    {/if}
    <PriceChart points={data.chart} label="{data.name} daily closes" />
  </section>

  <div class="grid">
    {#if q}
      <section aria-labelledby="stats-h">
        <h2 class="au-section-title" id="stats-h">Key figures</h2>
        <dl class="stats">
          <div><dt>Open</dt><dd>{formatPrice(q.open)}</dd></div>
          <div><dt>Previous close</dt><dd>{formatPrice(q.previousClose)}</dd></div>
          <div><dt>Day high</dt><dd>{formatPrice(q.high)}</dd></div>
          <div><dt>Day low</dt><dd>{formatPrice(q.low)}</dd></div>
          <div><dt>Volume</dt><dd>{formatCompact(q.volume, false)}</dd></div>
          <div><dt>Market cap</dt><dd>{formatCompact(p?.marketCap)}</dd></div>
        </dl>
      </section>
    {/if}

    {#if p}
      <section aria-labelledby="about-h">
        <h2 class="au-section-title" id="about-h">About {p.name}</h2>
        {#if p.description}
          <p class="about" class:clamp={!more}>{p.description}</p>
          {#if p.description.length > 360}
            <button type="button" class="more" on:click={() => (more = !more)} aria-expanded={more}>{more ? 'Show less' : 'Read more'}</button>
          {/if}
        {/if}
        <dl class="facts">
          {#if p.sicDescription}<div><dt>Industry</dt><dd>{p.sicDescription.toLowerCase().replace(/^\w/, (c) => c.toUpperCase())}</dd></div>{/if}
          {#if p.employees}<div><dt>Employees</dt><dd>{p.employees.toLocaleString('en-US')}</dd></div>{/if}
          {#if p.listDate}<div><dt>Listed since</dt><dd>{new Date(p.listDate).getFullYear()}</dd></div>{/if}
          {#if p.homepage}<div><dt>Website</dt><dd><a href={p.homepage} target="_blank" rel="noopener noreferrer">{site}</a></dd></div>{/if}
        </dl>
      </section>
    {/if}
  </div>

  <p class="mk-note disclaimer">For information only, not investment advice. Data: Massive.</p>
</div>

<style>
  @media (max-width: 520px) {
    .head {
      gap: 0.75rem;
    }

    .act :global(.watch) {
      width: 2.75rem;
      height: 2.75rem;
      padding: 0;
      justify-content: center;
      border-radius: 50%;
    }

    .act :global(.watch span) {
      display: none;
    }

    .act :global(.watch svg) {
      width: 1.3rem;
      height: 1.3rem;
    }
  }

  /* logo, name and watchlist button stay on one line */
  .head {
    display: flex;
    align-items: center;
    gap: 1rem;
  }

  .title {
    flex: 1;
    min-width: 0;
  }

  .act {
    flex: none;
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

  .chart-card {
    margin-top: 2rem;
  }

  .chart-head {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 1rem;
    flex-wrap: wrap;
  }

  .chart-head h2 {
    margin: 0;
    font-size: 1.1rem;
    color: var(--ad-navy);
  }

  .ranges {
    display: flex;
    gap: 0.25rem;
    padding: 0.25rem;
    border-radius: 999px;
    background: var(--ad-band);
  }

  .ranges a {
    padding: 0.35rem 0.8rem;
    border-radius: 999px;
    color: var(--ad-navy);
    font-size: 0.8125rem;
    font-weight: 700;
    text-decoration: none;
  }

  .ranges a[aria-current] {
    background: #fff;
    box-shadow: 0 1px 3px rgba(16, 18, 24, 0.12);
  }

  .range-chg {
    margin: 0.5rem 0 1.75rem;
    font-size: 0.875rem;
    color: var(--ad-muted);
  }

  .range-chg span {
    font-weight: 700;
  }

  .grid {
    display: grid;
    grid-template-columns: minmax(0, 1fr) minmax(0, 1.4fr);
    gap: 2.5rem;
    margin-top: 3rem;
  }

  .stats,
  .facts {
    display: grid;
    margin: 1rem 0 0;
  }

  .stats div,
  .facts div {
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

  dd a {
    color: var(--ad-palm);
  }

  .about {
    margin: 1rem 0 0;
    line-height: 1.65;
    color: var(--ad-text);
  }

  .about.clamp {
    display: -webkit-box;
    -webkit-line-clamp: 5;
    line-clamp: 5;
    -webkit-box-orient: vertical;
    overflow: hidden;
  }

  .more {
    margin-top: 0.4rem;
    padding: 0;
    border: 0;
    background: none;
    color: var(--ad-palm);
    font: inherit;
    font-weight: 700;
    cursor: pointer;
  }

  .disclaimer {
    margin-top: 3rem;
  }

  @media (max-width: 860px) {
    .grid {
      grid-template-columns: minmax(0, 1fr);
    }


  }
</style>
