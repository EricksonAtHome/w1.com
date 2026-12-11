<script lang="ts">
  import type { SiteEntry } from '@arabicdiraco/sdk';
  import CorporateIcon from './CorporateIcon.svelte';
  import { entryHref, entryIcon, formatDate, isExternal } from '$lib/corporate/content';

  export let entries: SiteEntry[];
  /** cards | showcase | rows | news | list | people */
  export let layout = 'cards';

  $: asRows = layout === 'rows' || layout === 'news' || layout === 'list';
</script>

{#if asRows}
  <ul class="au-list one co-rows">
    {#each entries as entry (entry.id)}
      {@const href = entryHref(entry)}
      <li class="au-row">
        <span class="co-row-icon">
          {#if entry.imageUrl}<img src={entry.imageUrl} alt="" loading="lazy" />{:else}<CorporateIcon name={entryIcon(entry)} />{/if}
        </span>
        <div class="au-row-main">
          <p class="au-row-title wrap">
            {#if href}
              <a {href} rel={isExternal(href) ? 'noopener' : undefined} target={isExternal(href) ? '_blank' : undefined}>{entry.title}</a>
            {:else}
              {entry.title}
            {/if}
          </p>
          {#if layout === 'news'}
            <p class="au-meta">{[entry.kicker, formatDate(entry.publishedAtUtc)].filter(Boolean).join(' · ')}</p>
          {:else if entry.summary}
            <p class="co-row-text">{entry.summary}</p>
          {/if}
        </div>
      </li>
    {/each}
  </ul>
{:else}
  <ul class="co-grid" class:co-grid--people={layout === 'people'}>
    {#each entries as entry, i (entry.id)}
      {@const href = layout === 'people' ? null : entryHref(entry)}
      <li>
        <svelte:element
          this={href ? 'a' : 'article'}
          class="ad-card co-card"
          href={href ?? undefined}
          rel={isExternal(href) ? 'noopener' : undefined}
          target={isExternal(href) ? '_blank' : undefined}
        >
          <div class="co-card-top">
            {#if layout === 'people'}
              <span class="co-portrait">{#if entry.imageUrl}<img src={entry.imageUrl} alt="" loading="lazy" />{:else}<CorporateIcon name="user" />{/if}</span>
            {:else if entry.imageUrl}
              <img class="co-card-image" src={entry.imageUrl} alt="" loading="lazy" />
            {:else}
              <span class="co-icon"><CorporateIcon name={entryIcon(entry)} /></span>
            {/if}
            {#if layout === 'showcase'}<span class="co-number" aria-hidden="true">{String(i + 1).padStart(2, '0')}</span>{/if}
          </div>
          {#if entry.kicker}<p class="ad-kicker co-kicker">{entry.kicker}</p>{/if}
          <h3>{entry.title}</h3>
          {#if entry.summary}<p class="co-card-text">{entry.summary}</p>{/if}
          {#if href}<span class="co-more">{isExternal(href) ? 'Visit website' : 'Learn more'}</span>{/if}
        </svelte:element>
      </li>
    {/each}
  </ul>
{/if}

<style>
  .co-grid {
    list-style: none;
    margin: 0;
    padding: 0;
    display: grid;
    grid-template-columns: repeat(3, minmax(0, 1fr));
    gap: 1rem;
  }

  .co-grid > li {
    min-width: 0;
    display: flex;
  }

  .co-card {
    flex: 1;
    padding: 1.5rem;
  }

  .co-card-top {
    display: flex;
    align-items: flex-start;
    justify-content: space-between;
    margin-bottom: 0.75rem;
  }

  .co-icon,
  .co-portrait,
  .co-row-icon {
    display: grid;
    place-items: center;
    width: 3rem;
    height: 3rem;
    border-radius: var(--radius-full);
    background: var(--ad-fill);
    color: var(--ad-ink);
    overflow: hidden;
  }

  .co-icon :global(svg),
  .co-portrait :global(svg),
  .co-row-icon :global(svg) {
    width: 1.375rem;
    height: 1.375rem;
  }

  .co-portrait {
    width: 4.5rem;
    height: 4.5rem;
  }

  .co-portrait img,
  .co-row-icon img {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  .co-card-image {
    width: 100%;
    aspect-ratio: 16 / 10;
    object-fit: cover;
    border-radius: var(--radius-md);
  }

  .co-number {
    font-family: var(--ad-heading-font);
    font-size: 0.875rem;
    font-weight: 700;
    color: var(--ad-muted);
  }

  .co-kicker {
    margin: 0;
  }

  .co-card h3 {
    font-family: var(--ad-heading-font);
    font-size: 1.0625rem;
    font-weight: 700;
    line-height: 1.3;
    letter-spacing: -0.015em;
  }

  .co-more {
    margin-top: auto;
    padding-top: 0.75rem;
    font-size: 0.875rem;
    font-weight: 600;
    color: var(--ad-ink);
  }

  .co-rows .au-row {
    align-items: flex-start;
  }

  .co-row-icon {
    flex: 0 0 3rem;
  }

  .co-row-text {
    margin: 0.25rem 0 0;
    font-size: 0.9375rem;
    line-height: 1.5;
    color: var(--ad-muted);
  }

  @media (max-width: 900px) {
    .co-grid {
      grid-template-columns: repeat(2, minmax(0, 1fr));
    }
  }

  /* Phones: one row of cards that scrolls sideways (the cards keep their rounded corners) */
  @media (max-width: 640px) {
    .co-grid {
      grid-auto-flow: column;
      grid-template-columns: none;
      grid-auto-columns: 78%;
      overflow-x: auto;
      scroll-snap-type: x mandatory;
      margin: 0 -1.25rem;
      padding: 0.25rem 1.25rem 0.75rem;
      scroll-padding-inline: 1.25rem;
    }

    .co-grid > li {
      scroll-snap-align: start;
    }
  }
</style>
