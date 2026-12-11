<script lang="ts">
  import type { SiteBlock, SitePage } from '@arabicdiraco/sdk';
  import { isExternal, safeHref } from '$lib/text';

  /**
   * Split header: a dark panel with the headline, summary and button on the left, a picture on the right with
   * floating status cards. The first item is the card's title line; the next ones are its status lines (the last one
   * is the current step). Items marked "featured" are small cards of their own below it. Without a picture the right
   * side shows a soft relief drawing. At the bottom left, the block's text and link make a small line.
   */
  let { page, block }: { page: SitePage; block: SiteBlock } = $props();

  const image = $derived(block.imageUrl || page.heroImageUrl || null);
  const lines = $derived((block.items ?? []).filter((i) => i.title));
  const head = $derived(lines.find((i) => !i.featured));
  const rows = $derived(lines.filter((i) => !i.featured && i !== head));
  const extras = $derived(lines.filter((i) => i.featured));
  const button = $derived(block.buttonLabel ? safeHref(block.buttonHref) : undefined);
  const link = $derived(block.linkLabel ? safeHref(block.linkHref) : undefined);
</script>

<header class="split">
  <div class="text">
    <div class="intro">
      {#if page.kicker}<p class="kicker">{page.kicker}</p>{/if}
      <h1>{page.title}</h1>
      {#if page.summary}<p class="summary">{page.summary}</p>{/if}
      {#if button}
        <a class="p-btn btn-light" href={button} target={isExternal(button) ? '_blank' : undefined} rel={isExternal(button) ? 'noopener noreferrer' : undefined}>{block.buttonLabel}</a>
      {/if}
    </div>

    {#if block.body || link}
      <div class="more">
        {#if block.body}<p>{block.body}</p>{/if}
        {#if link}
          <a href={link} target={isExternal(link) ? '_blank' : undefined} rel={isExternal(link) ? 'noopener noreferrer' : undefined}>
            {block.linkLabel}
            <svg viewBox="0 0 24 24" width="16" height="16" aria-hidden="true"><path d="M5 12h14M13 6l6 6-6 6" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" /></svg>
          </a>
        {/if}
      </div>
    {/if}
  </div>

  <div class="picture" class:has-image={!!image}>
    <img class="bg" src={image ?? '/illustrations/relief.svg'} alt="" />

    {#if head || extras.length}
      <div class="cards" aria-hidden="true">
        {#if head}
          <div class="card">
            <div class="card-head">
              {#if head.imageUrl}
                <img class="avatar" src={head.imageUrl} alt="" />
              {:else}
                <span class="avatar avatar--icon">
                  <svg viewBox="0 0 24 24" width="15" height="15"><path d="M12 3l7 3v5c0 4.5-3 8.4-7 10-4-1.6-7-5.5-7-10V6l7-3z" fill="none" stroke="currentColor" stroke-width="2" stroke-linejoin="round" /></svg>
                </span>
              {/if}
              <span class="who">
                <strong>{head.title}</strong>
                {#if head.text}<span>{head.text}</span>{/if}
              </span>
            </div>
            {#if rows.length}
              <ul>
                {#each rows as row, i}
                  <li class:current={i === rows.length - 1}>
                    <span class="row-title">{row.title}</span>
                    {#if row.note}<span class="tag">{row.note}</span>{/if}
                    {#if row.value}<span class="row-value">{row.value}</span>{/if}
                  </li>
                {/each}
              </ul>
            {/if}
          </div>
        {/if}
        {#each extras as extra}
          <div class="card card--note">
            <span class="spark">
              <svg viewBox="0 0 24 24" width="14" height="14"><path d="M12 3v4M12 17v4M3 12h4M17 12h4M6 6l2.5 2.5M15.5 15.5L18 18M6 18l2.5-2.5M15.5 8.5L18 6" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" /></svg>
            </span>
            <span class="note-text">{extra.title}</span>
            {#if extra.value}<span class="row-value">{extra.value}</span>{/if}
          </div>
        {/each}
      </div>
    {/if}
  </div>
</header>

<style>
  /* Full width: the text keeps the page's left text line, the picture runs to the right edge. */
  .split {
    display: grid;
    grid-template-columns: 1fr 1fr;
    min-height: clamp(32rem, 46vw, 42rem);
    background: var(--p-ink);
  }
  .text {
    display: flex;
    flex-direction: column;
    justify-content: space-between;
    gap: 2.5rem;
    padding-block: clamp(2.5rem, 6vw, 4.5rem) clamp(1.75rem, 3.5vw, 2.5rem);
    /* The column is half the width, so this puts the text on the same line as the page content below. */
    padding-inline: max(var(--p-gutter), calc(100% - var(--p-width) / 2)) clamp(1.5rem, 4vw, 3.5rem);
    color: #fff;
  }
  .kicker {
    color: rgba(255, 255, 255, 0.7);
    font-weight: 600;
    font-size: 0.875rem;
    margin-bottom: 0.875rem;
  }
  h1 {
    color: #fff;
    font-weight: 700;
    font-size: clamp(2.25rem, 4.4vw, 3.5rem);
    line-height: 1.08;
    letter-spacing: -0.025em;
    max-width: 15ch;
    margin: 0;
  }
  .summary {
    color: rgba(255, 255, 255, 0.78);
    max-width: 34rem;
    margin: 1.25rem 0 1.5rem;
  }
  .btn-light {
    background: #fff;
    color: var(--p-ink);
  }
  .btn-light:hover {
    background: var(--p-fill-hover);
  }
  .more {
    max-width: 22rem;
    font-size: 0.875rem;
  }
  .more p {
    color: rgba(255, 255, 255, 0.66);
    margin-bottom: 0.375rem;
  }
  .more a {
    display: inline-flex;
    align-items: center;
    gap: 0.375rem;
    color: #fff;
    font-weight: 600;
    text-decoration: none;
  }
  .more a:hover {
    text-decoration: underline;
  }
  :global([dir='rtl']) .more svg {
    transform: scaleX(-1);
  }

  .picture {
    position: relative;
    overflow: hidden;
    display: grid;
    place-items: center;
    padding: clamp(1.5rem, 4vw, 3rem);
    background: var(--p-fill);
  }
  .bg {
    position: absolute;
    inset: 0;
    width: 100%;
    height: 100%;
    object-fit: cover;
  }
  .cards {
    position: relative;
    display: flex;
    flex-direction: column;
    gap: 0.5rem;
    width: min(100%, 21rem);
  }
  .card {
    background: #fff;
    border-radius: var(--p-radius);
    box-shadow: 0 2px 4px rgba(18, 20, 23, 0.04), 0 16px 40px rgba(18, 20, 23, 0.12);
    padding: 0.875rem 1rem;
    font-size: 0.8125rem;
    color: var(--p-text);
  }
  .card-head {
    display: flex;
    align-items: center;
    gap: 0.625rem;
  }
  .avatar {
    width: 1.75rem;
    height: 1.75rem;
    border-radius: var(--p-radius-sm);
    object-fit: cover;
    flex: none;
  }
  .avatar--icon {
    display: grid;
    place-items: center;
    background: var(--p-ink);
    color: #fff;
  }
  .who {
    display: flex;
    flex-direction: column;
    min-width: 0;
    line-height: 1.3;
  }
  .who strong {
    font-family: var(--p-heading-font);
    font-weight: 700;
    color: var(--p-ink);
  }
  .who span {
    color: var(--p-muted);
    font-size: 0.75rem;
  }
  ul {
    list-style: none;
    margin: 0.75rem 0 0;
    padding: 0.5rem 0 0;
    border-top: 1px solid var(--p-card-line);
    display: flex;
    flex-direction: column;
  }
  li {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    padding: 0.3125rem 0;
    color: #a3a7ae;
  }
  li.current {
    color: var(--p-ink);
    font-weight: 600;
  }
  .row-title {
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
  .tag {
    padding: 0.0625rem 0.4375rem;
    border-radius: 999px;
    background: var(--p-fill);
    color: var(--p-muted);
    font-size: 0.6875rem;
    font-weight: 600;
    white-space: nowrap;
  }
  .row-value {
    margin-inline-start: auto;
    color: #a3a7ae;
    font-weight: 400;
    font-variant-numeric: tabular-nums;
    white-space: nowrap;
  }
  .card--note {
    display: flex;
    align-items: center;
    gap: 0.625rem;
    color: var(--p-ink);
  }
  .spark {
    display: grid;
    place-items: center;
    width: 1.5rem;
    height: 1.5rem;
    border-radius: var(--p-radius-sm);
    background: var(--p-ink);
    color: #fff;
    flex: none;
  }
  .note-text {
    min-width: 0;
  }

  /* Phones and small tablets: text first, then the picture, both edge to edge. */
  @media (max-width: 900px) {
    .split {
      grid-template-columns: 1fr;
      min-height: 0;
    }
    .text {
      padding-inline: var(--p-gutter);
    }
    .picture {
      min-height: 24rem;
      padding: 2rem var(--p-gutter);
    }
  }
</style>
