<script lang="ts">
  import type { Site, SiteBlock, SiteEntry } from '@arabicdiraco/sdk';
  import CorporateIcon from './CorporateIcon.svelte';
  import CorporateText from './CorporateText.svelte';
  import CorporateEntries from './CorporateEntries.svelte';
  import { collectionKey, isExternal } from '$lib/corporate/content';

  export let site: Site | null;
  export let sections: SiteBlock[];
  /** Entries per collection block, keyed by collectionKey(). */
  export let collections: Record<string, SiteEntry[]> = {};

  function entriesFor(block: SiteBlock): SiteEntry[] {
    const list = collections[collectionKey(block)] ?? [];
    if (!block.filter) return list;
    const wanted = block.filter.trim().toLowerCase();
    return list.filter((e) => (e.kicker ?? '').trim().toLowerCase() === wanted);
  }

  function hasContactDetails() {
    return !!(site && (site.address || site.contactEmail || site.contactPhone));
  }

  /** The page header is drawn by the page itself; empty collections without text are left out. */
  function isVisible(block: SiteBlock) {
    if (block.type === 'hero') return false;
    if (block.type === 'collection') return entriesFor(block).length > 0 || !!block.intro || !!block.emptyText;
    return true;
  }

  $: visible = sections.filter(isVisible);
</script>

{#each visible as block}
  {#if block.type === 'notice'}
    <section class="au-section">
      <div class="co-notice" role="note">
        {#if block.heading}<h2>{block.heading}</h2>{/if}
        {#if block.body}<p>{block.body}</p>{/if}
      </div>
    </section>
  {:else if block.type === 'cta'}
    <section class="au-section co-cta">
      <div>
        {#if block.heading}<h2>{block.heading}</h2>{/if}
        {#if block.body}<p>{block.body}</p>{/if}
      </div>
      <div class="co-actions">
        {#if block.buttonLabel && block.buttonHref}
          <a class="ad-btn ad-btn--auto" href={block.buttonHref}>{block.buttonLabel}</a>
        {/if}
        {#if block.linkLabel && block.linkHref}
          <a class="ad-btn ad-btn--auto ad-btn--outline" href={block.linkHref}>{block.linkLabel}</a>
        {/if}
      </div>
    </section>
  {:else}
    <section class="au-section">
      {#if block.heading || (block.linkLabel && block.linkHref && block.type !== 'split')}
        <div class="au-section-head">
          {#if block.heading}<h2 class="au-section-title">{block.heading}</h2>{/if}
          {#if block.linkLabel && block.linkHref && block.type !== 'split'}
            <a class="au-see-all" href={block.linkHref}>{block.linkLabel}</a>
          {/if}
        </div>
      {/if}
      {#if block.intro}<p class="co-intro">{block.intro}</p>{/if}

      {#if block.type === 'text'}
        <CorporateText text={block.body} />
      {:else if block.type === 'split'}
        <div class="co-split" class:has-image={!!block.imageUrl}>
          <div>
            <CorporateText text={block.body} />
            {#if block.linkLabel && block.linkHref}
              <a class="co-link" href={block.linkHref}>{block.linkLabel}</a>
            {/if}
          </div>
          {#if block.imageUrl}<img src={block.imageUrl} alt="" loading="lazy" />{/if}
        </div>
      {:else if block.type === 'cards' || block.type === 'contacts'}
        <ul class="co-tiles">
          {#each block.items ?? [] as item}
            {@const email = block.type === 'contacts' ? item.email || site?.contactEmail : null}
            {@const phone = block.type === 'contacts' ? item.phone || site?.contactPhone : null}
            <li>
              <svelte:element
                this={item.href ? 'a' : 'article'}
                class="ad-card co-tile"
                href={item.href || undefined}
                rel={isExternal(item.href) ? 'noopener' : undefined}
                target={isExternal(item.href) ? '_blank' : undefined}
              >
                <span class="co-tile-icon"><CorporateIcon name={item.icon || (block.type === 'contacts' ? 'mail' : 'globe')} /></span>
                {#if item.title}<h3>{item.title}</h3>{/if}
                {#if item.text}<p>{item.text}</p>{/if}
                {#if email || phone}
                  <span class="co-contact-lines">
                    {#if email}<a href="mailto:{email}">{email}</a>{/if}
                    {#if phone}<a href="tel:{phone.replace(/[^+\d]/g, '')}">{phone}</a>{/if}
                  </span>
                {/if}
              </svelte:element>
            </li>
          {/each}
        </ul>
      {:else if block.type === 'collection'}
        {@const entries = entriesFor(block)}
        {#if entries.length}
          <CorporateEntries {entries} layout={block.layout || 'cards'} />
        {:else if block.emptyText}
          <p class="co-empty">{block.emptyText}</p>
        {/if}
      {:else if block.type === 'contactDetails'}
        {#if site && hasContactDetails()}
          <dl class="co-facts">
            <dt>Company</dt>
            <dd>{site.name}</dd>
            {#if site.address}<dt>Address</dt><dd class="address">{site.address}</dd>{/if}
            {#if site.contactEmail}<dt>Email</dt><dd><a href="mailto:{site.contactEmail}">{site.contactEmail}</a></dd>{/if}
            {#if site.contactPhone}<dt>Phone</dt><dd><a href="tel:{site.contactPhone.replace(/[^+\d]/g, '')}">{site.contactPhone}</a></dd>{/if}
          </dl>
        {:else if block.emptyText}
          <p class="co-empty">{block.emptyText}</p>
        {/if}
      {/if}
    </section>
  {/if}
{/each}

<style>
  .co-intro {
    max-width: 44rem;
    margin: -0.5rem 0 1.25rem;
    font-size: 1rem;
    line-height: 1.6;
    color: var(--ad-muted);
  }

  .co-split {
    display: grid;
    gap: 2rem;
  }

  .co-split.has-image {
    grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
    align-items: center;
  }

  .co-split img {
    width: 100%;
    aspect-ratio: 4 / 3;
    object-fit: cover;
    border-radius: var(--radius-xl);
  }

  .co-link {
    display: inline-block;
    margin-top: 1rem;
    font-weight: 600;
    color: var(--ad-palm);
    text-decoration: none;
  }

  .co-link:hover {
    text-decoration: underline;
  }

  .co-tiles {
    list-style: none;
    margin: 0;
    padding: 0;
    display: grid;
    grid-template-columns: repeat(3, minmax(0, 1fr));
    gap: 1rem;
  }

  .co-tiles > li {
    display: flex;
    min-width: 0;
  }

  .co-tile {
    flex: 1;
    padding: 1.5rem;
  }

  .co-tile-icon {
    display: grid;
    place-items: center;
    width: 3rem;
    height: 3rem;
    margin-bottom: 0.75rem;
    border-radius: var(--radius-full);
    background: var(--ad-fill);
    color: var(--ad-ink);
  }

  .co-tile-icon :global(svg) {
    width: 1.375rem;
    height: 1.375rem;
  }

  .co-tile h3 {
    font-family: var(--ad-heading-font);
    font-size: 1.0625rem;
    font-weight: 700;
    letter-spacing: -0.015em;
  }

  .co-contact-lines {
    display: flex;
    flex-direction: column;
    gap: 0.25rem;
    margin-top: auto;
    padding-top: 0.5rem;
    word-break: break-word;
  }

  .co-contact-lines a,
  .co-facts a {
    font-weight: 600;
    color: var(--ad-palm);
    text-decoration: none;
  }

  /* Grey panels: notice, call to action, contact details, empty lists */
  .co-notice,
  .co-cta,
  .co-facts,
  .co-empty {
    border-radius: var(--radius-xl);
    background: var(--ad-band);
  }

  .co-notice {
    padding: 1.5rem;
  }

  .co-notice h2 {
    margin: 0 0 0.5rem;
    font-family: var(--ad-heading-font);
    font-size: 1.125rem;
    font-weight: 700;
    letter-spacing: -0.015em;
    color: var(--ad-ink);
  }

  .co-notice p {
    margin: 0;
    max-width: 48rem;
    line-height: 1.6;
    color: var(--ad-text);
  }

  .co-cta {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 1.5rem;
    flex-wrap: wrap;
    padding: 2rem;
  }

  .co-cta h2 {
    margin: 0;
    font-family: var(--ad-heading-font);
    font-size: 1.5rem;
    font-weight: 700;
    letter-spacing: -0.015em;
    color: var(--ad-ink);
  }

  .co-cta p {
    max-width: 36rem;
    margin: 0.5rem 0 0;
    line-height: 1.6;
    color: var(--ad-muted);
  }

  .co-actions {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    flex-wrap: wrap;
  }

  .co-facts {
    display: grid;
    grid-template-columns: max-content 1fr;
    gap: 0.75rem 2rem;
    margin: 0;
    padding: 1.5rem;
  }

  .co-facts dt {
    font-weight: 600;
    color: var(--ad-muted);
  }

  .co-facts dd {
    margin: 0;
    color: var(--ad-ink);
  }

  .address {
    white-space: pre-line;
  }

  .co-empty {
    margin: 0;
    padding: 1.5rem;
    color: var(--ad-muted);
  }

  @media (max-width: 900px) {
    .co-tiles {
      grid-template-columns: repeat(2, minmax(0, 1fr));
    }
  }

  @media (max-width: 640px) {
    .co-split.has-image {
      grid-template-columns: minmax(0, 1fr);
    }

    /* Big pictures and panels run edge to edge with square corners; text stays on the 20px line */
    .co-split img,
    .co-notice,
    .co-cta,
    .co-facts,
    .co-empty {
      margin-inline: -1.25rem;
      border-radius: 0;
    }

    .co-notice,
    .co-cta,
    .co-facts,
    .co-empty {
      padding-inline: 1.25rem;
    }

    .co-split img {
      width: calc(100% + 2.5rem);
    }

    /* Phones: one row of tiles that scrolls sideways (the tiles keep their rounded corners) */
    .co-tiles {
      grid-auto-flow: column;
      grid-template-columns: none;
      grid-auto-columns: 78%;
      overflow-x: auto;
      scroll-snap-type: x mandatory;
      margin: 0 -1.25rem;
      padding: 0.25rem 1.25rem 0.75rem;
      scroll-padding-inline: 1.25rem;
    }

    .co-tiles > li {
      scroll-snap-align: start;
    }

    .co-actions {
      width: 100%;
      flex-direction: column;
      align-items: stretch;
    }

    .co-actions .ad-btn {
      width: 100%;
    }

    .co-facts {
      grid-template-columns: minmax(0, 1fr);
      gap: 0.25rem;
    }

    .co-facts dd {
      margin-bottom: 0.75rem;
    }
  }
</style>
