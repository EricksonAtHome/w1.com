<script lang="ts">
  import type { SiteBlock } from '@arabicdiraco/sdk';
  import BlockHead from './BlockHead.svelte';

  /** Customer quotes with name, role and an optional portrait (initials otherwise). One swipeable row on phones. */
  let { block }: { block: SiteBlock } = $props();
  const items = $derived((block.items ?? []).filter((i) => i.text && i.title));
  const initials = (name: string) =>
    name.split(/\s+/).filter(Boolean).slice(0, 2).map((w) => w[0]!.toUpperCase()).join('');
</script>

<section class="section p-wrap">
  <BlockHead {block} />
  <div class="row">
    {#each items as item, i}
      <figure class="quote" class:featured={item.featured || (items.length === 3 && i === 1 && !items.some((x) => x.featured))}>
        <blockquote>“{item.text}”</blockquote>
        <figcaption>
          {#if item.imageUrl}
            <img src={item.imageUrl} alt="" loading="lazy" />
          {:else}
            <span class="initials" aria-hidden="true">{initials(item.title ?? '')}</span>
          {/if}
          <span class="who">
            <strong>{item.title}</strong>
            {#if item.note}<span>{item.note}</span>{/if}
          </span>
        </figcaption>
      </figure>
    {/each}
  </div>
</section>

<style>
  .section {
    padding-top: clamp(3rem, 7vw, 5rem);
  }
  .row {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 16rem), 1fr));
    gap: 1rem;
  }
  .quote {
    display: flex;
    flex-direction: column;
    justify-content: space-between;
    gap: 1.5rem;
    margin: 0;
    padding: 1.5rem;
    border-radius: var(--p-radius-lg);
    background: var(--p-fill);
    min-width: 0;
  }
  .quote.featured {
    background: var(--p-ink);
    color: #fff;
  }
  blockquote {
    margin: 0;
    font-size: 1.0625rem;
    line-height: 1.55;
    color: var(--p-ink);
  }
  .featured blockquote {
    color: #fff;
  }
  figcaption {
    display: flex;
    align-items: center;
    gap: 0.75rem;
  }
  figcaption img,
  .initials {
    width: 2.75rem;
    height: 2.75rem;
    border-radius: 50%;
    object-fit: cover;
    flex: none;
  }
  .initials {
    display: grid;
    place-items: center;
    background: #fff;
    color: var(--p-ink);
    font: 700 0.875rem var(--p-heading-font);
  }
  .featured .initials {
    background: rgba(255, 255, 255, 0.14);
    color: #fff;
  }
  .who {
    display: flex;
    flex-direction: column;
    line-height: 1.3;
    min-width: 0;
  }
  .who strong {
    font-family: var(--p-heading-font);
  }
  .who span {
    font-size: 0.8125rem;
    color: var(--p-muted);
  }
  .featured .who span {
    color: rgba(255, 255, 255, 0.7);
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
    .quote {
      flex: 0 0 84%;
      scroll-snap-align: start;
    }
  }
</style>
