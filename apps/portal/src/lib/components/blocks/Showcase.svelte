<script lang="ts">
  import type { SiteBlock } from '@arabicdiraco/sdk';
  import { isExternal, safeHref } from '$lib/text';
  import BlockHead from './BlockHead.svelte';

  /** Large picture tiles with a label bar underneath; a highlighted tile has a dark bar. One swipeable row on phones. */
  let { block }: { block: SiteBlock } = $props();
  const items = $derived((block.items ?? []).filter((i) => i.title || i.imageUrl));
</script>

<section class="section p-wrap">
  <BlockHead {block} />
  <div class="row">
    {#each items as item}
      {@const href = safeHref(item.href)}
      <svelte:element
        this={href ? 'a' : 'article'}
        class="tile"
        class:featured={item.featured}
        {href}
        target={isExternal(href) ? '_blank' : undefined}
        rel={isExternal(href) ? 'noopener noreferrer' : undefined}
      >
        <div class="pic">{#if item.imageUrl}<img src={item.imageUrl} alt="" loading="lazy" />{/if}</div>
        <div class="bar">
          <span>{item.title}</span>
          {#if href}
            <svg viewBox="0 0 24 24" width="18" height="18" aria-hidden="true"><path d="M5 12h14M13 6l6 6-6 6" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" /></svg>
          {/if}
        </div>
      </svelte:element>
    {/each}
  </div>
</section>

<style>
  .section {
    padding-top: clamp(3rem, 7vw, 5rem);
  }
  .row {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 15rem), 1fr));
    gap: 1rem;
  }
  .tile {
    display: flex;
    flex-direction: column;
    gap: 0.625rem;
    text-decoration: none;
    color: var(--p-ink);
    min-width: 0;
  }
  .pic {
    aspect-ratio: 5 / 4;
    border-radius: var(--p-radius-lg);
    background: var(--p-fill);
    display: grid;
    place-items: center;
    overflow: hidden;
  }
  .pic img {
    width: 100%;
    height: 100%;
    object-fit: contain;
    transition: transform 0.25s ease;
  }
  a.tile:hover .pic img {
    transform: scale(1.03);
  }
  .bar {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 0.75rem;
    min-height: 3rem;
    padding: 0 1.125rem;
    border-radius: 999px;
    background: var(--p-fill);
    font-family: var(--p-heading-font);
    font-weight: 600;
  }
  .featured .bar {
    background: var(--p-ink);
    color: #fff;
  }
  :global([dir='rtl']) .bar svg {
    transform: scaleX(-1);
  }
  @media (max-width: 760px) {
    .row {
      display: flex;
      gap: 0.75rem;
      overflow-x: auto;
      scroll-snap-type: x mandatory;
      margin: 0 calc(-1 * var(--p-gutter));
      padding: 0 var(--p-gutter);
      scroll-padding-inline: var(--p-gutter);
      scrollbar-width: none;
    }
    .row::-webkit-scrollbar {
      display: none;
    }
    .tile {
      flex: 0 0 78%;
      scroll-snap-align: start;
    }
  }
</style>
