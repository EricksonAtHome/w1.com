<script lang="ts">
  import type { Article } from '@arabicdiraco/sdk';

  export let article: Article;
  export let layout: 'horizontal' | 'vertical' | 'compact' = 'vertical';

  function formatDate(dateStr: string): string {
    if (!dateStr) return '';
    const d = new Date(dateStr);
    return d.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
  }
</script>

<article class="article-card layout-{layout}">
  {#if article.heroImageUrl}
    <a href="/news/{article.slug}" class="hero-image-link" tabindex="-1" aria-hidden="true">
      <img src={article.heroImageUrl} alt="" class="hero-image" loading="lazy" />
      {#if article.isBreakingNews}
        <span class="badge badge-breaking badge-overlay">BREAKING</span>
      {/if}
    </a>
  {/if}

  <div class="content">
    <div class="category-row">
      {#if article.category}
        <a href="/news/category/{encodeURIComponent(article.category.toLowerCase())}" class="category-tag">
          {article.category}
        </a>
      {/if}
      <time datetime={article.publishedAtUtc} class="publish-time">
        {formatDate(article.publishedAtUtc)}
      </time>
    </div>

    <h3 class="headline">
      <a href="/news/{article.slug}" class="headline-link">{article.title}</a>
    </h3>

    {#if layout !== 'compact' && (article.subheadline || article.summary)}
      <p class="summary">{article.subheadline || article.summary}</p>
    {/if}

    <div class="footer-row">
      <div class="author-info">
        {#if article.authorName}
          <span>By <strong>{article.authorName}</strong></span>
        {/if}
      </div>

      <div class="metrics">
        {#if article.likeCount > 0}
          <span title="{article.likeCount} likes">❤️ {article.likeCount}</span>
        {/if}
        {#if article.commentCount > 0}
          <span title="{article.commentCount} comments">💬 {article.commentCount}</span>
        {/if}
      </div>
    </div>
  </div>
</article>

<style>
  .article-card {
    display: flex;
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-lg);
    overflow: hidden;
    transition: box-shadow 0.15s ease;
  }

  .article-card:hover {
    box-shadow: var(--shadow-md);
  }

  .layout-vertical {
    flex-direction: column;
  }

  .layout-horizontal {
    flex-direction: row;
  }

  @media (max-width: 640px) {
    .layout-horizontal {
      flex-direction: column;
    }
  }

  .hero-image-link {
    position: relative;
    display: block;
    overflow: hidden;
    background: var(--bg-tertiary);
  }

  .layout-vertical .hero-image-link {
    width: 100%;
    aspect-ratio: 16 / 9;
  }

  .layout-horizontal .hero-image-link {
    width: 240px;
    flex-shrink: 0;
  }

  .layout-compact .hero-image-link {
    width: 96px;
    height: 96px;
    flex-shrink: 0;
  }

  .hero-image {
    width: 100%;
    height: 100%;
    object-fit: cover;
    transition: transform 0.25s ease;
  }

  .article-card:hover .hero-image {
    transform: scale(1.03);
  }

  .badge-overlay {
    position: absolute;
    top: 0.75rem;
    left: 0.75rem;
  }

  .content {
    flex: 1;
    display: flex;
    flex-direction: column;
    padding: 1.25rem;
    gap: 0.6rem;
  }

  .category-row {
    display: flex;
    align-items: center;
    gap: 0.6rem;
    font-size: 0.75rem;
  }

  .category-tag {
    font-weight: 700;
    color: var(--link-blue);
    text-transform: uppercase;
    letter-spacing: 0.04em;
  }

  .category-tag:hover {
    text-decoration: underline;
  }

  .publish-time {
    color: var(--text-muted);
  }

  .headline {
    font-size: 1.125rem;
    font-weight: 700;
    line-height: 1.35;
    color: var(--text-primary);
  }

  .headline-link:hover {
    color: var(--link-blue);
  }

  .summary {
    font-size: 0.875rem;
    color: var(--text-secondary);
    line-height: 1.5;
    display: -webkit-box;
    -webkit-line-clamp: 2;
    line-clamp: 2;
    -webkit-box-orient: vertical;
    overflow: hidden;
  }

  .footer-row {
    margin-top: auto;
    display: flex;
    align-items: center;
    justify-content: space-between;
    font-size: 0.75rem;
    color: var(--text-muted);
    padding-top: 0.5rem;
  }

  .author-info strong {
    color: var(--text-primary);
  }

  .metrics {
    display: flex;
    align-items: center;
    gap: 0.75rem;
  }
</style>
