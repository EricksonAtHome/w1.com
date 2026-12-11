<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import MarketTabs from '$components/markets/MarketTabs.svelte';
  import AssetTable from '$components/markets/AssetTable.svelte';
  import { tradingDay } from '$lib/markets/format';

  export let data;
</script>

<SeoHead title="Stocks — Markets — Arabic Diraco" description="Prices of the biggest US companies, with charts and company profiles." />

<div class="au-page">
  <header class="au-hero">
    <div>
      <p class="au-hero-small">US market</p>
      <h1 class="au-hero-big">Stocks</h1>
    </div>
  </header>

  <MarketTabs />

  {#if !data.q}
    <ul class="sectors" aria-label="Sectors">
      <li><a class="sector" class:on={!data.sector} href="/markets/stocks">All</a></li>
      {#each data.sectors as s}
        <li><a class="sector" class:on={data.sector === s} href="/markets/stocks?sector={encodeURIComponent(s)}">{s}</a></li>
      {/each}
    </ul>
  {/if}

  <section aria-labelledby="list-h">
    <div class="au-section-head">
      <h2 class="au-section-title" id="list-h">
        {#if data.q}Results for “{data.q}”{:else if data.sector}{data.sector}{:else}Most followed{/if}
      </h2>
      {#if data.q}<a class="au-see-all" href="/markets/stocks">All stocks</a>{/if}
    </div>

    {#if data.failed}
      <p class="mk-empty"><strong>Stock prices are not available right now</strong>Please try again in a few minutes.</p>
    {:else if data.rows.length === 0}
      <p class="mk-empty"><strong>No stocks found</strong>Try a company name such as “Apple” or a ticker such as “AAPL”.</p>
    {:else}
      <AssetTable rows={data.rows} caption="Stocks" columns={['volume']} />
      {#if data.asOf}<p class="mk-note">Close of {tradingDay(data.asOf)}. Day change compared with the close the trading day before.</p>{/if}
    {/if}
  </section>
</div>

<style>
  .sectors {
    display: flex;
    flex-wrap: wrap;
    gap: 0.5rem;
    margin: 0 0 2rem;
    padding: 0;
    list-style: none;
  }

  .sector {
    display: inline-flex;
    align-items: center;
    height: 2.25rem;
    padding: 0 0.95rem;
    border: 1px solid var(--ad-line);
    border-radius: 999px;
    color: var(--ad-navy);
    font-size: 0.875rem;
    font-weight: 600;
    text-decoration: none;
  }

  .sector:hover {
    border-color: var(--ad-palm);
  }

  .sector.on {
    border-color: var(--ad-navy);
    background: var(--ad-navy);
    color: #fff;
  }
</style>
