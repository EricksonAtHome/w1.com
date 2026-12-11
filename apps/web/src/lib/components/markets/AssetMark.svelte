<script lang="ts">
  import { logoUrl } from '$lib/markets/logos';
  import type { AssetKind } from '$lib/markets/types';

  /** Logo of a stock or coin: logo.dev first, then the provider's image, then a ticker tile. */
  export let symbol: string;
  export let kind: AssetKind = 'stock';
  export let image: string | null | undefined = null;
  export let size = 40;

  $: sources = [logoUrl(kind, symbol, size), image].filter((s): s is string => !!s);
  let failed = 0;
  // start again when the asset changes
  $: symbol, kind, image, (failed = 0);
  $: src = sources[failed] ?? null;

  function next() {
    failed += 1;
  }

  /** catches images that failed before the page became interactive */
  function check(img: HTMLImageElement) {
    if (img.complete && img.naturalWidth === 0) next();
  }

  $: label = symbol.replace(/[^A-Z0-9]/gi, '').slice(0, symbol.length > 4 ? 3 : 4).toUpperCase();
  const tints = ['#0e2a3f', '#4d74a4', '#6295d1', '#2f7d6d', '#a2603a', '#7b5ea7'];
  $: tint = tints[[...symbol].reduce((n, c) => n + c.charCodeAt(0), 0) % tints.length];
</script>

<span class="mark" class:has-img={!!src} class:coin={kind === 'crypto'} style="--s:{size}px; --t:{tint}; --f:{label.length > 3 ? 0.26 : 0.32}" aria-hidden="true">
  {#if src}
    {#key src}
      <img {src} alt="" loading="lazy" width={size} height={size} use:check on:error={next} />
    {/key}
  {:else}
    {label}
  {/if}
</span>

<style>
  .mark {
    flex: none;
    display: inline-grid;
    place-items: center;
    width: var(--s);
    height: var(--s);
    border-radius: 0.6rem;
    background: var(--t);
    color: #fff;
    font-weight: 800;
    font-size: calc(var(--s) * var(--f));
    letter-spacing: -0.02em;
    overflow: hidden;
  }

  .mark.has-img {
    background: #fff;
    box-shadow: inset 0 0 0 1px rgba(16, 18, 24, 0.08);
  }

  .mark.coin {
    border-radius: 50%;
  }

  img {
    width: 100%;
    height: 100%;
    object-fit: contain;
  }
</style>
