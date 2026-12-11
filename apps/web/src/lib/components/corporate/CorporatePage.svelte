<script lang="ts">
  import type { Site, SiteEntry, SitePage } from '@arabicdiraco/sdk';
  import SeoHead from '$components/common/SeoHead.svelte';
  import CorporateBlocks from './CorporateBlocks.svelte';

  export let page: SitePage;
  export let site: Site | null;
  export let collections: Record<string, SiteEntry[]>;
</script>

<SeoHead title={page.seoTitle || page.title} description={page.seoDescription || page.summary || site?.defaultSeoDescription || undefined} image={page.ogImageUrl || undefined} />

<div class="au-page">
  {#if page.backHref}
    <a class="co-back" href={page.backHref}>
      <svg viewBox="0 0 24 24" width="16" height="16" aria-hidden="true"><path d="M15 6l-6 6 6 6" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" /></svg>
      {page.backLabel || 'Back'}
    </a>
  {/if}

  <header class="au-hero co-hero">
    <div>
      {#if page.kicker}<p class="au-hero-small">{page.kicker}</p>{/if}
      <h1 class="au-hero-big">{page.title}</h1>
      {#if page.summary}<p class="co-summary">{page.summary}</p>{/if}
    </div>
  </header>

  {#if page.heroImageUrl}
    <img class="co-hero-image" src={page.heroImageUrl} alt="" />
  {/if}

  <CorporateBlocks {site} sections={page.sections} {collections} />
</div>

<style>
  .co-hero {
    margin-bottom: 0.5rem;
  }

  .co-summary {
    max-width: 44rem;
    margin: 1.25rem 0 0;
    font-size: 1.125rem;
    line-height: 1.6;
    color: var(--ad-muted);
  }

  .co-hero-image {
    width: 100%;
    max-height: 26rem;
    margin-top: 2rem;
    object-fit: cover;
    border-radius: var(--radius-xl);
  }

  @media (max-width: 640px) {
    .co-hero-image {
      width: calc(100% + 2.5rem);
      margin-inline: -1.25rem;
      border-radius: 0;
    }
  }

  .co-back {
    display: inline-flex;
    align-items: center;
    gap: 0.375rem;
    margin-bottom: 1.25rem;
    font-size: 0.9375rem;
    font-weight: 600;
    color: var(--ad-muted);
    text-decoration: none;
  }

  .co-back:hover {
    color: var(--ad-ink);
  }
</style>
