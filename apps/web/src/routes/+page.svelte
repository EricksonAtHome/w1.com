<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import EditorialHeader, { type HeaderCard } from '$components/home/EditorialHeader.svelte';
  import FoundationHub from '$components/home/FoundationHub.svelte';
  import ContentHeader from '$components/home/ContentHeader.svelte';
  import StationCard from '$components/home/StationCard.svelte';
  import BreakingTicker from '$components/news/BreakingTicker.svelte';
  import MediaCard from '$components/media/MediaCard.svelte';
  import {
    editorialCopy,
    formatStoryDate,
    itemHref,
    mediaCardType,
    sectionHref,
    sectionLayout,
    sectionSlug,
    shouldSkipSection
  } from '$lib/home/sectionPresentation';

  export let data;

  $: heroArticle = data.featuredNews?.[0];
  $: subFeatured = data.featuredNews?.slice(1, 4) || [];
  $: feedSections = (data.homeFeed?.sections || [])
    .filter((section) => !shouldSkipSection(section.title))
    .map((section) => {
      const copy = editorialCopy(section);
      return {
        ...section,
        items: section.items || [],
        kicker: copy.kicker,
        heading: copy.heading,
        href: sectionHref(section),
        layout: sectionLayout(section),
        headingId: `section-${sectionSlug(section.title)}`
      };
    });
  $: hasRadioInFeed = feedSections.some((section) => section.layout === 'radio');
  $: hasTrendingInFeed = feedSections.some((section) => section.title.toLowerCase().includes('trending'));

  // Cards for the header: the newest feed items that have a picture, one per section
  // in turn, topped up with channel cards so the row is always full.
  const channelCards: HeaderCard[] = [
    { label: 'Live Events', title: 'Conversations on stage', href: '/discover', image: '/images/conference.jpg' },
    { label: 'Podcasts', title: 'Stories worth hearing', href: '/podcasts', tint: '#4d74a4', icon: 'podcast' },
    { label: 'Foundation', title: 'Children of the Tropics', href: '/discover', image: '/images/hero-children-bg.jpg' },
    { label: 'Live Radio', title: 'On air around the clock', href: '/radio', tint: '#6295d1', icon: 'radio' },
    { label: 'Books', title: 'Digital reading room', href: '/books', tint: '#0e2a3f', icon: 'book' },
    { label: 'Creators', title: 'Voices we publish', href: '/creators', image: '/images/mother-daughter.jpg' },
    { label: 'Audio', title: 'High-fidelity listening', href: '/audio', tint: '#b08d57', icon: 'audio' }
  ];

  $: headerCards = (() => {
    const pools = feedSections.map((section) => ({
      label: section.kicker || section.title,
      items: section.items.filter((item: { imageUrl?: string }) => item.imageUrl)
    }));
    const picked: HeaderCard[] = [];
    for (let round = 0; picked.length < 7 && pools.some((p) => p.items.length > round); round++) {
      for (const pool of pools) {
        const item = pool.items[round];
        if (item && picked.length < 7) {
          picked.push({ label: pool.label, title: item.title, href: itemHref(item), image: item.imageUrl });
        }
      }
    }
    return [...picked, ...channelCards].slice(0, 7);
  })();

  function trendingHref(type: string, id: string): string {
    return itemHref({ type, id });
  }
</script>

<SeoHead
  title="Global Media Platform"
  description="The home for global news, investigative journalism, immersive podcasts, high-fidelity audio, live radio, and digital books."
  schema={{
    '@context': 'https://schema.org',
    '@type': 'WebSite',
    'name': 'Arabic Diraco',
    'url': 'https://diraco.com',
    'potentialAction': {
      '@type': 'SearchAction',
      'target': 'https://diraco.com/search?q={search_term_string}',
      'query-input': 'required name=search_term_string'
    }
  }}
/>

<EditorialHeader cards={headerCards} />

<FoundationHub />

{#if data.breakingNews && data.breakingNews.length > 0}
  <BreakingTicker articles={data.breakingNews} />
{/if}

<div class="container home-layout">
  {#if heroArticle}
    <section class="hero-section" aria-label="Featured Story">
      <div class="hero-grid">
        <article class="hero-main">
          <a href="/news/{heroArticle.slug}" class="hero-media">
            {#if heroArticle.coverImageUrl || heroArticle.heroImageUrl}
              <img src={heroArticle.coverImageUrl || heroArticle.heroImageUrl} alt={heroArticle.title} class="hero-img" />
            {:else}
              <div class="hero-placeholder"></div>
            {/if}
            <span class="hero-badge">{heroArticle.category?.name || 'Top Story'}</span>
          </a>
          <div class="hero-content">
            <h1 class="hero-title">
              <a href="/news/{heroArticle.slug}">{heroArticle.title}</a>
            </h1>
            {#if heroArticle.summary}
              <p class="hero-summary">{heroArticle.summary}</p>
            {/if}
            <div class="hero-meta">
              {#if heroArticle.author}
                <span class="hero-author">By {heroArticle.author.displayName}</span>
              {/if}
              <time datetime={heroArticle.publishedAtUtc}>
                {new Date(heroArticle.publishedAtUtc).toLocaleDateString(undefined, { month: 'short', day: 'numeric' })}
              </time>
              {#if heroArticle.readingTimeMinutes}
                <span>• {heroArticle.readingTimeMinutes} min read</span>
              {/if}
            </div>
          </div>
        </article>

        {#if subFeatured.length > 0}
          <div class="hero-sub">
            <p class="sub-kicker">Most read</p>
            <div class="sub-list">
              {#each subFeatured as item}
                <article class="sub-card">
                  <div class="sub-meta">
                    <span class="sub-category">{item.category?.name || 'News'}</span>
                    <time datetime={item.publishedAtUtc}>
                      {new Date(item.publishedAtUtc).toLocaleDateString(undefined, { month: 'short', day: 'numeric' })}
                    </time>
                  </div>
                  <h3 class="sub-title">
                    <a href="/news/{item.slug}">{item.title}</a>
                  </h3>
                  {#if item.summary}
                    <p class="sub-summary">{item.summary}</p>
                  {/if}
                </article>
              {/each}
            </div>
          </div>
        {/if}
      </div>
    </section>
  {/if}

  {#each feedSections as section (section.headingId)}
    {#if (section.layout === 'editorial' && section.items.length) || (section.layout === 'list' && (section.items.length || data.trending?.length)) || (section.layout === 'radio' && data.radioStations?.length) || (section.items && section.items.length)}
      <section class="home-section" aria-labelledby={section.headingId}>
        <ContentHeader
          kicker={section.kicker}
          title={section.heading}
          href={section.href}
          headingId={section.headingId}
        />

        {#if section.layout === 'editorial' && section.items.length}
          {@const lead = section.items[0]}
          {@const rest = section.items.slice(1, 5)}
          <div class="stories-week">
            {#if lead}
              <article class="story-lead">
                <a href={itemHref(lead)} class="story-lead-media">
                  {#if lead.imageUrl}
                    <img src={lead.imageUrl} alt="" loading="lazy" />
                  {:else}
                    <div class="thumb-fallback"></div>
                  {/if}
                </a>
                <h3 class="story-lead-title">
                  <a href={itemHref(lead)}>{lead.title}</a>
                </h3>
                {#if lead.description}
                  <p class="story-lead-summary">{lead.description}</p>
                {/if}
                <p class="story-meta">
                  {#if lead.creator?.displayName || lead.creator?.username}
                    <span>{lead.creator.displayName || lead.creator.username}</span>
                  {/if}
                  {#if formatStoryDate(lead.publishedAtUtc)}
                    <time datetime={lead.publishedAtUtc}>{formatStoryDate(lead.publishedAtUtc)}</time>
                  {/if}
                </p>
              </article>
            {/if}

            {#if rest.length > 0}
              <div class="story-side">
                {#each rest as item}
                  <a class="story-row" href={itemHref(item)}>
                    <div class="story-thumb">
                      {#if item.imageUrl}
                        <img src={item.imageUrl} alt="" loading="lazy" />
                      {:else}
                        <div class="thumb-fallback"></div>
                      {/if}
                    </div>
                    <div class="story-row-body">
                      <h3>{item.title}</h3>
                      <p class="story-meta">
                        {#if item.creator?.displayName || item.creator?.username}
                          <span>{item.creator.displayName || item.creator.username}</span>
                        {/if}
                        {#if formatStoryDate(item.publishedAtUtc)}
                          <time datetime={item.publishedAtUtc}>{formatStoryDate(item.publishedAtUtc)}</time>
                        {/if}
                      </p>
                    </div>
                  </a>
                {/each}
              </div>
            {/if}
          </div>
        {:else if section.layout === 'list' && (section.items.length || data.trending?.length)}
          {@const listItems = section.title.toLowerCase().includes('trending') && data.trending?.length
            ? data.trending.slice(0, 6)
            : section.items.slice(0, 6)}
          <div class="story-list">
            {#each listItems as item}
              <a class="story-row" href={trendingHref(item.type, item.id)}>
                <div class="story-thumb">
                  {#if item.imageUrl}
                    <img src={item.imageUrl} alt="" loading="lazy" />
                  {:else}
                    <div class="thumb-fallback"></div>
                  {/if}
                </div>
                <div class="story-row-body">
                  <h3>{item.title}</h3>
                  <p class="story-meta">
                    {#if item.creator?.displayName || item.creator?.username}
                      <span>{item.creator.displayName || item.creator.username}</span>
                    {/if}
                    <span>{item.type}</span>
                    {#if formatStoryDate(item.publishedAtUtc)}
                      <time datetime={item.publishedAtUtc}>{formatStoryDate(item.publishedAtUtc)}</time>
                    {/if}
                  </p>
                </div>
              </a>
            {/each}
          </div>
        {:else if section.layout === 'radio' && data.radioStations?.length}
          <div class="radio-grid ad-swipe">
            {#each data.radioStations.slice(0, 4) as station}
              <StationCard {station} />
            {/each}
          </div>
        {:else if section.items.length}
          <div class="briefing-rail ad-swipe">
            {#each section.items.slice(0, 8) as item}
              <MediaCard
                variant="bare"
                id={item.id}
                title={item.title}
                creator={item.creator?.displayName || item.creator?.username || 'Arabic Diraco Creator'}
                artworkUrl={item.imageUrl}
                type={mediaCardType(item.type || section.contentType)}
                href={itemHref(item)}
              />
            {/each}
          </div>
        {/if}
      </section>
    {/if}
  {/each}

  {#if !hasRadioInFeed && data.radioStations && data.radioStations.length > 0}
    <section class="home-section" aria-labelledby="radio-heading">
      <ContentHeader kicker="On air" title="Live radio" href="/radio" headingId="radio-heading" />
      <div class="radio-grid ad-swipe">
        {#each data.radioStations.slice(0, 4) as station}
          <StationCard {station} />
        {/each}
      </div>
    </section>
  {/if}

  {#if !hasTrendingInFeed && data.trending && data.trending.length > 0}
    <section class="home-section" aria-labelledby="trending-heading">
      <ContentHeader kicker="Trending" title="What audiences are into now" href="/discover" headingId="trending-heading" />
      <div class="story-list">
        {#each data.trending.slice(0, 6) as trend}
          <a class="story-row" href={trendingHref(trend.type, trend.id)}>
            <div class="story-thumb">
              {#if trend.imageUrl}
                <img src={trend.imageUrl} alt="" loading="lazy" />
              {:else}
                <div class="thumb-fallback"></div>
              {/if}
            </div>
            <div class="story-row-body">
              <h3>{trend.title}</h3>
              <p class="story-meta">
                {#if trend.creator}
                  <span>{trend.creator.displayName || trend.creator.username}</span>
                {/if}
                <span>{trend.type}</span>
              </p>
            </div>
          </a>
        {/each}
      </div>
    </section>
  {/if}
</div>

<style>
  .home-layout {
    padding-top: 2.5rem;
    padding-bottom: 2.5rem;
  }

  .hero-section {
    margin-bottom: 3.75rem;
  }

  .hero-grid {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 2rem;
  }

  @media (min-width: 1024px) {
    .hero-grid {
      grid-template-columns: 1.35fr 1fr;
      gap: 3rem;
    }
  }

  .hero-main {
    display: flex;
    flex-direction: column;
    gap: 1.15rem;
  }

  .hero-media {
    position: relative;
    aspect-ratio: 16 / 9;
    border-radius: 12px;
    overflow: hidden;
    background: var(--bg-secondary);
  }

  .hero-img {
    width: 100%;
    height: 100%;
    object-fit: cover;
    transition: transform 0.3s ease;
  }

  .hero-media:hover .hero-img {
    transform: scale(1.02);
  }

  .hero-placeholder {
    width: 100%;
    height: 100%;
    background: linear-gradient(135deg, var(--bg-tertiary), var(--bg-secondary));
  }

  .hero-badge {
    position: absolute;
    top: 1rem;
    left: 1rem;
    background: rgba(15, 23, 32, 0.78);
    color: #FFFFFF;
    backdrop-filter: blur(8px);
    padding: 0.3rem 0.75rem;
    font-size: 0.75rem;
    font-weight: 600;
    letter-spacing: 0.02em;
    border-radius: var(--radius-md);
  }

  .hero-title {
    font-family: var(--font-serif);
    font-size: clamp(1.9rem, 3.4vw, 2.75rem);
    font-weight: 500;
    line-height: 1.12;
    letter-spacing: -0.03em;
    color: var(--ink);
  }

  .hero-title a:hover {
    color: var(--navy);
  }

  .hero-summary {
    font-size: 1.05rem;
    line-height: 1.6;
    color: var(--text-secondary);
  }

  .hero-meta {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    font-size: 0.875rem;
    color: var(--text-muted);
  }

  .hero-author {
    font-weight: 600;
    color: var(--text-primary);
  }

  .hero-sub {
    display: flex;
    flex-direction: column;
    gap: 0.25rem;
  }

  .sub-kicker {
    margin: 0 0 0.85rem;
    font-size: 0.8125rem;
    font-weight: 500;
    color: var(--text-muted);
  }

  .sub-list {
    display: flex;
    flex-direction: column;
    gap: 1.15rem;
  }

  .sub-card {
    display: flex;
    flex-direction: column;
    gap: 0.3rem;
    padding-bottom: 1.15rem;
    border-bottom: 1px solid var(--border-subtle);
  }

  .sub-card:last-child {
    border-bottom: none;
    padding-bottom: 0;
  }

  .sub-meta {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    font-size: 0.75rem;
    color: var(--text-muted);
  }

  .sub-category {
    font-weight: 600;
    color: var(--navy);
  }

  .sub-title {
    font-family: var(--font-serif);
    font-size: 1.2rem;
    font-weight: 500;
    line-height: 1.3;
    letter-spacing: -0.02em;
    color: var(--ink);
  }

  .sub-title a:hover {
    color: var(--navy);
  }

  .sub-summary {
    font-size: 0.875rem;
    line-height: 1.5;
    color: var(--text-secondary);
    display: -webkit-box;
    -webkit-line-clamp: 2;
    line-clamp: 2;
    -webkit-box-orient: vertical;
    overflow: hidden;
  }

  .home-section {
    margin-bottom: 3.75rem;
    scroll-margin-top: 88px;
  }

  /* the last section sits close to the footer */
  .home-section:last-child {
    margin-bottom: 0;
  }

  .stories-week {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 1.75rem;
  }

  @media (min-width: 900px) {
    .stories-week {
      grid-template-columns: 1.2fr 1fr;
      gap: 2.5rem;
      align-items: start;
    }
  }

  .story-lead {
    display: flex;
    flex-direction: column;
    gap: 0.85rem;
  }

  .story-lead-media {
    display: block;
    aspect-ratio: 16 / 10;
    border-radius: 12px;
    overflow: hidden;
    background: var(--bg-secondary);
  }

  .story-lead-media img,
  .story-thumb img,
  .thumb-fallback {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  .story-lead-title {
    font-family: var(--font-serif);
    font-size: clamp(1.35rem, 2vw, 1.7rem);
    font-weight: 500;
    line-height: 1.2;
    letter-spacing: -0.025em;
  }

  .story-lead-title a:hover,
  .story-row-body h3:hover {
    color: var(--navy);
  }

  .story-lead-summary {
    font-size: 0.95rem;
    line-height: 1.55;
    color: var(--text-secondary);
    display: -webkit-box;
    -webkit-line-clamp: 3;
    line-clamp: 3;
    -webkit-box-orient: vertical;
    overflow: hidden;
  }

  .story-side,
  .story-list {
    display: flex;
    flex-direction: column;
  }

  .story-row {
    display: grid;
    grid-template-columns: 92px 1fr;
    gap: 0.95rem;
    align-items: center;
    padding: 0.85rem 0;
    border-bottom: 1px solid var(--border-subtle);
  }

  .story-row:first-child {
    padding-top: 0;
  }

  .story-row:last-child {
    border-bottom: none;
    padding-bottom: 0;
  }

  .story-thumb {
    width: 92px;
    height: 72px;
    border-radius: 8px;
    overflow: hidden;
    background: var(--bg-tertiary);
  }

  .thumb-fallback {
    background: linear-gradient(135deg, var(--bg-tertiary), var(--bg-secondary));
  }

  .story-row-body h3 {
    margin: 0 0 0.3rem;
    font-family: var(--font-serif);
    font-size: 1.05rem;
    font-weight: 500;
    line-height: 1.3;
    letter-spacing: -0.02em;
    color: var(--ink);
  }

  .story-meta {
    display: flex;
    flex-wrap: wrap;
    gap: 0.4rem 0.75rem;
    margin: 0;
    font-size: 0.75rem;
    color: var(--text-muted);
  }

  .briefing-rail {
    display: grid;
    grid-auto-flow: column;
    grid-auto-columns: minmax(148px, 1fr);
    gap: 1.15rem;
    overflow-x: auto;
    padding-bottom: 0.35rem;
    scrollbar-width: thin;
  }

  .briefing-rail > :global(.media-card) {
    min-width: 148px;
  }

  .radio-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(240px, 1fr));
    gap: 1.15rem;
  }
</style>
