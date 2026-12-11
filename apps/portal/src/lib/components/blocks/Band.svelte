<script lang="ts">
  import type { SiteBlock } from '@arabicdiraco/sdk';
  import { isExternal, safeHref } from '$lib/text';
  import BlockHead from './BlockHead.svelte';

  /** Full-width dark band: heading, photo cards with a name, then a closing line with one button. */
  let { block }: { block: SiteBlock } = $props();
  const items = $derived((block.items ?? []).filter((i) => i.title || i.imageUrl));
  const button = $derived(block.buttonLabel ? safeHref(block.buttonHref) : undefined);
</script>

<section class="band">
  <div class="p-wrap">
    <BlockHead {block} dark />
    {#if items.length}
      <div class="row">
        {#each items as item}
          {@const href = safeHref(item.href)}
          <svelte:element
            this={href ? 'a' : 'article'}
            class="card"
            class:has-image={!!item.imageUrl}
            {href}
            target={isExternal(href) ? '_blank' : undefined}
            rel={isExternal(href) ? 'noopener noreferrer' : undefined}
          >
            {#if item.imageUrl}<img src={item.imageUrl} alt="" loading="lazy" />{:else}<span class="rings" aria-hidden="true"><span></span><span></span></span>{/if}
            <span class="name">{item.title}</span>
            {#if item.text}<span class="text">{item.text}</span>{/if}
          </svelte:element>
        {/each}
      </div>
    {/if}
    {#if block.body || button}
      <div class="foot">
        {#if block.body}<h3>{block.body}</h3>{/if}
        {#if button}<a class="p-btn btn-light" href={button} target={isExternal(button) ? '_blank' : undefined} rel={isExternal(button) ? 'noopener noreferrer' : undefined}>{block.buttonLabel}</a>{/if}
      </div>
    {/if}
  </div>
</section>

<style>
  .band {
    margin-top: clamp(3rem, 7vw, 5rem);
    padding: clamp(3rem, 7vw, 5rem) 0;
    background: var(--p-ink);
    color: #fff;
  }
  .row {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 14rem), 1fr));
    gap: 1rem;
  }
  .card {
    position: relative;
    display: flex;
    flex-direction: column;
    justify-content: flex-end;
    gap: 0.25rem;
    aspect-ratio: 4 / 5;
    padding: 1.25rem;
    border-radius: var(--p-radius-lg);
    overflow: hidden;
    background: linear-gradient(160deg, #2a2f37 0%, #1a1d22 100%);
    color: #fff;
    text-decoration: none;
  }
  /* Without a photo, faint rings keep the card from looking empty. */
  .rings span {
    position: absolute;
    top: -30%;
    right: -40%;
    width: 120%;
    aspect-ratio: 1;
    border-radius: 50%;
    border: 1px solid rgba(255, 255, 255, 0.08);
  }
  .rings span:nth-child(2) {
    top: -10%;
    right: -18%;
    width: 76%;
    border-color: rgba(255, 255, 255, 0.11);
    background: rgba(255, 255, 255, 0.03);
  }
  .card img {
    position: absolute;
    inset: 0;
    width: 100%;
    height: 100%;
    object-fit: cover;
  }
  .card.has-image::after {
    content: '';
    position: absolute;
    inset: 0;
    background: linear-gradient(180deg, rgba(18, 20, 23, 0) 45%, rgba(18, 20, 23, 0.75) 100%);
  }
  .name,
  .text {
    position: relative;
    z-index: 1;
  }
  .name {
    font-family: var(--p-heading-font);
    font-weight: 800;
    font-size: 1.25rem;
    letter-spacing: -0.01em;
  }
  .text {
    font-size: 0.875rem;
    color: rgba(255, 255, 255, 0.72);
  }
  a.card:hover {
    outline: 1px solid rgba(255, 255, 255, 0.4);
  }
  .foot {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 1.25rem;
    flex-wrap: wrap;
    margin-top: clamp(1.75rem, 4vw, 2.5rem);
  }
  .foot h3 {
    color: #fff;
    font-size: clamp(1.25rem, 2.6vw, 1.625rem);
    max-width: 24ch;
    margin: 0;
  }
  .btn-light {
    background: #fff;
    color: var(--p-ink);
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
    .card {
      flex: 0 0 70%;
      scroll-snap-align: start;
    }
  }
</style>
