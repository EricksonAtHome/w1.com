<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import MarketTabs from '$components/markets/MarketTabs.svelte';
  import AssetTable from '$components/markets/AssetTable.svelte';
  import AssetMark from '$components/markets/AssetMark.svelte';
  import Sparkline from '$components/markets/Sparkline.svelte';
  import { formatPercent, formatPrice, tradingDay, trend } from '$lib/markets/format';

  export let data;
</script>

<SeoHead title="Markets — Arabic Diraco" description="Stock indices, the biggest movers and the top cryptocurrencies, with your own watchlist." />

<div class="au-page">
  <header class="au-hero">
    <div>
      <p class="au-hero-small">Stocks and crypto</p>
      <h1 class="au-hero-big">Markets</h1>
    </div>
  </header>

  <MarketTabs />

  <!-- index funds -->
  {#if data.indices.length}
    <section aria-labelledby="idx-h">
      <h2 class="sr-only" id="idx-h">US indices</h2>
      <ul class="indices">
        {#each data.indices as q}
          <li>
            <a href="/markets/stocks/{q.symbol}" class="index">
              <span class="index-name">{q.label}</span>
              <span class="index-price">{formatPrice(q.price)}</span>
              <span class="index-change mk-{trend(q.changePercent)}">{formatPercent(q.changePercent)}</span>
              <span class="index-sym">{q.symbol}</span>
            </a>
          </li>
        {/each}
      </ul>
      {#if data.asOf}<p class="mk-note">Index funds and stocks: close of {tradingDay(data.asOf)}, US market.</p>{/if}
    </section>
  {/if}

  <!-- watchlist -->
  <section class="au-section" aria-labelledby="wl-h">
    <div class="au-section-head">
      <h2 class="au-section-title" id="wl-h">Your watchlist</h2>
      {#if data.watchlist.length}<a class="au-see-all" href="/markets/watchlist">See all</a>{/if}
    </div>
    {#if !data.user}
      <div class="mk-empty">
        <strong>Follow the stocks and coins you care about</strong>
        <a href="/login?redirectTo=/markets" data-sveltekit-reload>Log in</a> or
        <a href="/register?redirectTo=/markets" data-sveltekit-reload>become a member</a> to keep a watchlist.
      </div>
    {:else if data.watchlist.length === 0}
      <div class="mk-empty">
        <strong>Your watchlist is empty</strong>
        Tap the star next to a stock or coin to follow it here.
      </div>
    {:else}
      <AssetTable rows={data.watchlist.slice(0, 6)} caption="Your watchlist" />
    {/if}
  </section>

  <!-- movers -->
  <section class="au-section" aria-labelledby="mv-h">
    <div class="au-section-head">
      <h2 class="au-section-title" id="mv-h">Biggest movers</h2>
      <a class="au-see-all" href="/markets/stocks">All stocks</a>
    </div>
    {#if data.stocksOk}
      <div class="movers">
        <div>
          <h3 class="mv-title mk-up">Gainers</h3>
          <AssetTable rows={data.gainers} caption="Biggest gainers" />
        </div>
        <div>
          <h3 class="mv-title mk-down">Losers</h3>
          <AssetTable rows={data.losers} caption="Biggest losers" />
        </div>
      </div>
    {:else}
      <p class="mk-empty"><strong>Stock prices are not available right now</strong>Please try again in a few minutes.</p>
    {/if}
  </section>

  <!-- crypto -->
  <section class="au-section" aria-labelledby="cr-h">
    <div class="au-section-head">
      <h2 class="au-section-title" id="cr-h">Top crypto</h2>
      <a class="au-see-all" href="/markets/crypto">All coins</a>
    </div>
    {#if data.coins.length}
      <ul class="au-strip coins">
        {#each data.coins as c}
          <li>
            <a class="coin" href={c.href}>
              <span class="coin-top">
                <AssetMark kind="crypto" symbol={c.ticker} image={c.image} size={32} />
                <span class="coin-name"><strong>{c.name}</strong><span>{c.ticker}</span></span>
              </span>
              <span class="coin-price">{formatPrice(c.price)}</span>
              <span class="mk-{trend(c.changePercent)} coin-change">{formatPercent(c.changePercent)} <small>24h</small></span>
              {#if c.sparkline?.length}<Sparkline values={c.sparkline} width={180} height={40} />{/if}
            </a>
          </li>
        {/each}
      </ul>
    {:else}
      <p class="mk-empty"><strong>Crypto prices are not available right now</strong>Please try again in a few minutes.</p>
    {/if}
  </section>

  <p class="mk-note disclaimer">Prices are for information only and are not investment advice. Stock data: Massive. Crypto data: CoinGecko.</p>
</div>

<style>
  .indices {
    display: grid;
    grid-template-columns: repeat(4, minmax(0, 1fr));
    gap: 1rem;
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .index {
    display: grid;
    grid-template-columns: 1fr auto;
    gap: 0.35rem 0.75rem;
    padding: 1.1rem 1.25rem;
    border-radius: 1rem;
    background: var(--ad-band);
    color: var(--ad-text);
    text-decoration: none;
    font-variant-numeric: tabular-nums;
  }

  .index:hover {
    background: #e9edf2;
  }

  .index-name {
    font-weight: 700;
    color: var(--ad-navy);
  }

  .index-sym {
    grid-row: 1;
    grid-column: 2;
    font-size: 0.75rem;
    font-weight: 600;
    color: var(--ad-muted);
  }

  .index-price {
    grid-column: 1 / -1;
    font-size: 1.35rem;
    font-weight: 800;
    color: var(--ad-navy);
  }

  .index-change {
    grid-column: 1 / -1;
    font-weight: 700;
  }

  .movers {
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 2rem;
  }

  .mv-title {
    margin: 0 0 0.5rem;
    font-size: 0.95rem;
  }

  .coins > li {
    flex-basis: 13.5rem;
  }

  .coin {
    display: grid;
    gap: 0.4rem;
    height: 100%;
    padding: 1rem;
    border-radius: 1rem;
    background: var(--ad-band);
    color: var(--ad-text);
    text-decoration: none;
    font-variant-numeric: tabular-nums;
  }

  .coin:hover {
    background: #e9edf2;
  }

  .coin-top {
    display: flex;
    align-items: center;
    gap: 0.6rem;
    min-width: 0;
  }

  .coin-name {
    display: grid;
    min-width: 0;
    line-height: 1.2;
  }

  .coin-name strong {
    color: var(--ad-navy);
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .coin-name span {
    font-size: 0.75rem;
    color: var(--ad-muted);
  }

  .coin-price {
    font-size: 1.2rem;
    font-weight: 800;
    color: var(--ad-navy);
  }

  .coin-change {
    font-weight: 700;
    font-size: 0.875rem;
  }

  .coin-change small {
    font-weight: 500;
    color: var(--ad-muted);
  }

  .disclaimer {
    margin-top: 3rem;
  }

  .sr-only {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip: rect(0 0 0 0);
    white-space: nowrap;
  }

  @media (max-width: 900px) {
    /* phones and tablets: the index funds become a row you swipe through */
    .indices {
      grid-template-columns: none;
      grid-auto-flow: column;
      grid-auto-columns: 11.5rem;
      gap: 0.75rem;
      margin: 0 -1.25rem;
      padding: 0 1.25rem 0.25rem;
      overflow-x: auto;
      scroll-snap-type: x mandatory;
      scroll-padding-inline: 1.25rem;
      scrollbar-width: none;
    }

    .indices::-webkit-scrollbar {
      display: none;
    }

    .indices > li {
      scroll-snap-align: start;
    }

    .index-name {
      white-space: nowrap;
    }

    .movers {
      grid-template-columns: minmax(0, 1fr);
    }
  }
</style>
