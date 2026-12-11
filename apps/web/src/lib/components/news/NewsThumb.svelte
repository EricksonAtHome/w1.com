<script lang="ts">
  /** Small square tile for the "Recommended" strip. */
  import type { Article } from '@arabicdiraco/sdk';
  import CoverArt from '$components/audio/CoverArt.svelte';
  import { articleHref, articleImage, kicker, linkAttrs } from '$lib/news/articleView';

  export let article: Article;
</script>

<a class="thumb" href={articleHref(article)} {...linkAttrs(article)}>
  <CoverArt title={article.title} image={articleImage(article)} showTitle={false} />
  <span class="thumb-kicker">{kicker(article)}</span>
  <span class="thumb-title">{article.title}</span>
</a>

<style>
  .thumb {
    display: flex;
    flex-direction: column;
    gap: 0.375rem;
    color: var(--ad-navy);
    text-decoration: none;
  }

  .thumb :global(.cover) {
    transition: transform 0.2s ease, box-shadow 0.2s ease;
  }

  .thumb:hover :global(.cover) {
    transform: translateY(-2px);
    box-shadow: 0 10px 22px rgba(16, 18, 24, 0.14);
  }

  .thumb-kicker {
    margin-top: 0.25rem;
    font-size: 0.75rem;
    font-weight: 600;
    letter-spacing: 0.05em;
    text-transform: uppercase;
    color: var(--ad-muted);
  }

  .thumb-title {
    display: -webkit-box;
    -webkit-line-clamp: 2;
    line-clamp: 2;
    -webkit-box-orient: vertical;
    overflow: hidden;
    font-family: var(--ad-heading-font);
    font-size: 0.9375rem;
    font-weight: 700;
    line-height: 1.3;
  }

  .thumb:hover .thumb-title {
    color: var(--ad-palm);
  }
</style>
