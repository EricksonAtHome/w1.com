<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import MarketTabs from '$components/markets/MarketTabs.svelte';
  import AssetTable from '$components/markets/AssetTable.svelte';

  export let data;
</script>

<SeoHead title="Crypto — Markets — Arabic Diraco" description="Live prices of the top 50 cryptocurrencies by market cap, with charts." />

<div class="au-page">
  <header class="au-hero">
    <div>
      <p class="au-hero-small">Top 50 by market cap</p>
      <h1 class="au-hero-big">Crypto</h1>
    </div>
  </header>

  <MarketTabs />

  <section aria-labelledby="list-h">
    <div class="au-section-head">
      <h2 class="au-section-title" id="list-h">{data.q ? `Results for “${data.q}”` : 'All coins'}</h2>
      {#if data.q}<a class="au-see-all" href="/markets/crypto">Top 50</a>{/if}
    </div>
    {#if data.failed}
      <p class="mk-empty"><strong>Crypto prices are not available right now</strong>Please try again in a few minutes.</p>
    {:else if data.rows.length === 0}
      <p class="mk-empty"><strong>No coins found</strong>Try a name such as “Bitcoin” or a symbol such as “ETH”.</p>
    {:else}
      <AssetTable rows={data.rows} caption="Cryptocurrencies" columns={['week', 'cap', 'spark']} ranked={!data.q} />
      <p class="mk-note">Prices in US dollars, refreshed every few minutes. Data: CoinGecko.</p>
    {/if}
  </section>
</div>
