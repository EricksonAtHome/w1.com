<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import MarketTabs from '$components/markets/MarketTabs.svelte';
  import AssetTable from '$components/markets/AssetTable.svelte';

  export let data;
</script>

<SeoHead title="Your watchlist — Markets — Arabic Diraco" description="The stocks and coins you follow." />

<div class="au-page">
  <header class="au-hero">
    <div>
      <p class="au-hero-small">The stocks and coins you follow</p>
      <h1 class="au-hero-big">Watchlist</h1>
    </div>
  </header>

  <MarketTabs />

  {#if !data.available}
    <p class="mk-empty"><strong>The watchlist is not available right now</strong>Please try again later.</p>
  {:else if data.stocks.length === 0 && data.coins.length === 0}
    <div class="mk-empty">
      <strong>Your watchlist is empty</strong>
      Tap the star next to a <a href="/markets/stocks">stock</a> or a <a href="/markets/crypto">coin</a> to follow it here.
    </div>
  {:else}
    {#if data.stocks.length}
      <section aria-labelledby="ws-h">
        <div class="au-section-head"><h2 class="au-section-title" id="ws-h">Stocks</h2></div>
        <AssetTable rows={data.stocks} caption="Stocks you follow" columns={['volume']} />
      </section>
    {/if}
    {#if data.coins.length}
      <section class="au-section" aria-labelledby="wc-h">
        <div class="au-section-head"><h2 class="au-section-title" id="wc-h">Crypto</h2></div>
        <AssetTable rows={data.coins} caption="Coins you follow" columns={['week', 'cap', 'spark']} />
      </section>
    {/if}
    <p class="mk-note">Tap a star to remove an item. Stock prices are the close of the latest trading day; coins refresh every few minutes.</p>
  {/if}
</div>
