<script lang="ts">
  import { link, t } from '$lib/i18n';
  import type { Site, SiteBlock, SiteEntry } from '@arabicdiraco/sdk';
  import Icon from './Icon.svelte';
  import RichText from './RichText.svelte';
  import EntryList from './EntryList.svelte';
  import { reveal } from '$lib/reveal';
  import { isExternal } from '$lib/content';

  export let site: Site;
  export let sections: SiteBlock[];
  /** Entries per collection block, keyed as in collectionKey() on the server. */
  export let collections: Record<string, SiteEntry[]> = {};

  function keyOf(block: SiteBlock) {
    return [block.collection, block.featuredOnly ? 'featured' : 'all', block.limit || 0].join(':');
  }

  function entriesFor(block: SiteBlock): SiteEntry[] {
    const list = collections[keyOf(block)] ?? [];
    if (!block.filter) return list;
    const wanted = block.filter.trim().toLowerCase();
    return list.filter((e) => (e.kicker ?? '').trim().toLowerCase() === wanted);
  }

  function hasContactDetails() {
    return !!(site.address || site.contactEmail || site.contactPhone);
  }

  /** A collection with no items, no intro and no empty text is left out. */
  function isVisible(block: SiteBlock) {
    if (block.type === 'hero') return false;
    if (block.type === 'collection') return entriesFor(block).length > 0 || !!block.intro || !!block.emptyText;
    return true;
  }

  $: visible = sections.filter(isVisible);
</script>

{#each visible as block}
  {#if block.type === 'notice'}
    <section class="ad-section" use:reveal>
      <div class="ad-notice" role="note">
        {#if block.heading}<h2>{block.heading}</h2>{/if}
        {#if block.body}<p>{block.body}</p>{/if}
      </div>
    </section>
  {:else if block.type === 'cta'}
    <section class="ad-section cta" use:reveal>
      {#if block.heading}<h2>{block.heading}</h2>{/if}
      {#if block.body}<p class="cta-text">{block.body}</p>{/if}
      <div class="ad-actions">
        {#if block.buttonLabel && block.buttonHref}
          <a class="ad-btn" href={$link(block.buttonHref)}>{block.buttonLabel}</a>
        {/if}
        {#if block.linkLabel && block.linkHref}
          <a class="ad-link" href={$link(block.linkHref)}>{block.linkLabel}</a>
        {/if}
      </div>
    </section>
  {:else}
    <section class="ad-section" class:showcase-section={block.layout === 'showcase'} use:reveal>
      {#if block.heading || (block.linkLabel && block.linkHref)}
        <div class="ad-section-head">
          {#if block.heading}<h2>{block.heading}</h2>{/if}
          {#if block.linkLabel && block.linkHref && block.type !== 'split'}
            {#if block.layout === 'showcase'}
              <a class="pill" href={$link(block.linkHref)}>
                {block.linkLabel}
                <span class="pill-arrow" aria-hidden="true"><svg viewBox="0 0 24 24" width="14" height="14"><path d="M9 6l6 6-6 6" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" /></svg></span>
              </a>
            {:else}
              <a class="ad-link" href={$link(block.linkHref)}>{block.linkLabel}</a>
            {/if}
          {/if}
        </div>
      {/if}
      {#if block.intro}<p class="ad-section-intro">{block.intro}</p>{/if}

      {#if block.type === 'text'}
        <RichText text={block.body} />
      {:else if block.type === 'split'}
        <div class="split" class:has-image={!!block.imageUrl}>
          <div>
            <RichText text={block.body} />
            {#if block.linkLabel && block.linkHref}
              <div class="ad-actions"><a class="ad-link" href={$link(block.linkHref)}>{block.linkLabel}</a></div>
            {/if}
          </div>
          {#if block.imageUrl}
            <img src={block.imageUrl} alt="" loading="lazy" class="split-image" />
          {/if}
        </div>
      {:else if block.type === 'cards'}
        <div class="ad-cards" class:ad-cards--3={(block.items?.length ?? 0) % 3 === 0}>
          {#each block.items ?? [] as item}
            <svelte:element
              this={item.href ? 'a' : 'article'}
              class="ad-card"
              href={$link(item.href) || undefined}
              rel={isExternal(item.href) ? 'noopener' : undefined}
              target={isExternal(item.href) ? '_blank' : undefined}
            >
              <span class="ad-icon"><Icon name={item.icon} /></span>
              {#if item.title}<h3>{item.title}</h3>{/if}
              {#if item.text}<p>{item.text}</p>{/if}
            </svelte:element>
          {/each}
        </div>
      {:else if block.type === 'collection'}
        {@const entries = entriesFor(block)}
        {#if entries.length}
          <EntryList {entries} layout={block.layout || 'cards'} />
        {:else if block.emptyText}
          <p class="ad-empty">{block.emptyText}</p>
        {/if}
      {:else if block.type === 'contacts'}
        <div class="ad-cards" class:ad-cards--3={(block.items?.length ?? 0) % 3 === 0}>
          {#each block.items ?? [] as item}
            {@const email = item.email || site.contactEmail}
            {@const phone = item.phone || site.contactPhone}
            <article class="ad-card">
              <span class="ad-icon"><Icon name={item.icon || 'mail'} /></span>
              {#if item.title}<h3>{item.title}</h3>{/if}
              {#if item.text}<p>{item.text}</p>{/if}
              {#if email || phone}
                <div class="contact-lines">
                  {#if email}<a class="ad-link" href="mailto:{email}">{email}</a>{/if}
                  {#if phone}<a class="ad-link" href="tel:{phone.replace(/[^+\d]/g, '')}">{phone}</a>{/if}
                </div>
              {/if}
            </article>
          {/each}
        </div>
      {:else if block.type === 'contactDetails'}
        {#if hasContactDetails()}
          <dl class="ad-facts">
            <dt>{$t('company')}</dt>
            <dd>{site.name}</dd>
            {#if site.address}
              <dt>{$t('address')}</dt>
              <dd class="address">{site.address}</dd>
            {/if}
            {#if site.contactEmail}
              <dt>{$t('email')}</dt>
              <dd><a class="ad-link" href="mailto:{site.contactEmail}">{site.contactEmail}</a></dd>
            {/if}
            {#if site.contactPhone}
              <dt>{$t('phone')}</dt>
              <dd><a class="ad-link" href="tel:{site.contactPhone.replace(/[^+\d]/g, '')}">{site.contactPhone}</a></dd>
            {/if}
          </dl>
        {:else if block.emptyText}
          <p class="ad-empty">{block.emptyText}</p>
        {/if}
      {/if}
    </section>
  {/if}
{/each}

<style>
  /* Showcase blocks: large heading with a pill button on the right */
  .showcase-section :global(.ad-section-head) {
    align-items: center;
    margin-bottom: 1.5rem;
  }

  .showcase-section :global(.ad-section-head h2) {
    font-size: clamp(1.625rem, 3vw, 2.25rem);
    font-weight: 800;
  }

  .pill {
    display: inline-flex;
    align-items: center;
    gap: 0.625rem;
    padding: 0.375rem 0.375rem 0.375rem 1.125rem;
    border-radius: 999px;
    background: var(--ad-navy);
    color: #fff;
    font-size: 0.875rem;
    font-weight: 600;
    text-decoration: none;
    white-space: nowrap;
    transition: background 0.15s ease;
  }

  .pill:hover {
    background: var(--ad-palm);
  }

  /* Phones: heading and button stay on one line, as on desktop */
  @media (max-width: 760px) {
    .showcase-section :global(.ad-section-head) {
      flex-wrap: nowrap;
      margin-bottom: 1rem;
    }

    .showcase-section :global(.ad-section-head h2) {
      font-size: 1.5rem;
    }

    .pill {
      gap: 0.5rem;
      padding: 0.3rem 0.3rem 0.3rem 0.875rem;
      font-size: 0.8125rem;
    }

    .pill-arrow {
      width: 1.5rem;
      height: 1.5rem;
    }
  }

  .pill-arrow {
    display: grid;
    place-items: center;
    width: 1.75rem;
    height: 1.75rem;
    border-radius: 50%;
    background: #fff;
    color: var(--ad-navy);
  }

  .split {
    display: grid;
    gap: 2rem;
  }

  .split.has-image {
    grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
    align-items: center;
  }

  .split-image {
    width: 100%;
    aspect-ratio: 4 / 3;
    object-fit: cover;
    border-radius: 12px;
  }

  .split .ad-actions {
    margin-top: 1rem;
  }

  .cta {
    text-align: left;
  }

  .cta h2 {
    font-size: 1.375rem;
  }

  .cta-text {
    max-width: 40rem;
    margin-top: 0.5rem;
    color: var(--ad-muted);
  }

  .cta .ad-actions {
    margin-top: 1.25rem;
  }

  .contact-lines {
    display: flex;
    flex-direction: column;
    gap: 0.25rem;
    margin-top: auto;
    padding-top: 0.5rem;
    word-break: break-word;
  }

  .address {
    white-space: pre-line;
  }

  @media (max-width: 640px) {
    .split.has-image {
      grid-template-columns: 1fr;
    }

    .cta .ad-btn {
      width: 100%;
    }

    .cta .ad-actions {
      flex-direction: column;
      align-items: stretch;
      text-align: center;
    }
  }
</style>
