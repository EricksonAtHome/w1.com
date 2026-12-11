<script lang="ts">
  import { onMount, tick } from 'svelte';
  import type { Article } from '@arabicdiraco/sdk';

  export let items: Article[] = [];
  export let articles: Article[] = [];

  $: displayItems = articles.length > 0 ? articles : items;

  // Scroll speed of the running headline, in pixels per second.
  const SPEED = 50;

  let viewport: HTMLDivElement;
  let track: HTMLDivElement;
  let moving = false;
  let duration = 20;

  // Headlines only run when they are wider than the bar and the visitor
  // has not asked for reduced motion; otherwise they stay still (swipeable).
  async function measure() {
    if (!viewport || !track) return;
    const reduce = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    moving = false;
    await tick();
    const width = track.scrollWidth;
    if (!reduce && width > viewport.clientWidth + 1) {
      duration = Math.max(8, width / SPEED);
      moving = true;
    }
  }

  onMount(() => {
    measure();
    const observer = new ResizeObserver(() => measure());
    observer.observe(viewport);
    return () => observer.disconnect();
  });

  $: if (displayItems) measure();
</script>

{#if displayItems && displayItems.length > 0}
  <div class="breaking-ticker" role="region" aria-label="Breaking News">
    <div class="ticker-inner container">
      <div class="badge badge-breaking">BREAKING</div>
      <div class="ticker-viewport" class:moving bind:this={viewport}>
        <div class="ticker-run" style="--ticker-duration: {duration}s">
          <div class="ticker-items" bind:this={track}>
            {#each displayItems as item, idx}
              <a href="/news/{item.slug}" class="ticker-link">
                <span class="ticker-title">{item.title}</span>
                {#if moving || idx < displayItems.length - 1}
                  <span class="ticker-separator" aria-hidden="true">•</span>
                {/if}
              </a>
            {/each}
          </div>
          {#if moving}
            <!-- second copy so the loop runs on without a jump; hidden from screen readers -->
            <div class="ticker-items" aria-hidden="true">
              {#each displayItems as item}
                <a href="/news/{item.slug}" class="ticker-link" tabindex="-1">
                  <span class="ticker-title">{item.title}</span>
                  <span class="ticker-separator">•</span>
                </a>
              {/each}
            </div>
          {/if}
        </div>
      </div>
    </div>
  </div>
{/if}

<style>
  .breaking-ticker {
    background: #f8eaea;
    border-bottom: 1px solid rgba(192, 57, 43, 0.2);
    padding: 0.5rem 0;
  }

  .ticker-inner {
    display: flex;
    align-items: center;
    gap: 1rem;
    overflow: hidden;
  }

  .ticker-viewport {
    flex: 1;
    min-width: 0;
    overflow-x: auto;
    scrollbar-width: none;
    -ms-overflow-style: none;
  }

  .ticker-viewport::-webkit-scrollbar {
    display: none;
  }

  /* while running, the headlines fade out at the edges instead of being cut off */
  .ticker-viewport.moving {
    overflow: hidden;
    -webkit-mask-image: linear-gradient(to right, transparent, #000 1rem, #000 calc(100% - 1.5rem), transparent);
    mask-image: linear-gradient(to right, transparent, #000 1rem, #000 calc(100% - 1.5rem), transparent);
  }

  .ticker-run {
    display: flex;
    width: max-content;
  }

  .moving .ticker-run {
    animation: ticker-scroll var(--ticker-duration) linear infinite;
  }

  /* stop to read or click */
  .moving:hover .ticker-run,
  .moving:focus-within .ticker-run,
  .moving:active .ticker-run {
    animation-play-state: paused;
  }

  @keyframes ticker-scroll {
    from {
      transform: translateX(0);
    }
    to {
      transform: translateX(-50%);
    }
  }

  .ticker-items {
    display: flex;
    align-items: center;
    gap: 1rem;
    white-space: nowrap;
  }

  .moving .ticker-items {
    padding-right: 1rem;
  }

  .ticker-link {
    display: inline-flex;
    align-items: center;
    gap: 0.75rem;
    font-size: 0.875rem;
    font-weight: 600;
    color: var(--text-primary);
  }

  .ticker-link:hover .ticker-title {
    color: var(--danger);
    text-decoration: underline;
  }

  .ticker-separator {
    color: var(--text-muted);
  }
</style>
