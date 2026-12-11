<script lang="ts">
  import type { SiteBlock } from '@arabicdiraco/sdk';
  import { isExternal, safeHref } from '$lib/text';
  import BlockHead from './BlockHead.svelte';

  /**
   * Benefits as tabs: the list of titles on one side, the block's picture in the middle and the chosen item's text
   * on the other side. The first item is shown before any script runs. On phones the titles are one swipeable row.
   */
  let { block, index = 0 }: { block: SiteBlock; index?: number } = $props();
  const items = $derived((block.items ?? []).filter((i) => i.title));
  let active = $state(0);
  const current = $derived(items[Math.min(active, items.length - 1)]);
  const href = $derived(safeHref(current?.href));
  const id = $derived(`tabs-${index}`);

  function onKey(event: KeyboardEvent) {
    const keys: Record<string, number> = { ArrowDown: 1, ArrowRight: 1, ArrowUp: -1, ArrowLeft: -1 };
    if (!(event.key in keys) && event.key !== 'Home' && event.key !== 'End') return;
    event.preventDefault();
    const n = items.length;
    active = event.key === 'Home' ? 0 : event.key === 'End' ? n - 1 : (active + keys[event.key] + n) % n;
    (document.getElementById(`${id}-tab-${active}`) as HTMLElement | null)?.focus();
  }
</script>

<section class="section p-wrap">
  <BlockHead {block} />
  <div class="grid" class:no-pic={!block.imageUrl}>
    <div class="list" role="tablist" aria-orientation="vertical" tabindex="-1" onkeydown={onKey}>
      {#each items as item, i}
        <button
          type="button"
          role="tab"
          id="{id}-tab-{i}"
          aria-selected={i === active}
          aria-controls="{id}-panel"
          tabindex={i === active ? 0 : -1}
          onclick={() => (active = i)}>{item.title}</button
        >
      {/each}
    </div>

    {#if block.imageUrl}
      <div class="pic"><img src={block.imageUrl} alt="" loading="lazy" /></div>
    {/if}

    {#if current}
      <div class="panel" role="tabpanel" id="{id}-panel" aria-labelledby="{id}-tab-{active}">
        <span class="mark" aria-hidden="true">
          <svg viewBox="0 0 24 24" width="20" height="20"><path d="M12 3l7 3v6c0 4.2-3 7.6-7 9-4-1.4-7-4.8-7-9V6z" fill="none" stroke="currentColor" stroke-width="2" stroke-linejoin="round" /><path d="M9 12l2 2 4-4" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" /></svg>
        </span>
        <h3>{current.title}</h3>
        {#if current.text}<p class="p-muted">{current.text}</p>{/if}
        {#if href}
          <a class="p-btn" {href} target={isExternal(href) ? '_blank' : undefined} rel={isExternal(href) ? 'noopener noreferrer' : undefined}>{current.buttonLabel || block.linkLabel || 'Learn more'}</a>
        {/if}
      </div>
    {/if}
  </div>
</section>

<style>
  .section {
    padding-top: clamp(3rem, 7vw, 5rem);
  }
  .grid {
    display: grid;
    grid-template-columns: minmax(0, 1fr) minmax(0, 1.1fr) minmax(0, 1fr);
    gap: clamp(1.25rem, 3vw, 2.5rem);
    align-items: center;
  }
  .grid.no-pic {
    grid-template-columns: minmax(0, 1fr) minmax(0, 1.4fr);
  }
  .list {
    display: flex;
    flex-direction: column;
    gap: 0.5rem;
  }
  [role='tab'] {
    text-align: start;
    min-height: 3rem;
    padding: 0.625rem 1.125rem;
    border: 0;
    border-radius: var(--p-radius);
    background: transparent;
    color: var(--p-muted);
    font: 600 0.9375rem/1.3 var(--p-heading-font);
    cursor: pointer;
  }
  [role='tab']:hover {
    background: var(--p-fill);
    color: var(--p-ink);
  }
  [role='tab'][aria-selected='true'] {
    background: var(--p-ink);
    color: #fff;
  }
  .pic {
    border-radius: var(--p-radius-xl);
    background: var(--p-fill);
    aspect-ratio: 4 / 5;
    display: grid;
    place-items: center;
    overflow: hidden;
  }
  .pic img {
    width: 100%;
    height: 100%;
    object-fit: contain;
  }
  .mark {
    display: grid;
    place-items: center;
    width: 2.75rem;
    height: 2.75rem;
    border-radius: 50%;
    background: var(--p-ink);
    color: #fff;
    margin-bottom: 1rem;
  }
  .panel h3 {
    font-size: 1.375rem;
  }
  @media (max-width: 900px) {
    .grid,
    .grid.no-pic {
      grid-template-columns: minmax(0, 1fr);
    }
    .list {
      flex-direction: row;
      overflow-x: auto;
      scrollbar-width: none;
      margin: 0 calc(-1 * var(--p-gutter));
      padding: 0 var(--p-gutter);
    }
    .list::-webkit-scrollbar {
      display: none;
    }
    [role='tab'] {
      flex: none;
      white-space: nowrap;
      border-radius: 999px;
      background: var(--p-fill);
      min-height: 2.75rem;
    }
    .pic {
      aspect-ratio: 4 / 3;
    }
  }
</style>
