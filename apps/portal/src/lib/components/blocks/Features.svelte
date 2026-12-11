<script lang="ts">
  import type { SiteBlock } from '@arabicdiraco/sdk';
  import { isExternal, safeHref } from '$lib/text';
  import BlockHead from './BlockHead.svelte';

  /** The first item is a wide coloured banner; the others are cards with a picture, title and text. */
  let { block }: { block: SiteBlock } = $props();
  const items = $derived((block.items ?? []).filter((i) => i.title || i.text));
  const banner = $derived(items[0]);
  const cards = $derived(items.slice(1));
  const bannerHref = $derived(safeHref(banner?.href));
</script>

<section class="section p-wrap">
  <BlockHead {block} />
  {#if banner}
    <svelte:element
      this={bannerHref ? 'a' : 'div'}
      class="banner"
      class:has-image={!!banner.imageUrl}
      href={bannerHref}
      target={isExternal(bannerHref) ? '_blank' : undefined}
      rel={isExternal(bannerHref) ? 'noopener noreferrer' : undefined}
    >
      <div class="banner-text">
        {#if banner.title}<h3>{banner.title}</h3>{/if}
        {#if banner.text}<p>{banner.text}</p>{/if}
      </div>
      {#if banner.imageUrl}
        <img src={banner.imageUrl} alt="" loading="lazy" />
      {:else}
        <span class="rings" aria-hidden="true"><span></span><span></span><span></span></span>
      {/if}
    </svelte:element>
  {/if}

  {#if cards.length}
    <div class="row">
      {#each cards as item}
        {@const href = safeHref(item.href)}
        <svelte:element
          this={href ? 'a' : 'article'}
          class="card"
          {href}
          target={isExternal(href) ? '_blank' : undefined}
          rel={isExternal(href) ? 'noopener noreferrer' : undefined}
        >
          {#if item.title}<h3>{item.title}</h3>{/if}
          {#if item.text}<p class="p-muted">{item.text}</p>{/if}
          {#if item.imageUrl}<div class="pic"><img src={item.imageUrl} alt="" loading="lazy" /></div>{/if}
        </svelte:element>
      {/each}
    </div>
  {/if}
</section>

<style>
  .section {
    padding-top: clamp(3rem, 7vw, 5rem);
  }
  .banner {
    position: relative;
    overflow: hidden;
    display: grid;
    grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
    align-items: end;
    gap: 1.5rem;
    min-height: 16rem;
    padding: clamp(1.5rem, 4vw, 2.5rem);
    border-radius: var(--p-radius-xl);
    background: var(--p-accent);
    color: #fff;
    text-decoration: none;
  }
  .banner h3 {
    color: #fff;
    font-size: clamp(1.375rem, 3vw, 1.875rem);
    letter-spacing: -0.01em;
    max-width: 18ch;
  }
  .banner p {
    color: rgba(255, 255, 255, 0.82);
    max-width: 42ch;
    margin: 0;
  }
  .banner img {
    width: 100%;
    max-height: 16rem;
    object-fit: contain;
  }
  .rings {
    position: absolute;
    right: -6rem;
    top: -6rem;
    width: 26rem;
    height: 26rem;
  }
  .rings span {
    position: absolute;
    inset: 0;
    border-radius: 50%;
    border: 1px solid rgba(255, 255, 255, 0.28);
  }
  .rings span:nth-child(2) {
    inset: 3.5rem;
  }
  .rings span:nth-child(3) {
    inset: 7rem;
    background: rgba(255, 255, 255, 0.08);
  }
  .row {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 15rem), 1fr));
    gap: 1rem;
    margin-top: 1rem;
  }
  .card {
    display: flex;
    flex-direction: column;
    padding: 1.375rem 1.375rem 0;
    border-radius: var(--p-radius-lg);
    background: var(--p-fill);
    text-decoration: none;
    overflow: hidden;
    min-width: 0;
  }
  a.card:hover {
    background: var(--p-fill-hover);
  }
  .card p {
    font-size: 0.9375rem;
  }
  .card:not(:has(.pic)) {
    padding-bottom: 1.375rem;
  }
  .pic {
    margin-top: auto;
    height: 13rem;
    display: flex;
    justify-content: center;
    align-items: flex-start;
    overflow: hidden;
  }
  .pic img {
    width: 82%;
    max-width: 16rem;
  }
  @media (max-width: 760px) {
    .banner {
      grid-template-columns: minmax(0, 1fr);
      min-height: 13rem;
    }
    .row {
      display: flex;
      gap: 0.75rem;
      overflow-x: auto;
      scroll-snap-type: x mandatory;
      margin: 0.75rem calc(-1 * var(--p-gutter)) 0;
      padding: 0 var(--p-gutter);
      scroll-padding-inline: var(--p-gutter);
      scrollbar-width: none;
    }
    .row::-webkit-scrollbar {
      display: none;
    }
    .card {
      flex: 0 0 80%;
      scroll-snap-align: start;
    }
  }
</style>
