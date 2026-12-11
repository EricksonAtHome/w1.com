<script lang="ts">
  import AssetMark from './AssetMark.svelte';
  import Sparkline from './Sparkline.svelte';
  import WatchButton from './WatchButton.svelte';
  import { formatCompact, formatPercent, formatPrice, trend } from '$lib/markets/format';
  import type { AssetRow } from '$lib/markets/types';

  export let rows: AssetRow[];
  export let caption: string;
  /** extra columns: 'cap' (market cap), 'week' (7-day change), 'spark' (7-day line), 'volume' */
  export let columns: ('cap' | 'week' | 'spark' | 'volume')[] = [];
  export let ranked = false;

  const has = (c: string) => columns.includes(c as never);
</script>

<div class="wrap">
  <table class="mk-table">
    <caption class="sr-only">{caption}</caption>
    <thead>
      <tr>
        <th scope="col">Name</th>
        <th scope="col">Price</th>
        <th scope="col">{columns.includes('week') ? '24h' : 'Day'}</th>
        {#if has('week')}<th scope="col" class="mk-hide-sm">7d</th>{/if}
        {#if has('cap')}<th scope="col" class="mk-hide-sm">Market cap</th>{/if}
        {#if has('volume')}<th scope="col" class="mk-hide-sm">Volume</th>{/if}
        {#if has('spark')}<th scope="col" class="mk-hide-sm">Last 7 days</th>{/if}
        <th scope="col"><span class="sr-only">Watchlist</span></th>
      </tr>
    </thead>
    <tbody>
      {#each rows as r, i (r.kind + r.id)}
        <tr>
          <td>
            <a class="mk-asset" href={r.href}>
              {#if ranked}<span class="rank">{i + 1}</span>{/if}
              <AssetMark kind={r.kind} symbol={r.ticker} image={r.image} size={36} />
              <span class="mk-asset-text">
                <strong>{r.kind === 'stock' ? r.ticker : r.name}</strong>
                <span>{r.kind === 'stock' ? r.name : r.ticker}</span>
              </span>
            </a>
          </td>
          <td class="mk-num-strong">{formatPrice(r.price)}</td>
          <td class="mk-{trend(r.changePercent)}">{formatPercent(r.changePercent)}</td>
          {#if has('week')}<td class="mk-hide-sm mk-{trend(r.change7d)}">{formatPercent(r.change7d)}</td>{/if}
          {#if has('cap')}<td class="mk-hide-sm">{formatCompact(r.marketCap)}</td>{/if}
          {#if has('volume')}<td class="mk-hide-sm">{formatCompact(r.volume, false)}</td>{/if}
          {#if has('spark')}<td class="mk-hide-sm spark">{#if r.sparkline?.length}<Sparkline values={r.sparkline} />{/if}</td>{/if}
          <td class="star"><WatchButton kind={r.kind} symbol={r.id} name={r.name} watched={r.watched} compact /></td>
        </tr>
      {/each}
    </tbody>
  </table>
</div>

<style>
  .wrap {
    overflow-x: auto;
  }

  .rank {
    width: 1.5rem;
    flex: none;
    font-size: 0.8125rem;
    color: var(--ad-muted);
    text-align: right;
  }

  .spark {
    width: 8rem;
  }

  .spark :global(svg) {
    margin-left: auto;
  }

  td.star {
    width: 2.5rem;
    padding-right: 0;
  }

  .sr-only {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip: rect(0 0 0 0);
    white-space: nowrap;
  }
</style>
