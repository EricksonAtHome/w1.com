<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import MarketTabs from '$components/markets/MarketTabs.svelte';
  import AssetMark from '$components/markets/AssetMark.svelte';
  import PriceChart from '$components/markets/PriceChart.svelte';
  import WatchButton from '$components/markets/WatchButton.svelte';
  import { formatCompact, formatPercent, formatPrice, seriesChange, trend } from '$lib/markets/format';
  import { CRYPTO_RANGES } from '$lib/markets/types';

  export let data;

  $: c = data.coin;
  $: rangeChange = seriesChange(data.chart);
  const periods: Record<string, string> = { '1D': 'the past 24 hours', '7D': 'the past 7 days', '1M': 'the past month', '3M': 'the past 3 months', '1Y': 'the past year' };
  const supply = (n: number | null) => (n === null ? '—' : `${formatCompact(n, false)}`);
</script>

<SeoHead title="{c.name} ({c.symbol}) price — Markets — Arabic Diraco" description="{c.name} price, chart and market figures." image={c.image ?? undefined} />

<div class="au-page">
  <MarketTabs />

  <header class="head">
    <AssetMark kind="crypto" symbol={c.symbol} image={c.image} size={56} />
    <div class="title">
      <p class="sym">{c.symbol}{c.rank ? ` · Rank #${c.rank}` : ''}</p>
      <h1>{c.name}</h1>
    </div>
    <div class="act">
      <WatchButton kind="crypto" symbol={c.id} name={c.name} watched={data.watched} />
    </div>
  </header>

  <div class="price-row">
    <span class="price">{formatPrice(c.price)}</span>
    <span class="chg mk-{trend(c.change24h)}">{formatPercent(c.change24h)} <small>24h</small></span>
  </div>
  {#if c.updatedAt}
    <p class="mk-note asof">Updated {new Date(c.updatedAt).toLocaleString('en-GB', { hour: '2-digit', minute: '2-digit', day: 'numeric', month: 'short' })} · US dollars</p>
  {/if}

  <section class="chart-card" aria-labelledby="chart-h">
    <div class="chart-head">
      <h2 id="chart-h">Price history</h2>
      <nav class="ranges" aria-label="Chart period">
        {#each CRYPTO_RANGES as r}
          <a href="?range={r}" data-sveltekit-noscroll data-sveltekit-replacestate aria-current={data.range === r ? 'true' : undefined}>{r}</a>
        {/each}
      </nav>
    </div>
    {#if rangeChange !== null}
      <p class="range-chg"><span class="mk-{trend(rangeChange)}">{formatPercent(rangeChange)}</span> over {periods[data.range]}</p>
    {/if}
    <PriceChart points={data.chart} intraday={data.range === '1D'} label="{c.name} price" />
  </section>

  <section class="figures" aria-labelledby="stats-h">
    <h2 class="au-section-title" id="stats-h">Market figures</h2>
    <dl class="stats">
      <div><dt>Market cap</dt><dd>{formatCompact(c.marketCap)}</dd></div>
      <div><dt>Volume (24h)</dt><dd>{formatCompact(c.volume24h)}</dd></div>
      <div><dt>24h high</dt><dd>{formatPrice(c.high24h)}</dd></div>
      <div><dt>24h low</dt><dd>{formatPrice(c.low24h)}</dd></div>
      <div><dt>7-day change</dt><dd class="mk-{trend(c.change7d)}">{formatPercent(c.change7d)}</dd></div>
      <div><dt>Circulating supply</dt><dd>{supply(c.circulatingSupply)} {c.symbol}</dd></div>
      <div><dt>Max supply</dt><dd>{c.maxSupply ? `${supply(c.maxSupply)} ${c.symbol}` : 'No limit'}</dd></div>
      <div>
        <dt>All-time high</dt>
        <dd>{formatPrice(c.ath)}{#if c.athDate}<small> · {new Date(c.athDate).toLocaleDateString('en-GB', { month: 'short', year: 'numeric' })}</small>{/if}</dd>
      </div>
    </dl>
  </section>

  <p class="mk-note disclaimer">For information only, not investment advice. Data: CoinGecko.</p>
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

  .chg small {
    font-weight: 500;
    color: var(--ad-muted);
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

  .figures {
    margin-top: 3rem;
  }

  .stats {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    column-gap: 2.5rem;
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

  dd small {
    font-weight: 500;
    color: var(--ad-muted);
  }

  .disclaimer {
    margin-top: 3rem;
  }

  @media (max-width: 760px) {
    .stats {
      grid-template-columns: minmax(0, 1fr);
    }


  }
</style>
