<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import CorporateText from '$components/corporate/CorporateText.svelte';
  import CorporateEntries from '$components/corporate/CorporateEntries.svelte';
  import CorporateIcon from '$components/corporate/CorporateIcon.svelte';
  import { entryIcon, isExternal } from '$lib/corporate/content';
  import type { PageData } from './$types';

  export let data: PageData;

  $: entry = data.entry;
</script>

<SeoHead title={entry.seoTitle || entry.title} description={entry.seoDescription || entry.summary || undefined} image={entry.imageUrl || undefined} />

<div class="au-page">
  <a class="act-back" href="/group">
    <svg viewBox="0 0 24 24" width="16" height="16" aria-hidden="true"><path d="M15 6l-6 6 6 6" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" /></svg>
    Our Group
  </a>

  <header class="au-hero act-hero">
    <div>
      <p class="au-hero-small">{entry.kicker || 'Business activity'}</p>
      <h1 class="au-hero-big">{entry.title}</h1>
      {#if entry.summary}<p class="act-summary">{entry.summary}</p>{/if}
    </div>
    <span class="act-icon" aria-hidden="true"><CorporateIcon name={entryIcon(entry)} /></span>
  </header>

  {#if entry.imageUrl}<img class="act-image" src={entry.imageUrl} alt="" />{/if}

  {#if entry.body}
    <section class="au-section">
      <h2 class="sr-only">Overview</h2>
      <CorporateText text={entry.body} />
      {#if entry.link}
        <a class="ad-btn ad-btn--auto act-btn" href={entry.link} rel={isExternal(entry.link) ? 'noopener' : undefined}>Learn more about {entry.title}</a>
      {/if}
    </section>
  {/if}

  {#if entry.fields.length}
    <section class="au-section">
      <div class="au-section-head"><h2 class="au-section-title">Key information</h2></div>
      <dl class="act-facts">
        {#each entry.fields as field}
          <dt>{field.label}</dt>
          <dd>{field.value}</dd>
        {/each}
      </dl>
    </section>
  {/if}

  {#if data.others.length}
    <section class="au-section">
      <div class="au-section-head">
        <h2 class="au-section-title">Other activities</h2>
        <a class="au-see-all" href="/group">All activities</a>
      </div>
      <CorporateEntries entries={data.others} layout="cards" />
    </section>
  {/if}
</div>

<style>
  .sr-only {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip: rect(0 0 0 0);
    white-space: nowrap;
  }

  .act-back {
    display: inline-flex;
    align-items: center;
    gap: 0.375rem;
    margin-bottom: 1.25rem;
    font-size: 0.9375rem;
    font-weight: 600;
    color: var(--ad-muted);
    text-decoration: none;
  }

  .act-back:hover {
    color: var(--ad-ink);
  }

  .act-hero {
    align-items: flex-start;
    flex-wrap: nowrap;
    margin-bottom: 0.5rem;
  }

  .act-summary {
    max-width: 44rem;
    margin: 1.25rem 0 0;
    font-size: 1.125rem;
    line-height: 1.6;
    color: var(--ad-muted);
  }

  .act-icon {
    flex: 0 0 auto;
    display: grid;
    place-items: center;
    width: 5rem;
    height: 5rem;
    border-radius: var(--radius-full);
    background: var(--ad-fill);
    color: var(--ad-ink);
  }

  .act-icon :global(svg) {
    width: 2.25rem;
    height: 2.25rem;
  }

  .act-image {
    width: 100%;
    max-height: 26rem;
    margin-top: 2rem;
    object-fit: cover;
    border-radius: var(--radius-xl);
  }

  .act-btn {
    margin-top: 1.5rem;
  }

  .act-facts {
    display: grid;
    grid-template-columns: max-content 1fr;
    gap: 0.75rem 2rem;
    margin: 0;
    padding: 1.5rem;
    border-radius: var(--radius-xl);
    background: var(--ad-band);
  }

  .act-facts dt {
    font-weight: 600;
    color: var(--ad-muted);
  }

  .act-facts dd {
    margin: 0;
    color: var(--ad-ink);
  }

  @media (max-width: 640px) {
    .act-icon {
      display: none;
    }

    /* Big picture and panel run edge to edge with square corners; text stays on the 20px line */
    .act-image,
    .act-facts {
      margin-inline: -1.25rem;
      border-radius: 0;
    }

    .act-image {
      width: calc(100% + 2.5rem);
    }

    .act-facts {
      grid-template-columns: minmax(0, 1fr);
      gap: 0.25rem;
      padding-inline: 1.25rem;
    }

    .act-facts dd {
      margin-bottom: 0.75rem;
    }
  }
</style>
