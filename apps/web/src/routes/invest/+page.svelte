<script lang="ts">
  import { onDestroy, onMount } from 'svelte';
  import { invalidate } from '$app/navigation';
  import SeoHead from '$components/common/SeoHead.svelte';
  import MarketTabs from '$components/markets/MarketTabs.svelte';
  import AssetMark from '$components/markets/AssetMark.svelte';
  import { formatPercent, formatPrice, trend } from '$lib/markets/format';
  import type { BrokerageInstrument } from '@arabicdiraco/sdk';

  export let data;

  let query = '';
  let sector = '';

  $: instruments = data.instruments as BrokerageInstrument[];
  $: sectors = [...new Set(instruments.map((i) => i.sector).filter((s): s is string => !!s))].sort();
  $: needle = query.trim().toLowerCase();
  $: rows = instruments.filter(
    (i) => (!sector || i.sector === sector) && (!needle || i.symbol.toLowerCase().includes(needle) || i.name.toLowerCase().includes(needle))
  );
  $: priced = instruments.filter((i) => i.quote?.changePercent != null && i.status === 'active');
  $: gainers = [...priced].sort((a, b) => (b.quote!.changePercent ?? 0) - (a.quote!.changePercent ?? 0)).slice(0, 4);
  $: losers = [...priced].sort((a, b) => (a.quote!.changePercent ?? 0) - (b.quote!.changePercent ?? 0)).slice(0, 4);
  $: updated = instruments.reduce<string | null>((latest, i) => (i.quote && (!latest || i.quote.atUtc > latest) ? i.quote.atUtc : latest), null);

  const time = (iso: string) => new Date(iso).toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' });

  // simulated prices move on their own; refresh while the page is in view
  let timer: ReturnType<typeof setInterval> | undefined;
  onMount(() => {
    timer = setInterval(() => {
      if (document.visibilityState === 'visible') invalidate('invest:market');
    }, 20_000);
  });
  onDestroy(() => clearInterval(timer));
</script>

<SeoHead title="Practice investing — Arabic Diraco" description="Try stocks and ETFs with practice money. Prices, orders and the broker are simulated; no real money is involved." />

<div class="au-page">
  <header class="au-hero">
    <div>
      <p class="au-hero-small">Practice investing</p>
      <h1 class="au-hero-big">Invest</h1>
    </div>
  </header>

  <MarketTabs />

  <p class="sim" role="note">
    <strong>Simulated.</strong> Prices on these pages are made up by a practice market, not taken from a stock exchange,
    and orders go to a simulated broker. No real money or real shares are involved. For real prices, see
    <a href="/markets/stocks">Stocks</a>.
  </p>

  {#if instruments.length}
    <section class="ticker" aria-label="Practice prices">
      <div class="ticker-track">
        {#each [0, 1] as copy}
          <ul aria-hidden={copy === 1 ? 'true' : undefined}>
            {#each instruments as i (i.id)}
              <li>
                <a href="/invest/{i.symbol}" tabindex={copy === 1 ? -1 : undefined}>
                  <strong>{i.symbol}</strong>
                  <span>{formatPrice(i.quote?.price)}</span>
                  <span class="mk-{trend(i.quote?.changePercent)}">{formatPercent(i.quote?.changePercent)}</span>
                </a>
              </li>
            {/each}
          </ul>
        {/each}
      </div>
    </section>

    <div class="movers">
      {#each [{ title: 'Rising today', list: gainers }, { title: 'Falling today', list: losers }] as group}
        <section aria-label={group.title}>
          <h2 class="movers-title">{group.title}</h2>
          <ul>
            {#each group.list as i (i.id)}
              <li>
                <a href="/invest/{i.symbol}">
                  <AssetMark kind="stock" symbol={i.symbol} size={32} />
                  <span class="mv-name"><strong>{i.symbol}</strong><span>{i.name}</span></span>
                  <span class="mv-num">
                    <span>{formatPrice(i.quote?.price)}</span>
                    <span class="mk-{trend(i.quote?.changePercent)}">{formatPercent(i.quote?.changePercent)}</span>
                  </span>
                </a>
              </li>
            {/each}
          </ul>
        </section>
      {/each}
    </div>
  {/if}

  <section class="au-section" aria-labelledby="all-h">
    <div class="au-section-head">
      <h2 class="au-section-title" id="all-h">Stocks and ETFs</h2>
      {#if updated}<span class="mk-note upd">Practice prices, updated {time(updated)}</span>{/if}
    </div>

    <div class="filters">
      <input class="search" type="search" bind:value={query} placeholder="Search a symbol or name" aria-label="Search the practice market" />
      <div class="chips" role="radiogroup" aria-label="Sector">
        <button type="button" role="radio" aria-checked={sector === ''} on:click={() => (sector = '')}>All</button>
        {#each sectors as s}
          <button type="button" role="radio" aria-checked={sector === s} on:click={() => (sector = s)}>{s}</button>
        {/each}
      </div>
    </div>

    {#if !rows.length}
      <div class="mk-empty">
        <strong>{instruments.length ? 'Nothing matches' : 'The practice market is empty'}</strong>
        {instruments.length ? 'Try another symbol, name or sector.' : 'Instruments appear here once staff add them.'}
      </div>
    {:else}
      <div class="wrap">
        <table class="mk-table">
          <caption class="sr-only">Practice stocks and ETFs with simulated prices</caption>
          <thead>
            <tr>
              <th scope="col">Name</th>
              <th scope="col">Price</th>
              <th scope="col">Today</th>
              <th scope="col" class="mk-hide-sm">Sector</th>
              <th scope="col" class="mk-hide-sm">Type</th>
            </tr>
          </thead>
          <tbody>
            {#each rows as i (i.id)}
              <tr>
                <td>
                  <a class="mk-asset" href="/invest/{i.symbol}">
                    <AssetMark kind="stock" symbol={i.symbol} size={36} />
                    <span class="mk-asset-text">
                      <strong>{i.symbol}{#if i.status === 'halted'} <span class="halt">Halted</span>{/if}</strong>
                      <span>{i.name}</span>
                    </span>
                  </a>
                </td>
                <td class="mk-num-strong">{formatPrice(i.quote?.price)}</td>
                <td class="mk-{trend(i.quote?.changePercent)}">{formatPercent(i.quote?.changePercent)}</td>
                <td class="mk-hide-sm muted">{i.sector ?? '—'}</td>
                <td class="mk-hide-sm muted">{i.kind === 'etf' ? 'ETF' : 'Stock'}</td>
              </tr>
            {/each}
          </tbody>
        </table>
      </div>
    {/if}
  </section>

  <section class="au-section how" aria-labelledby="how-h">
    <h2 class="au-section-title" id="how-h">How practice investing works</h2>
    <ol>
      <li><strong>Practice money</strong><span>A practice account holds simulated US dollars. It is not a bank or brokerage account, and nothing in it can be paid out.</span></li>
      <li><strong>Real order types</strong><span>Market, limit, stop and stop-limit orders, with fees and limits, behave as they would at a broker, so you can learn how they work.</span></li>
      <li><strong>Every move recorded</strong><span>Cash and shares come from a double-entry ledger, the same way a real brokerage keeps client money.</span></li>
    </ol>
    <p class="soon">Opening a practice account from this website is the next step we are building. Until then you can explore the practice market here.</p>
  </section>

  <p class="mk-note disclaimer">Arabic Diraco does not offer real trading, brokerage or investment services. Practice prices are simulated and are not investment advice.</p>
</div>

<style>
  .sim {
    margin: 0 0 1.5rem;
    padding: 0.9rem 1.1rem;
    border-radius: 1rem;
    background: var(--ad-band);
    font-size: 0.9375rem;
    line-height: 1.55;
    color: var(--ad-text);
  }

  .sim a {
    color: var(--ad-palm);
    font-weight: 600;
  }

  /* moving price strip; it stands still when motion is reduced */
  .ticker {
    overflow: hidden;
    margin: 0 0 2rem;
    border-top: 1px solid var(--ad-line);
    border-bottom: 1px solid var(--ad-line);
  }

  .ticker-track {
    display: flex;
    width: max-content;
    animation: slide 60s linear infinite;
  }

  .ticker:hover .ticker-track,
  .ticker:focus-within .ticker-track {
    animation-play-state: paused;
  }

  .ticker ul {
    display: flex;
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .ticker a {
    display: inline-flex;
    gap: 0.5rem;
    align-items: baseline;
    padding: 0.7rem 1.1rem;
    font-size: 0.875rem;
    color: var(--ad-text);
    text-decoration: none;
    white-space: nowrap;
    font-variant-numeric: tabular-nums;
  }

  .ticker a strong {
    color: var(--ad-navy);
  }

  @keyframes slide {
    to {
      transform: translateX(-50%);
    }
  }

  @media (prefers-reduced-motion: reduce) {
    .ticker {
      overflow-x: auto;
    }

    .ticker-track {
      animation: none;
    }

    .ticker ul[aria-hidden] {
      display: none;
    }
  }

  .movers {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 1rem 2.5rem;
    margin-bottom: 1rem;
  }

  .movers-title {
    margin: 0 0 0.25rem;
    font-size: 1rem;
    font-weight: 700;
    color: var(--ad-navy);
  }

  .movers ul {
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .movers a {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    padding: 0.65rem 0;
    border-bottom: 1px dashed var(--ad-line);
    color: var(--ad-text);
    text-decoration: none;
  }

  .movers a:hover .mv-name strong {
    text-decoration: underline;
  }

  .mv-name {
    display: grid;
    flex: 1;
    min-width: 0;
  }

  .mv-name strong {
    color: var(--ad-navy);
    font-size: 0.95rem;
  }

  .mv-name span {
    font-size: 0.8125rem;
    color: var(--ad-muted);
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .mv-num {
    display: grid;
    justify-items: end;
    font-size: 0.875rem;
    font-variant-numeric: tabular-nums;
  }

  .mv-num span:first-child {
    font-weight: 700;
  }

  .upd {
    margin: 0;
  }

  .filters {
    display: flex;
    flex-direction: column;
    gap: 0.75rem;
    margin: 1rem 0 1.25rem;
  }

  .search {
    width: 100%;
    max-width: 26rem;
    height: 2.75rem;
    padding: 0 1rem;
    border: 0;
    border-radius: 999px;
    background: var(--ad-fill);
    color: var(--ad-text);
    font: inherit;
  }

  .search:focus-visible {
    outline: 2px solid var(--ad-sky);
    outline-offset: 1px;
  }

  .chips {
    display: flex;
    gap: 0.5rem;
    overflow-x: auto;
    scrollbar-width: none;
    padding-bottom: 0.125rem;
  }

  .chips::-webkit-scrollbar {
    display: none;
  }

  .chips button {
    flex: none;
    height: 2.25rem;
    padding: 0 0.95rem;
    border: 0;
    border-radius: 999px;
    background: var(--ad-fill);
    color: var(--ad-ink);
    font: inherit;
    font-size: 0.875rem;
    font-weight: 600;
    cursor: pointer;
  }

  .chips button:hover {
    background: var(--ad-fill-hover);
  }

  .chips button[aria-checked='true'] {
    background: var(--ad-navy);
    color: #fff;
  }

  .wrap {
    overflow-x: auto;
  }

  .muted {
    color: var(--ad-muted);
  }

  .halt {
    margin-left: 0.25rem;
    padding: 0.05rem 0.45rem;
    border-radius: 999px;
    background: var(--ad-band);
    color: var(--ad-muted);
    font-size: 0.75rem;
    font-weight: 600;
  }

  .how ol {
    display: grid;
    grid-template-columns: repeat(3, minmax(0, 1fr));
    gap: 1rem;
    margin: 1.25rem 0 0;
    padding: 0;
    list-style: none;
    counter-reset: step;
  }

  .how li {
    display: flex;
    flex-direction: column;
    gap: 0.4rem;
    padding: 1.25rem;
    border-radius: 1rem;
    background: var(--ad-band);
    counter-increment: step;
  }

  .how li::before {
    content: counter(step);
    display: inline-grid;
    place-items: center;
    width: 1.75rem;
    height: 1.75rem;
    border-radius: 999px;
    background: #fff;
    color: var(--ad-navy);
    font-weight: 700;
    font-size: 0.875rem;
  }

  .how li strong {
    color: var(--ad-navy);
  }

  .how li span {
    font-size: 0.9rem;
    line-height: 1.55;
    color: var(--ad-text);
  }

  .soon {
    margin: 1rem 0 0;
    color: var(--ad-muted);
    font-size: 0.9375rem;
  }

  .disclaimer {
    margin-top: 3rem;
  }

  @media (max-width: 760px) {
    .movers,
    .how ol {
      grid-template-columns: minmax(0, 1fr);
    }
  }
</style>
