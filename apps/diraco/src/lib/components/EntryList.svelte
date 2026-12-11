<script lang="ts">
  import { lang, link, t } from '$lib/i18n';
  import type { SiteEntry } from '@arabicdiraco/sdk';
  import Icon from './Icon.svelte';
  import { entryHref, entryIcon, formatDate, isExternal } from '$lib/content';

  export let entries: SiteEntry[];
  /** cards | rows | list | people | news | showcase */
  export let layout = 'cards';
</script>

{#if layout === 'rows' || layout === 'news'}
  <ul class="ad-rows">
    {#each entries as entry (entry.id)}
      {@const href = entryHref(entry)}
      <li>
        <svelte:element
          this={href ? 'a' : 'div'}
          class="ad-row"
          href={$link(href) ?? undefined}
          rel={isExternal(href) ? 'noopener' : undefined}
          target={isExternal(href) ? '_blank' : undefined}
        >
          {#if layout === 'news' && entry.imageUrl}
            <img class="row-thumb" src={entry.imageUrl} alt="" loading="lazy" />
          {:else if layout !== 'news'}
            <span class="ad-icon">
              {#if entry.imageUrl}<img src={entry.imageUrl} alt="" class="icon-img" />{:else}<Icon name={entryIcon(entry)} />{/if}
            </span>
          {/if}
          <div class="ad-row-body">
            {#if layout === 'news'}
              <p class="ad-meta">{[entry.kicker, formatDate(entry.publishedAtUtc, $lang)].filter(Boolean).join(' · ')}</p>
            {:else if entry.kicker}
              <p class="ad-kicker">{entry.kicker}</p>
            {/if}
            <h3>{entry.title}</h3>
            {#if entry.summary}<p>{entry.summary}</p>{/if}
          </div>
          {#if href}<span class="ad-row-arrow" aria-hidden="true">{isExternal(href) ? $t('visit') : $t('readMore')}</span>{/if}
        </svelte:element>
      </li>
    {/each}
  </ul>
{:else if layout === 'list'}
  <ul class="plain-list">
    {#each entries as entry (entry.id)}
      <li>
        <span class="ad-icon"><Icon name={entryIcon(entry)} /></span>
        <div>
          <h3>{entry.title}</h3>
          {#if entry.summary}<p>{entry.summary}</p>{/if}
        </div>
      </li>
    {/each}
  </ul>
{:else if layout === 'showcase'}
  <div class="showcase">
    {#each entries as entry, i (entry.id)}
      {@const href = entryHref(entry)}
      <svelte:element
        this={href ? 'a' : 'article'}
        class="tile tile--{i % 3}"
        href={$link(href) ?? undefined}
        rel={isExternal(href) ? 'noopener' : undefined}
        target={isExternal(href) ? '_blank' : undefined}
      >
        <div class="tile-top">
          <span class="tile-number" aria-hidden="true">{String(i + 1).padStart(2, '0')}</span>
          {#if !entry.imageUrl}<span class="tile-icon"><Icon name={entryIcon(entry)} /></span>{/if}
        </div>
        {#if entry.imageUrl}
          <div class="tile-art photo"><img src={entry.imageUrl} alt="" loading="lazy" /></div>
        {/if}
        <div class="tile-text">
          {#if entry.kicker}<p class="tile-kicker">{entry.kicker}</p>{/if}
          <h3 class="tile-title">{entry.title}</h3>
          {#if entry.summary}<p class="tile-summary">{entry.summary}</p>{/if}
        </div>
      </svelte:element>
    {/each}
  </div>
{:else if layout === 'people'}
  <div class="ad-cards">
    {#each entries as entry (entry.id)}
      <article class="ad-card person">
        <div class="portrait">
          {#if entry.imageUrl}<img src={entry.imageUrl} alt="" loading="lazy" />{:else}<Icon name="user" />{/if}
        </div>
        <h3>{entry.title}</h3>
        {#if entry.kicker}<p class="role">{entry.kicker}</p>{/if}
        {#if entry.summary}<p>{entry.summary}</p>{/if}
      </article>
    {/each}
  </div>
{:else}
  <div class="ad-cards" class:ad-cards--3={entries.length === 3}>
    {#each entries as entry (entry.id)}
      {@const href = entryHref(entry)}
      <svelte:element
        this={href ? 'a' : 'article'}
        class="ad-card"
        href={$link(href) ?? undefined}
        rel={isExternal(href) ? 'noopener' : undefined}
        target={isExternal(href) ? '_blank' : undefined}
      >
        {#if entry.imageUrl}
          <div class="ad-card-media"><img src={entry.imageUrl} alt="" loading="lazy" /></div>
        {:else}
          <span class="ad-icon"><Icon name={entryIcon(entry)} /></span>
        {/if}
        {#if entry.kicker}<p class="ad-kicker card-kicker">{entry.kicker}</p>{/if}
        <h3>{entry.title}</h3>
        {#if entry.summary}<p>{entry.summary}</p>{/if}
        {#if href}<span class="ad-card-more">{isExternal(href) ? $t('visitWebsite') : $t('learnMore')}</span>{/if}
      </svelte:element>
    {/each}
  </div>
{/if}

<style>
  /* Showcase: numbered navy tiles with a gold line icon, title and short description */
  .showcase {
    display: grid;
    grid-template-columns: repeat(3, minmax(0, 1fr));
    gap: 1.25rem;
  }

  .tile {
    position: relative;
    display: flex;
    flex-direction: column;
    gap: 1.5rem;
    min-height: 15rem;
    padding: 1.625rem;
    border-radius: 6px;
    overflow: hidden;
    background: var(--ad-navy);
    border: 1px solid rgba(255, 255, 255, 0.06);
    text-decoration: none;
    color: #fff;
    transition: transform 0.2s ease, box-shadow 0.2s ease;
  }

  /* A gold line grows along the top on hover */
  .tile::before {
    content: '';
    position: absolute;
    top: 0;
    left: 0;
    right: 0;
    height: 2px;
    background: var(--ad-gold);
    transform: scaleX(0);
    transform-origin: left center;
    transition: transform 0.3s ease;
  }

  a.tile:hover {
    transform: translateY(-3px);
    box-shadow: 0 14px 30px rgba(14, 42, 63, 0.22);
  }

  a.tile:hover::before,
  a.tile:focus-visible::before {
    transform: scaleX(1);
  }

  .tile--1 {
    background: #12344d;
  }

  .tile--2 {
    background: #173d5a;
  }

  .tile-top {
    display: flex;
    align-items: center;
    justify-content: space-between;
  }

  .tile-number {
    font-family: var(--ad-heading-font);
    font-size: 0.875rem;
    font-weight: 600;
    letter-spacing: 0.08em;
    color: var(--ad-gold-light);
  }

  .tile-text {
    margin-top: auto;
  }

  .tile-kicker {
    margin: 0 0 0.375rem;
    font-size: 0.75rem;
    font-weight: 600;
    letter-spacing: 0.1em;
    text-transform: uppercase;
    color: rgba(255, 255, 255, 0.62);
  }

  .tile-title {
    margin: 0;
    font-family: var(--ad-heading-font);
    font-size: clamp(1.25rem, 1.9vw, 1.5rem);
    font-weight: 700;
    line-height: 1.2;
    color: inherit;
  }

  .tile-summary {
    margin-top: 0.625rem;
    font-size: 0.9375rem;
    line-height: 1.55;
    color: rgba(255, 255, 255, 0.74);
  }

  .tile-art.photo {
    height: 9rem;
    margin: 0 -1.625rem;
  }

  .tile-art img {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  .tile-icon {
    display: grid;
    place-items: center;
    width: 3rem;
    height: 3rem;
    border-radius: 50%;
    border: 1px solid rgba(220, 195, 150, 0.45);
    color: var(--ad-gold-light);
  }

  .tile-icon :global(svg) {
    width: 1.5rem;
    height: 1.5rem;
  }

  @media (max-width: 1000px) and (min-width: 761px) {
    .showcase {
      grid-template-columns: repeat(2, minmax(0, 1fr));
    }
  }

  /* Phones: one sideways-scrolling row of tiles */
  @media (max-width: 760px) {
    .showcase {
      display: flex;
      gap: 0.875rem;
      overflow-x: auto;
      scroll-snap-type: x mandatory;
      margin: 0 -1.25rem;
      padding: 0 1.25rem 0.5rem;
      scrollbar-width: none;
    }

    .showcase::-webkit-scrollbar {
      display: none;
    }

    .tile {
      flex: 0 0 78%;
      min-height: 16rem;
      scroll-snap-align: start;
    }
  }

  .card-kicker {
    margin: 0.5rem 0 0;
  }

  .row-thumb {
    width: 7.5rem;
    aspect-ratio: 4 / 3;
    object-fit: cover;
    border-radius: 8px;
    flex-shrink: 0;
  }

  .icon-img {
    width: 100%;
    height: 100%;
    object-fit: contain;
    border-radius: 8px;
  }

  .plain-list {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(15rem, 1fr));
    gap: 1rem 1.5rem;
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .plain-list li {
    display: flex;
    gap: 0.875rem;
    align-items: flex-start;
  }

  .plain-list h3 {
    font-size: 1rem;
  }

  .plain-list p {
    font-size: 0.875rem;
    color: var(--ad-muted);
  }

  .portrait {
    width: 4.5rem;
    height: 4.5rem;
    border-radius: 50%;
    overflow: hidden;
    background: var(--ad-icon-bg);
    color: var(--ad-palm);
    display: flex;
    align-items: center;
    justify-content: center;
    margin-bottom: 0.5rem;
  }

  .portrait img {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  .portrait :global(svg) {
    width: 1.75rem;
    height: 1.75rem;
  }

  .role {
    color: var(--ad-palm) !important;
    font-weight: 500;
    margin-top: -0.25rem !important;
  }

  @media (max-width: 640px) {
    .row-thumb {
      width: 5.5rem;
    }

    .ad-row-arrow {
      display: none;
    }
  }
</style>
