<script lang="ts">
  /**
   * Front page of the news section (also used per category):
   * date line + big title, section tabs, a "Recommended" strip,
   * the cover story with the latest headlines beside it, then the rest.
   */
  import type { Article } from '@arabicdiraco/sdk';
  import CoverArt from '$components/audio/CoverArt.svelte';
  import EmptyState from '$components/common/EmptyState.svelte';
  import BreakingTicker from './BreakingTicker.svelte';
  import CoverStory from './CoverStory.svelte';
  import NewsThumb from './NewsThumb.svelte';
  import {
    articleHref,
    articleImage,
    kicker,
    linkAttrs,
    categoryHref,
    newsCategories,
    shortDate,
    todayLine
  } from '$lib/news/articleView';

  export let title = 'News';
  export let category = '';
  export let articles: Article[] = [];
  export let featured: Article[] = [];
  export let breaking: Article[] = [];
  export let totalCount = 0;
  export let currentPage = 1;
  export let pageSize = 12;
  export let query = '';

  $: base = categoryHref(category);
  $: totalPages = Math.max(1, Math.ceil(totalCount / pageSize));
  $: firstPage = currentPage === 1 && !query;
  $: cover = firstPage ? articles[0] : undefined;
  $: latest = firstPage ? articles.slice(1, 6) : [];
  $: rest = firstPage ? articles.slice(6) : articles;
  $: recommended = firstPage ? featured.filter((a) => a.id !== cover?.id).slice(0, 8) : [];

  function pageHref(p: number): string {
    const params = new URLSearchParams();
    if (query) params.set('q', query);
    if (p > 1) params.set('page', String(p));
    const qs = params.toString();
    return qs ? `${base}?${qs}` : base;
  }
</script>

{#if firstPage && breaking.length > 0}
  <BreakingTicker articles={breaking} />
{/if}

<div class="au-page news">
  <header class="au-hero">
    <div>
      <p class="nw-date">{todayLine()}</p>
      <h1 class="au-hero-big">{title}</h1>
    </div>
  </header>

  <nav class="nw-tabs" aria-label="News sections">
    {#each newsCategories as c}
      <a href={categoryHref(c.slug)} class:active={c.slug === category} aria-current={c.slug === category ? 'page' : undefined}>{c.name}</a>
    {/each}
  </nav>

  {#if articles.length === 0}
    <div class="nw-empty">
      <EmptyState
        title={query ? `Nothing found for “${query}”` : 'No stories yet'}
        description={query ? 'Try another word, or browse the sections above.' : 'There are no stories in this section right now.'}
      />
    </div>
  {:else}
    {#if recommended.length > 0}
      <section class="au-section" aria-labelledby="nw-rec">
        <div class="au-section-head">
          <h2 class="au-section-title" id="nw-rec">Recommended</h2>
        </div>
        <ul class="au-strip">
          {#each recommended as a (a.id)}
            <li><NewsThumb article={a} /></li>
          {/each}
        </ul>
      </section>
    {/if}

    {#if cover}
      <section class="au-section nw-top" aria-labelledby="nw-cover">
        <div>
          <div class="au-section-head">
            <h2 class="au-section-title" id="nw-cover">Cover story</h2>
          </div>
          <CoverStory article={cover} />
        </div>

        {#if latest.length > 0}
          <aside aria-labelledby="nw-latest">
            <div class="au-section-head">
              <h2 class="au-section-title" id="nw-latest">Latest</h2>
              {#if rest.length > 0}<a class="au-see-all" href="#nw-more">{rest.length} more stories ↓</a>{/if}
            </div>
            <ul class="au-list one">
              {#each latest as a (a.id)}
                <li class="au-row">
                  <div class="au-row-art"><CoverArt title={a.title} image={articleImage(a)} showTitle={false} /></div>
                  <div class="au-row-main">
                    <h3 class="au-row-title wrap"><a href={articleHref(a)} {...linkAttrs(a)}>{a.title}</a></h3>
                    <p class="au-meta">
                      <span>{kicker(a)}</span><span class="sep"></span><span>{shortDate(a.publishedAtUtc)}</span>
                    </p>
                  </div>
                </li>
              {/each}
            </ul>
          </aside>
        {/if}
      </section>
    {/if}

    {#if rest.length > 0}
      <section class="au-section" id="nw-more" aria-labelledby="nw-more-title">
        <div class="au-section-head">
          <h2 class="au-section-title" id="nw-more-title">{query ? `Results for “${query}”` : firstPage ? 'More stories' : 'Stories'}</h2>
        </div>
        <ul class="nw-grid">
          {#each rest as a (a.id)}
            <li><CoverStory article={a} size="sm" /></li>
          {/each}
        </ul>
      </section>
    {/if}

    {#if totalPages > 1}
      <nav class="nw-pages" aria-label="Pages">
        {#if currentPage > 1}<a class="au-round sm ghost" href={pageHref(currentPage - 1)} aria-label="Previous page"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="m15 6-6 6 6 6" /></svg></a>{/if}
        <span>Page {currentPage} of {totalPages}</span>
        {#if currentPage < totalPages}<a class="au-round sm" href={pageHref(currentPage + 1)} aria-label="Next page"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="m9 6 6 6-6 6" /></svg></a>{/if}
      </nav>
    {/if}
  {/if}
</div>

<style>
  .nw-date {
    margin: 0 0 0.375rem;
    font-size: 0.9375rem;
    font-weight: 500;
    color: var(--ad-muted);
  }

  .nw-tabs {
    display: flex;
    gap: 0.5rem;
    overflow-x: auto;
    scrollbar-width: none;
    margin: 0 -1.25rem;
    padding: 0 1.25rem 0.25rem;
  }

  .nw-tabs::-webkit-scrollbar {
    display: none;
  }

  .nw-tabs a {
    flex: 0 0 auto;
    padding: 0.5rem 1rem;
    border-radius: 999px;
    background: var(--ad-fill);
    font-size: 0.9375rem;
    font-weight: 600;
    color: var(--ad-navy);
    text-decoration: none;
    transition: background 0.15s ease, color 0.15s ease;
  }

  .nw-tabs a:hover {
    background: var(--ad-fill-hover);
  }

  .nw-tabs a.active {
    background: var(--ad-navy);
    color: #ffffff;
  }



  .nw-top {
    display: grid;
    grid-template-columns: minmax(0, 1.7fr) minmax(0, 1fr);
    gap: 3rem;
    align-items: start;
  }


  .nw-grid {
    list-style: none;
    margin: 0;
    padding: 0;
    display: grid;
    grid-template-columns: repeat(3, minmax(0, 1fr));
    gap: 2.5rem 1.75rem;
  }

  .nw-pages {
    display: flex;
    justify-content: center;
    align-items: center;
    gap: 1rem;
    margin-top: 3rem;
    font-size: 0.9375rem;
    color: var(--ad-muted);
  }

  .nw-empty {
    margin-top: 2rem;
  }

  @media (max-width: 960px) {
    .nw-top {
      grid-template-columns: minmax(0, 1fr);
      gap: 2.5rem;
    }

    .nw-grid {
      grid-template-columns: repeat(2, minmax(0, 1fr));
    }
  }

  @media (max-width: 560px) {
    .nw-grid {
      grid-template-columns: minmax(0, 1fr);
    }
  }
</style>
