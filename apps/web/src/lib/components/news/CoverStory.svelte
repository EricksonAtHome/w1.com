<script lang="ts">
  /**
   * Big picture with a white caption card resting on its lower edge,
   * like the cover story of a magazine app. `size="sm"` is the grid card.
   */
  import type { Article } from '@arabicdiraco/sdk';
  import CoverArt from '$components/audio/CoverArt.svelte';
  import { articleHref, articleImage, authorName, isExternal, kicker, linkAttrs, shortDate } from '$lib/news/articleView';

  export let article: Article;
  export let size: 'lg' | 'sm' = 'lg';
  export let headingLevel: 2 | 3 = 3;

  $: blurb = article.subheadline || article.summary;
</script>

<article class="story {size}">
  <a class="story-art" href={articleHref(article)} {...linkAttrs(article)} tabindex="-1" aria-hidden="true">
    <CoverArt title={article.title} image={articleImage(article)} ratio={size === 'lg' ? '16 / 10' : '4 / 3'} showTitle={size === 'lg'} />
    {#if article.isBreakingNews}<span class="story-flag">Breaking</span>{/if}
  </a>
  <div class="story-card">
    <p class="story-kicker">
      <span class:ext={isExternal(article)}>{kicker(article)}</span>
      <span class="dot"></span>
      <time datetime={article.publishedAtUtc}>{shortDate(article.publishedAtUtc)}</time>
    </p>
    <svelte:element this={'h' + headingLevel} class="story-title">
      <a href={articleHref(article)} {...linkAttrs(article)}>{article.title}{#if isExternal(article)}<span class="sr-only"> (opens on {kicker(article)})</span>{/if}</a>
    </svelte:element>
    {#if blurb}<p class="story-blurb">{blurb}</p>{/if}
    {#if size === 'lg'}
      <p class="story-by">{isExternal(article) ? 'From' : 'By'} {authorName(article)}{#if article.readingTimeMinutes} · {article.readingTimeMinutes} min read{/if}</p>
    {/if}
  </div>
</article>

<style>
  .story {
    position: relative;
    display: flex;
    flex-direction: column;
  }

  .story-art {
    position: relative;
    display: block;
  }

  .story-art :global(.cover) {
    border-radius: 1rem;
  }

  .story-flag {
    position: absolute;
    top: 0.875rem;
    left: 0.875rem;
    padding: 0.25rem 0.625rem;
    border-radius: 0.375rem;
    background: #d92d20;
    color: #ffffff;
    font-size: 0.6875rem;
    font-weight: 800;
    letter-spacing: 0.08em;
    text-transform: uppercase;
  }

  .story-card {
    position: relative;
    margin: -3.5rem 1.25rem 0;
    padding: 1.25rem 1.5rem 1.375rem;
    background: #ffffff;
    border-radius: 0.875rem;
    box-shadow: 0 14px 34px rgba(16, 18, 24, 0.1);
    transition: box-shadow 0.2s ease, transform 0.2s ease;
  }

  .story:hover .story-card {
    transform: translateY(-2px);
    box-shadow: 0 18px 40px rgba(16, 18, 24, 0.16);
  }

  .story-kicker {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 0.5rem;
    margin: 0 0 0.5rem;
    font-size: 0.75rem;
    font-weight: 600;
    letter-spacing: 0.05em;
    text-transform: uppercase;
    color: var(--ad-muted);
  }

  .ext::after {
    content: ' ↗';
  }

  .sr-only {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip-path: inset(50%);
    white-space: nowrap;
  }

  .dot {
    width: 0.25rem;
    height: 0.25rem;
    border-radius: 50%;
    background: currentColor;
  }

  .story-title {
    margin: 0;
    font-family: var(--ad-heading-font);
    font-size: 1.125rem;
    font-weight: 700;
    line-height: 1.25;
    color: var(--ad-navy);
  }

  .lg .story-title {
    font-size: clamp(1.375rem, 2.4vw, 1.875rem);
    line-height: 1.15;
  }

  .story-title a {
    color: inherit;
    text-decoration: none;
  }

  /* whole card is the link */
  .story-title a::after {
    content: '';
    position: absolute;
    inset: 0;
  }

  .story:has(.story-title a:hover) .story-title {
    color: var(--ad-palm);
  }

  .story-blurb {
    margin: 0.625rem 0 0;
    font-style: italic;
    font-size: 0.9375rem;
    line-height: 1.55;
    color: #5b6673;
    display: -webkit-box;
    -webkit-line-clamp: 2;
    line-clamp: 2;
    -webkit-box-orient: vertical;
    overflow: hidden;
  }

  .story-by {
    margin: 0.875rem 0 0;
    font-size: 0.875rem;
    color: var(--ad-muted);
  }

  .sm .story-card {
    margin: -2rem 0.75rem 0;
    padding: 1rem 1.125rem 1.125rem;
  }

  /* phones: picture edge to edge with square corners, caption under it
     on the same line as the page text */
  @media (max-width: 640px) {
    .story-art {
      margin-inline: -1.25rem;
    }

    .story-art :global(.cover) {
      border-radius: 0;
    }

    .story-card,
    .sm .story-card {
      margin: 0;
      padding: 1rem 0 0;
      border-radius: 0;
      box-shadow: none;
      background: none;
    }

    .story:hover .story-card {
      transform: none;
      box-shadow: none;
    }
  }
</style>
