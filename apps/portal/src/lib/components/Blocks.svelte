<script lang="ts">
  import type { Site, SiteBlock, SiteEntry, SitePage } from '@arabicdiraco/sdk';
  import Prose from './Prose.svelte';
  import Band from './blocks/Band.svelte';
  import CoverHero from './blocks/CoverHero.svelte';
  import SplitHero from './blocks/SplitHero.svelte';
  import Faq from './blocks/Faq.svelte';
  import Features from './blocks/Features.svelte';
  import Pricing from './blocks/Pricing.svelte';
  import Showcase from './blocks/Showcase.svelte';
  import Tabs from './blocks/Tabs.svelte';
  import Testimonials from './blocks/Testimonials.svelte';
  import { collectionKey } from '$lib/collections';
  import { isExternal, safeHref, telHref } from '$lib/text';

  let {
    page,
    site,
    collections = {}
  }: { page: SitePage; site: Site | null; collections?: Record<string, SiteEntry[]> } = $props();

  const KNOWN = new Set(['hero', 'text', 'split', 'cards', 'collection', 'notice', 'cta', 'contacts', 'contactDetails']);
  /** Landing-page sections with their own layout (and their own width: the band runs across the window). */
  const SECTIONS = new Set(['showcase', 'tabs', 'features', 'band', 'pricing', 'testimonials', 'faq']);
  const hasItems = (block: SiteBlock, check: (i: NonNullable<SiteBlock['items']>[number]) => unknown) => (block.items ?? []).some(check);

  function entriesFor(block: SiteBlock): SiteEntry[] {
    const list = collections[collectionKey(block)] ?? [];
    if (!block.filter) return list;
    const wanted = block.filter.trim().toLowerCase();
    return list.filter((e) => (e.kicker ?? '').trim().toLowerCase() === wanted);
  }

  /** Blocks this portal doesn't know, and collections with nothing to show, are left out rather than shown broken. */
  function visible(block: SiteBlock) {
    if (SECTIONS.has(block.type)) {
      switch (block.type) {
        case 'band': return hasItems(block, (i) => i.title || i.imageUrl) || !!block.body || !!block.buttonLabel;
        case 'testimonials': return hasItems(block, (i) => i.text && i.title);
        case 'features': return hasItems(block, (i) => i.title || i.text);
        case 'showcase': return hasItems(block, (i) => i.title || i.imageUrl);
        default: return hasItems(block, (i) => i.title);
      }
    }
    if (!KNOWN.has(block.type) || block.type === 'hero') return false;
    if (block.type === 'collection') return entriesFor(block).length > 0 || !!block.intro || !!block.emptyText;
    if (block.type === 'contactDetails') return !!(site?.address || site?.contactEmail || site?.contactPhone || block.emptyText);
    return true;
  }

  const hero = $derived(page.sections?.find((b) => b.type === 'hero'));
  const blocks = $derived((page.sections ?? []).filter(visible));
</script>

{#if hero?.variant === 'cover'}
  <CoverHero {page} block={hero} />
{:else if hero?.variant === 'split'}
  <SplitHero {page} block={hero} />
{:else}
<header class="hero">
  <div class="p-wrap hero-inner" class:has-image={!!page.heroImageUrl}>
    <div>
      {#if page.kicker}<p class="kicker">{page.kicker}</p>{/if}
      <h1>{page.title}</h1>
      {#if page.summary}<p class="summary">{page.summary}</p>{/if}
      {#if hero && ((hero.buttonLabel && safeHref(hero.buttonHref)) || (hero.linkLabel && safeHref(hero.linkHref)))}
        <div class="actions">
          {#if hero.buttonLabel && safeHref(hero.buttonHref)}<a class="p-btn" href={safeHref(hero.buttonHref)}>{hero.buttonLabel}</a>{/if}
          {#if hero.linkLabel && safeHref(hero.linkHref)}<a class="p-btn p-btn--soft" href={safeHref(hero.linkHref)}>{hero.linkLabel}</a>{/if}
        </div>
      {/if}
    </div>
    {#if page.heroImageUrl}<img class="hero-image" src={page.heroImageUrl} alt="" />{/if}
  </div>
</header>
{/if}

{#each blocks as block, index}
  {#if block.type === 'showcase'}
    <Showcase {block} />
  {:else if block.type === 'tabs'}
    <Tabs {block} {index} />
  {:else if block.type === 'features'}
    <Features {block} />
  {:else if block.type === 'band'}
    <Band {block} />
  {:else if block.type === 'pricing'}
    <Pricing {block} />
  {:else if block.type === 'testimonials'}
    <Testimonials {block} />
  {:else if block.type === 'faq'}
    <Faq {block} />
  {:else}
  <section class="block p-wrap" class:cta={block.type === 'cta'}>
    {#if block.type === 'notice'}
      <div class="notice" role="note">
        {#if block.heading}<h2>{block.heading}</h2>{/if}
        <Prose text={block.body} />
      </div>
    {:else if block.type === 'cta'}
      <div class="cta-box">
        {#if block.heading}<h2>{block.heading}</h2>{/if}
        {#if block.body}<p>{block.body}</p>{/if}
        <div class="actions">
          {#if block.buttonLabel && safeHref(block.buttonHref)}<a class="p-btn" href={safeHref(block.buttonHref)}>{block.buttonLabel}</a>{/if}
          {#if block.linkLabel && safeHref(block.linkHref)}<a class="p-link" href={safeHref(block.linkHref)}>{block.linkLabel}</a>{/if}
        </div>
      </div>
    {:else}
      {#if block.heading || (block.type !== 'split' && block.linkLabel && safeHref(block.linkHref))}
        <div class="block-head">
          {#if block.heading}<h2>{block.heading}</h2>{/if}
          {#if block.type !== 'split' && block.linkLabel && safeHref(block.linkHref)}
            <a class="p-link" href={safeHref(block.linkHref)}>{block.linkLabel}</a>
          {/if}
        </div>
      {/if}
      {#if block.intro}<p class="intro p-muted">{block.intro}</p>{/if}

      {#if block.type === 'text'}
        <Prose text={block.body} />
      {:else if block.type === 'split'}
        <div class="split" class:has-image={!!block.imageUrl}>
          <div>
            <Prose text={block.body} />
            {#if block.linkLabel && safeHref(block.linkHref)}<p><a class="p-link" href={safeHref(block.linkHref)}>{block.linkLabel}</a></p>{/if}
          </div>
          {#if block.imageUrl}<img src={block.imageUrl} alt="" loading="lazy" />{/if}
        </div>
      {:else if block.type === 'cards'}
        <div class="cards">
          {#each block.items ?? [] as item}
            {@const href = safeHref(item.href)}
            <svelte:element
              this={href ? 'a' : 'article'}
              class="card"
              {href}
              target={isExternal(href) ? '_blank' : undefined}
              rel={isExternal(href) ? 'noopener noreferrer' : undefined}
            >
              {#if item.title}<h3>{item.title}</h3>{/if}
              {#if item.text}<p class="p-muted">{item.text}</p>{/if}
            </svelte:element>
          {/each}
        </div>
      {:else if block.type === 'collection'}
        {@const entries = entriesFor(block)}
        {#if entries.length}
          <div class="cards">
            {#each entries as entry}
              {@const href = safeHref(entry.link)}
              <svelte:element
                this={href ? 'a' : 'article'}
                class="card"
                {href}
                target={isExternal(href) ? '_blank' : undefined}
                rel={isExternal(href) ? 'noopener noreferrer' : undefined}
              >
                {#if entry.imageUrl}<img class="card-image" src={entry.imageUrl} alt="" loading="lazy" />{/if}
                {#if entry.kicker}<p class="kicker">{entry.kicker}</p>{/if}
                <h3>{entry.title}</h3>
                {#if entry.summary}<p class="p-muted">{entry.summary}</p>{/if}
                {#if entry.fields?.length}
                  <dl class="facts small">
                    {#each entry.fields as field}<dt>{field.label}</dt><dd>{field.value}</dd>{/each}
                  </dl>
                {/if}
              </svelte:element>
            {/each}
          </div>
        {:else if block.emptyText}
          <p class="p-muted">{block.emptyText}</p>
        {/if}
      {:else if block.type === 'contacts'}
        <div class="cards">
          {#each block.items ?? [] as item}
            {@const email = item.email || site?.contactEmail}
            {@const phone = item.phone || site?.contactPhone}
            <article class="card">
              {#if item.title}<h3>{item.title}</h3>{/if}
              {#if item.text}<p class="p-muted">{item.text}</p>{/if}
              {#if email}<p><a class="p-link" href="mailto:{email}">{email}</a></p>{/if}
              {#if phone}<p><a class="p-link" href={telHref(phone)}>{phone}</a></p>{/if}
            </article>
          {/each}
        </div>
      {:else if block.type === 'contactDetails'}
        {#if site?.address || site?.contactEmail || site?.contactPhone}
          <dl class="facts">
            {#if site?.address}<dt>Address</dt><dd class="address">{site.address}</dd>{/if}
            {#if site?.contactEmail}<dt>Email</dt><dd><a class="p-link" href="mailto:{site.contactEmail}">{site.contactEmail}</a></dd>{/if}
            {#if site?.contactPhone}<dt>Phone</dt><dd><a class="p-link" href={telHref(site.contactPhone)}>{site.contactPhone}</a></dd>{/if}
          </dl>
        {:else if block.emptyText}
          <p class="p-muted">{block.emptyText}</p>
        {/if}
      {/if}
    {/if}
  </section>
  {/if}
{/each}
{#if blocks.length && SECTIONS.has(blocks[blocks.length - 1].type)}<div class="end"></div>{/if}

<style>
  .hero {
    background: var(--p-band);
    padding: clamp(3rem, 8vw, 5.5rem) 0;
  }
  .hero-inner.has-image {
    display: grid;
    grid-template-columns: minmax(0, 1.2fr) minmax(0, 1fr);
    gap: 2.5rem;
    align-items: center;
  }
  .hero-image {
    border-radius: var(--p-radius-xl);
    width: 100%;
    aspect-ratio: 4 / 3;
    object-fit: cover;
  }
  .kicker {
    color: var(--p-accent);
    font-weight: 600;
    font-size: 0.875rem;
    margin-bottom: 0.5rem;
  }
  .summary {
    font-size: clamp(1.0625rem, 2vw, 1.25rem);
    color: var(--p-muted);
    max-width: 52ch;
  }
  .actions {
    display: flex;
    flex-wrap: wrap;
    gap: 0.75rem;
    align-items: center;
    margin-top: 1.5rem;
  }
  .block {
    padding-top: clamp(2.5rem, 6vw, 4rem);
  }
  .block:last-child {
    padding-bottom: clamp(2.5rem, 6vw, 4rem);
  }
  .end {
    height: clamp(1rem, 3vw, 2rem);
  }
  .block-head {
    display: flex;
    align-items: baseline;
    justify-content: space-between;
    gap: 1rem;
    flex-wrap: wrap;
  }
  .intro {
    max-width: 68ch;
  }
  .split.has-image {
    display: grid;
    grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
    gap: 2.5rem;
    align-items: start;
  }
  .split img {
    border-radius: var(--p-radius-lg);
    width: 100%;
    object-fit: cover;
  }
  .cards {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(min(100%, 260px), 1fr));
    gap: 1rem;
    margin-top: 1rem;
  }
  .card {
    display: block;
    background: var(--p-fill);
    border-radius: var(--p-radius-lg);
    padding: 1.25rem;
    text-decoration: none;
    min-width: 0;
    overflow-wrap: anywhere;
  }
  a.card {
    transition: background 0.15s ease;
  }
  a.card:hover {
    background: var(--p-fill-hover);
  }
  .card p:last-child {
    margin-bottom: 0;
  }
  .card-image {
    border-radius: var(--p-radius);
    aspect-ratio: 16 / 9;
    object-fit: cover;
    width: 100%;
    margin-bottom: 0.875rem;
  }
  .notice {
    background: var(--p-band);
    border-radius: var(--p-radius-lg);
    padding: 1.5rem;
  }
  .cta-box {
    background: var(--p-ink);
    color: #fff;
    border-radius: var(--p-radius-xl);
    padding: clamp(1.75rem, 5vw, 3rem);
  }
  .cta-box h2 {
    color: #fff;
  }
  .cta-box .p-btn {
    background: #fff;
    color: var(--p-ink);
  }
  .cta-box .p-link {
    color: #fff;
    text-decoration-color: rgba(255, 255, 255, 0.4);
  }
  .facts {
    display: grid;
    grid-template-columns: max-content minmax(0, 1fr);
    gap: 0.5rem 1.5rem;
    margin: 1rem 0 0;
  }
  .facts dt {
    color: var(--p-muted);
  }
  .facts dd {
    margin: 0;
    overflow-wrap: anywhere;
  }
  .facts.small {
    font-size: 0.875rem;
    gap: 0.25rem 1rem;
  }
  .address {
    white-space: pre-line;
  }
  @media (max-width: 760px) {
    .hero-inner.has-image,
    .split.has-image {
      grid-template-columns: minmax(0, 1fr);
      gap: 1.5rem;
    }
    .card {
      padding: 1rem;
    }
  }
</style>
