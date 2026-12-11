<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import LikeButton from '$components/social/LikeButton.svelte';
  import SaveButton from '$components/social/SaveButton.svelte';
  import ShareButton from '$components/social/ShareButton.svelte';
  import CommentSection from '$components/social/CommentSection.svelte';
  import { page } from '$app/stores';
  import CoverArt from '$components/audio/CoverArt.svelte';
  import NewsThumb from '$components/news/NewsThumb.svelte';
  import {
    articleImage,
    authorAvatar,
    authorName,
    authorUsername,
    categoryName,
    categorySlug,
    longDate,
    shortDate
  } from '$lib/news/articleView';

  export let data;

  $: article = data.article;
  $: schema = {
    '@context': 'https://schema.org',
    '@type': 'NewsArticle',
    'headline': article.title,
    'description': article.summary || article.title,
    'image': articleImage(article) ? [articleImage(article)] : [],
    'datePublished': article.publishedAtUtc,
    'dateModified': article.updatedAtUtc || article.publishedAtUtc,
    'author': article.author ? {
      '@type': 'Person',
      'name': article.author.displayName,
      'url': `https://diraco.com/creators/${article.author.username}`
    } : {
      '@type': 'Organization',
      'name': 'Arabic Diraco Newsroom'
    },
    'publisher': {
      '@type': 'Organization',
      'name': 'Arabic Diraco',
      'logo': {
        '@type': 'ImageObject',
        'url': 'https://diraco.com/favicon.svg'
      }
    },
    'mainEntityOfPage': {
      '@type': 'WebPage',
      '@id': `https://diraco.com/news/${article.slug}`
    }
  };

  $: image = articleImage(article);
  $: upNext = data.relatedArticles.slice(0, 4);
  $: more = data.relatedArticles.slice(4);
  $: catSlug = categorySlug(article);
  $: author = authorName(article);
  $: avatar = authorAvatar(article);
  $: username = authorUsername(article);

  function focusComment() {
    const box = document.querySelector<HTMLTextAreaElement>('#comments textarea');
    document.getElementById('comments')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    box?.focus({ preventScroll: true });
  }
</script>

<SeoHead
  title="{article.title} — Arabic Diraco News"
  description={article.summary || article.title}
  {image}
  type="article"
  publishedTime={article.publishedAtUtc}
  modifiedTime={article.updatedAtUtc}
  author={article.author?.displayName}
  section={article.category?.name}
  tags={article.tags}
  {schema}
/>

<div class="au-page nw-read">
  <article class="nw-article" itemscope itemtype="https://schema.org/NewsArticle">
    <div class="nw-topbar">
      <a href={catSlug ? `/news/category/${catSlug}` : '/news'} class="au-round sm ghost" aria-label="Back to {categoryName(article) || 'News'}">
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="m15 6-6 6 6 6" /></svg>
      </a>
      <time class="nw-when" datetime={article.publishedAtUtc} itemprop="datePublished">{longDate(article.publishedAtUtc)}</time>
    </div>

    <h1 class="nw-headline" itemprop="headline">{article.title}</h1>

    <div class="nw-byline">
      <a class="nw-author" href={username ? `/creators/${username}` : undefined} itemprop="author">
        <span class="nw-avatar">
          {#if avatar}<img src={avatar} alt="" />{:else}{author.charAt(0)}{/if}
        </span>
        <span>{author}</span>
      </a>
      {#if categoryName(article)}
        <a class="nw-tag" href="/news/category/{catSlug}">{categoryName(article)}</a>
      {/if}
      {#if article.readingTimeMinutes}<span class="nw-muted">{article.readingTimeMinutes} min read</span>{/if}
    </div>

    <figure class="nw-figure">
      <CoverArt title={article.title} {image} ratio="16 / 9" />
      {#if article.coverImageCaption}
        <figcaption>{article.coverImageCaption}</figcaption>
      {/if}
    </figure>

    {#if article.subheadline || article.summary}
      <p class="nw-lead" itemprop="description">{article.subheadline || article.summary}</p>
    {/if}

    <div class="nw-body" itemprop="articleBody">
      {#if article.bodyHtml}
        {@html article.bodyHtml}
      {:else if article.bodyMarkdown}
        <div class="prose-text">{article.bodyMarkdown}</div>
      {:else if article.content}
        <div class="prose-text">{article.content}</div>
      {/if}
    </div>

    {#if article.tags && article.tags.length > 0}
      <ul class="nw-tags" aria-label="Topics">
        {#each article.tags as tag}
          <li><a href="/news?tag={encodeURIComponent(tag)}">#{tag}</a></li>
        {/each}
      </ul>
    {/if}

    <div class="nw-react">
      {#if $page.data.user}
        <button type="button" class="nw-say" on:click={focusComment}>Share your thoughts…</button>
      {:else}
        <a class="nw-say" href="/login?redirectTo={encodeURIComponent($page.url.pathname + '#comments')}" data-sveltekit-reload>Log in to share your thoughts…</a>
      {/if}
      <div class="nw-react-buttons">
        <LikeButton contentId={article.id} contentType="Article" count={article.likeCount || 0} isLiked={article.isLiked || false} />
        <SaveButton contentId={article.id} contentType="Article" isSaved={article.isSaved || false} />
        <ShareButton title={article.title} url="https://diraco.com/news/{article.slug}" />
      </div>
    </div>

    <div id="comments" class="nw-comments">
      <CommentSection contentId={article.id} contentType="Article" comments={data.comments} />
    </div>
  </article>

  {#if upNext.length > 0}
    <aside class="nw-aside" aria-labelledby="nw-next">
      <div class="au-section-head">
        <h2 class="au-section-title" id="nw-next">Up next</h2>
        <a class="au-see-all" href={catSlug ? `/news/category/${catSlug}` : '/news'}>See all</a>
      </div>
      <ul class="au-list one">
        {#each upNext as a (a.id)}
          <li class="au-row">
            <div class="au-row-art"><CoverArt title={a.title} image={articleImage(a)} showTitle={false} /></div>
            <div class="au-row-main">
              <h3 class="au-row-title wrap"><a href="/news/{a.slug}">{a.title}</a></h3>
              <p class="au-meta"><span>{categoryName(a) || 'News'}</span><span class="sep"></span><span>{shortDate(a.publishedAtUtc)}</span></p>
            </div>
          </li>
        {/each}
      </ul>
    </aside>
  {/if}
</div>

{#if more.length > 0}
  <section class="au-page nw-more" aria-labelledby="nw-rec">
    <div class="au-section-head">
      <h2 class="au-section-title" id="nw-rec">Recommended</h2>
    </div>
    <ul class="au-strip">
      {#each more as a (a.id)}
        <li><NewsThumb article={a} /></li>
      {/each}
    </ul>
  </section>
{/if}

<style>
  .nw-read {
    display: grid;
    grid-template-columns: minmax(0, 1fr) minmax(0, 20rem);
    gap: 4rem;
    align-items: start;
  }

  .nw-article {
    max-width: 46rem;
    min-width: 0;
  }

  .nw-topbar {
    display: flex;
    align-items: center;
    gap: 0.875rem;
    margin-bottom: 1.5rem;
  }

  .nw-when {
    font-size: 0.9375rem;
    color: var(--ad-muted);
  }

  .nw-headline {
    margin: 0;
    font-family: var(--ad-heading-font);
    font-size: clamp(1.875rem, 4.2vw, 3rem);
    font-weight: 800;
    line-height: 1.1;
    letter-spacing: -0.015em;
    color: var(--ad-navy);
  }

  .nw-byline {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 0.625rem 1rem;
    margin-top: 1.25rem;
    font-size: 0.875rem;
  }

  .nw-author {
    display: inline-flex;
    align-items: center;
    gap: 0.5rem;
    font-weight: 600;
    color: var(--ad-navy);
    text-decoration: none;
  }

  a.nw-author[href]:hover {
    color: var(--ad-palm);
  }

  .nw-avatar {
    display: inline-grid;
    place-items: center;
    width: 2rem;
    height: 2rem;
    overflow: hidden;
    border-radius: 50%;
    background: var(--ad-palm);
    color: #ffffff;
    font-weight: 700;
  }

  .nw-avatar img {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  .nw-tag {
    padding: 0.3125rem 0.75rem;
    border-radius: 0.5rem;
    background: var(--ad-band);
    font-weight: 600;
    color: var(--ad-navy);
    text-decoration: none;
  }

  .nw-tag:hover {
    background: var(--ad-fill-hover);
  }

  .nw-muted {
    color: var(--ad-muted);
  }

  .nw-figure {
    margin: 2rem 0 0;
  }

  .nw-figure :global(.cover) {
    border-radius: 1rem;
  }

  .nw-figure figcaption {
    margin-top: 0.75rem;
    font-size: 0.875rem;
    font-weight: 700;
    color: var(--ad-navy);
  }

  .nw-lead {
    margin: 1.75rem 0 0;
    font-size: 1.25rem;
    line-height: 1.55;
    font-weight: 500;
    color: var(--ad-navy);
  }

  .nw-body {
    margin-top: 1.25rem;
    font-size: 1.0625rem;
    line-height: 1.8;
    color: #4f5b68;
  }

  .nw-body :global(p) {
    margin: 0 0 1.25rem;
  }

  .nw-body :global(h2),
  .nw-body :global(h3) {
    margin: 2.25rem 0 0.75rem;
    font-family: var(--ad-heading-font);
    font-weight: 700;
    line-height: 1.25;
    color: var(--ad-navy);
  }

  .nw-body :global(h2) {
    font-size: 1.5rem;
  }

  .nw-body :global(h3) {
    font-size: 1.25rem;
  }

  .nw-body :global(blockquote) {
    margin: 2rem 0;
    padding-left: 1.25rem;
    border-left: 3px solid var(--ad-gold);
    font-size: 1.1875rem;
    font-style: italic;
    color: var(--ad-navy);
  }

  .nw-body :global(img) {
    max-width: 100%;
    border-radius: 1rem;
    margin: 1.5rem 0;
  }

  .nw-body :global(a) {
    color: var(--ad-palm);
  }

  .prose-text {
    white-space: pre-line;
  }

  .nw-tags {
    list-style: none;
    display: flex;
    flex-wrap: wrap;
    gap: 0.5rem;
    margin: 2rem 0 0;
    padding: 0;
  }

  .nw-tags a {
    display: inline-block;
    padding: 0.3125rem 0.75rem;
    border-radius: 0.5rem;
    border: 1px solid var(--ad-line);
    font-size: 0.8125rem;
    font-weight: 500;
    color: var(--ad-muted);
    text-decoration: none;
  }

  .nw-tags a:hover {
    border-color: var(--ad-palm);
    color: var(--ad-palm);
  }

  /* the comment field + like/save/share bar, as at the bottom of the app screen */
  .nw-react {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    margin-top: 2.5rem;
    padding: 0.5rem 0.5rem 0.5rem 0.5rem;
    border: 1px solid var(--ad-line);
    border-radius: 0.875rem;
    background: #ffffff;
    box-shadow: 0 8px 24px rgba(16, 18, 24, 0.06);
  }

  .nw-say {
    flex: 1;
    min-width: 0;
    height: 2.75rem;
    padding: 0 1rem;
    border: 0;
    border-radius: 0.625rem;
    background: var(--ad-band);
    font: inherit;
    font-size: 0.9375rem;
    color: var(--ad-muted);
    text-align: left;
    cursor: text;
  }

  a.nw-say {
    display: flex;
    align-items: center;
    cursor: pointer;
    text-decoration: none;
  }

  .nw-say:hover {
    background: #e9edf1;
  }

  .nw-react-buttons {
    display: flex;
    align-items: center;
    gap: 0.25rem;
  }

  .nw-comments {
    margin-top: 1rem;
    scroll-margin-top: 6rem;
  }

  .nw-aside {
    position: sticky;
    top: 7rem;
    min-width: 0;
  }


  .nw-more {
    padding-top: 0;
  }



  @media (max-width: 960px) {
    .nw-read {
      grid-template-columns: minmax(0, 1fr);
      gap: 3rem;
    }

    .nw-article {
      max-width: none;
    }

    .nw-aside {
      position: static;
    }
  }

  @media (max-width: 560px) {
    .nw-react {
      flex-wrap: wrap;
    }

    .nw-say {
      flex-basis: 100%;
    }

    .nw-react-buttons {
      width: 100%;
      justify-content: space-around;
    }
  }
</style>
