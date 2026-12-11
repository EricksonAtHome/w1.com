<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import ArticleCard from '$components/news/ArticleCard.svelte';
  import MediaCard from '$components/media/MediaCard.svelte';
  import EmptyState from '$components/common/EmptyState.svelte';
  import AssetMark from '$components/markets/AssetMark.svelte';
  import CoverStory from '$components/news/CoverStory.svelte';
  import MeetingCard from '$components/meetings/MeetingCard.svelte';
  import { formatPercent, formatPrice, trend } from '$lib/markets/format';

  export let data;


  const typeTabs = [
    { label: 'All', value: '' },
    { label: 'Articles', value: 'Article' },
    { label: 'Podcasts', value: 'Podcast' },
    { label: 'Episodes', value: 'PodcastEpisode' },
    { label: 'Audio', value: 'Audio' },
    { label: 'Books', value: 'Book' },
    { label: 'Creators', value: 'Creator' },
    { label: 'Radio', value: 'Radio' }
  ];

  $: hasResults = data.results && (
    (data.results.articles?.length || 0) +
    (data.results.podcasts?.length || 0) +
    (data.results.episodes?.length || 0) +
    (data.results.audio?.length || 0) +
    (data.results.books?.length || 0) +
    (data.results.creators?.length || 0) +
    (data.results.radio?.length || 0)
  ) + data.assets.length + data.feed.length + data.meetings.length > 0;
</script>

<SeoHead
  title={data.query ? `Search: "${data.query}" — Arabic Diraco` : 'Search — Arabic Diraco'}
  description="Search across articles, podcasts, music tracks, audio, digital books, and creators on Arabic Diraco."
/>

<div class="ad-band">
  <div class="ad-band-inner">
    <h1 class="ad-title">Search</h1>
    {#if data.query}<p class="search-for">Results for “{data.query}”</p>{:else}<p class="search-for">Type in the search bar above to search stocks, crypto, news, meetings, podcasts and more.</p>{/if}

    <!-- Type Filters -->
    {#if data.query}
      <nav class="ad-chips" aria-label="Filter results by media type">
        {#each typeTabs as tab}
          <a
            href="/search?q={encodeURIComponent(data.query)}{tab.value ? `&type=${tab.value}` : ''}"
            class="ad-chip"
            class:active={(!data.type && !tab.value) || (data.type === tab.value)}
          >
            {tab.label}
          </a>
        {/each}
      </nav>
    {/if}
  </div>
</div>

<div class="container search-page">

  <!-- Search Results Content -->
  {#if data.query}
    {#if hasResults}
      <div class="results-container">
        {#if data.assets.length > 0}
          <section class="results-group" aria-labelledby="markets-heading">
            <h2 id="markets-heading" class="group-title">Markets</h2>
            <ul class="asset-list">
              {#each data.assets as a (a.kind + a.id)}
                <li>
                  <a href={a.href} class="asset-row">
                    <AssetMark symbol={a.symbol} kind={a.kind} image={a.image} size={44} />
                    <span class="asset-text"><strong>{a.name}</strong><span>{a.symbol} · {a.kind === 'crypto' ? 'Crypto' : 'Stock'}</span></span>
                    {#if a.price !== null}
                      <span class="asset-price"><strong>{formatPrice(a.price)}</strong>{#if a.changePercent !== null}<span class="mk-{trend(a.changePercent)}">{formatPercent(a.changePercent)}</span>{/if}</span>
                    {/if}
                  </a>
                </li>
              {/each}
            </ul>
          </section>
        {/if}

        {#if data.meetings.length > 0}
          <section class="results-group" aria-labelledby="meetings-heading">
            <h2 id="meetings-heading" class="group-title">Meetings ({data.meetings.length})</h2>
            <ul class="meeting-list">
              {#each data.meetings as m (m.slug)}<li><MeetingCard meeting={m} compact /></li>{/each}
            </ul>
          </section>
        {/if}

        {#if data.feed.length > 0}
          <section class="results-group" aria-labelledby="feed-heading">
            <h2 id="feed-heading" class="group-title">From the news feeds ({data.feed.length})</h2>
            <ul class="feed-grid">
              {#each data.feed as a (a.id)}<li><CoverStory article={a} size="sm" /></li>{/each}
            </ul>
          </section>
        {/if}

        <!-- Articles Results -->
        {#if (!data.type || data.type === 'Article') && data.results?.articles && data.results.articles.length > 0}
          <section class="results-group" aria-labelledby="articles-heading">
            <h2 id="articles-heading" class="group-title">Articles ({data.results.articles.length})</h2>
            <div class="articles-grid ad-swipe">
              {#each data.results.articles as article}
                <ArticleCard {article} />
              {/each}
            </div>
          </section>
        {/if}

        <!-- Podcasts Results -->
        {#if (!data.type || data.type === 'Podcast') && data.results?.podcasts && data.results.podcasts.length > 0}
          <section class="results-group" aria-labelledby="podcasts-heading">
            <h2 id="podcasts-heading" class="group-title">Podcasts ({data.results.podcasts.length})</h2>
            <div class="media-grid ad-swipe">
              {#each data.results.podcasts as pod}
                <MediaCard
                  id={pod.id}
                  title={pod.title}
                  creator={pod.authorName || 'Arabic Diraco Podcast'}
                  artworkUrl={pod.coverImageUrl}
                  type="podcast"
                  href="/podcasts/{pod.slug}"
                />
              {/each}
            </div>
          </section>
        {/if}

        <!-- Audio Results -->
        {#if (!data.type || data.type === 'Audio') && data.results?.audio && data.results.audio.length > 0}
          <section class="results-group" aria-labelledby="audio-heading">
            <h2 id="audio-heading" class="group-title">Audio & Music ({data.results.audio.length})</h2>
            <div class="media-grid ad-swipe">
              {#each data.results.audio as track}
                <MediaCard
                  id={track.id}
                  title={track.title}
                  creator={track.artist || 'Arabic Diraco Artist'}
                  artworkUrl={track.coverImageUrl}
                  type="audio"
                  href="/audio/{track.id}"
                  streamUrl={track.streamUrl || `/api/v1/audio/${track.id}/stream`}
                  durationSeconds={track.durationSeconds}
                />
              {/each}
            </div>
          </section>
        {/if}

        <!-- Books Results -->
        {#if (!data.type || data.type === 'Book') && data.results?.books && data.results.books.length > 0}
          <section class="results-group" aria-labelledby="books-heading">
            <h2 id="books-heading" class="group-title">Books ({data.results.books.length})</h2>
            <div class="media-grid ad-swipe">
              {#each data.results.books as book}
                <MediaCard
                  id={book.id}
                  title={book.title}
                  creator={book.author || 'Arabic Diraco Author'}
                  artworkUrl={book.coverImageUrl}
                  type="book"
                  href="/books/{book.slug || book.id}"
                />
              {/each}
            </div>
          </section>
        {/if}

        <!-- Creators Results -->
        {#if (!data.type || data.type === 'Creator') && data.results?.creators && data.results.creators.length > 0}
          <section class="results-group" aria-labelledby="creators-heading">
            <h2 id="creators-heading" class="group-title">Creators ({data.results.creators.length})</h2>
            <div class="creators-grid ad-swipe">
              {#each data.results.creators as creator}
                <a href="/creators/{creator.username}" class="creator-card">
                  <div class="creator-avatar">
                    {#if creator.avatarUrl}
                      <img src={creator.avatarUrl} alt="" class="avatar-img" />
                    {:else}
                      <div class="avatar-fallback">{creator.displayName[0]}</div>
                    {/if}
                  </div>
                  <div class="creator-details">
                    <h3 class="creator-name">{creator.displayName}</h3>
                    <span class="creator-handle">@{creator.username}</span>
                    {#if creator.bio}
                      <p class="creator-bio">{creator.bio}</p>
                    {/if}
                  </div>
                </a>
              {/each}
            </div>
          </section>
        {/if}

        <!-- Radio Results -->
        {#if (!data.type || data.type === 'Radio') && data.results?.radio && data.results.radio.length > 0}
          <section class="results-group" aria-labelledby="radio-heading">
            <h2 id="radio-heading" class="group-title">Radio Stations ({data.results.radio.length})</h2>
            <div class="media-grid ad-swipe">
              {#each data.results.radio as station}
                <MediaCard
                  id={station.id}
                  title={station.name}
                  creator={station.currentProgram || 'Live Radio'}
                  artworkUrl={station.logoUrl}
                  type="radio"
                  href="/radio/{station.slug}"
                  streamUrl={station.streamUrl}
                  badge="LIVE"
                />
              {/each}
            </div>
          </section>
        {/if}
      </div>
    {:else}
      <EmptyState
        title="No Results Found"
        description="We couldn't find anything matching &quot;{data.query}&quot;. Try different keywords or browse categories."
      />
    {/if}
  {:else}
    <div class="search-initial">
      <p class="search-prompt">Type in a search term above to explore news, podcasts, audio tracks, and literature.</p>
    </div>
  {/if}
</div>

<style>
  .search-for {
    margin: 0.5rem 0 0;
    font-size: 1.0625rem;
    color: var(--ad-muted);
  }

  .asset-list,
  .meeting-list,
  .feed-grid {
    list-style: none;
    margin: 0;
    padding: 0;
  }

  .asset-list {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(18rem, 1fr));
    gap: 0.5rem 1.5rem;
  }

  .asset-row {
    display: flex;
    align-items: center;
    gap: 0.875rem;
    padding: 0.75rem 0.875rem;
    border-radius: 1rem;
    color: var(--ad-navy);
    text-decoration: none;
  }

  .asset-row:hover {
    background: var(--ad-band, #f1f3f5);
  }

  .asset-text {
    flex: 1;
    min-width: 0;
    display: grid;
  }

  .asset-text strong {
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  .asset-text span,
  .asset-price span {
    font-size: 0.8125rem;
    color: var(--ad-muted);
  }

  .asset-price {
    display: grid;
    justify-items: end;
    font-variant-numeric: tabular-nums;
  }

  .asset-price .mk-up {
    color: var(--mk-up);
  }

  .asset-price .mk-down {
    color: var(--mk-down);
  }

  .meeting-list {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(20rem, 1fr));
    gap: 1rem 1.5rem;
  }

  .feed-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(17rem, 1fr));
    gap: 2rem 1.5rem;
  }

  .search-page {
    padding-top: 2rem;
    padding-bottom: 5rem;
  }

  .main-search-bar {
    display: flex;
    gap: 0.75rem;
    max-width: 720px;
    margin-top: 1rem;
  }

  .input-wrapper {
    position: relative;
    flex: 1;
    display: flex;
    align-items: center;
  }

  .search-icon {
    position: absolute;
    left: 1.2rem;
    color: var(--text-muted);
    pointer-events: none;
  }

  .search-text-input {
    width: 100%;
    padding: 0.85rem 1rem 0.85rem 3.2rem;
    border-radius: var(--radius-md);
    border: 1px solid var(--ad-input-line);
    background: #ffffff;
    color: var(--ad-text);
    font-size: 1rem;
    min-height: 3rem;
  }

  .search-text-input:focus {
    outline: none;
    border-color: var(--border-focus);
    box-shadow: 0 0 0 3px rgba(77, 116, 164, 0.2);
  }

  .submit-search-btn {
    padding: 0.85rem 1.75rem;
    border-radius: var(--radius-md);
    background: var(--accent);
    color: #FFFFFF;
    font-family: var(--ad-heading-font);
    font-weight: 600;
    font-size: 1rem;
    min-height: 3rem;
    transition: background 0.15s ease;
  }

  .submit-search-btn:hover {
    background: var(--accent-hover);
  }

  .results-group {
    margin-bottom: 3.5rem;
  }

  .group-title {
    font-size: 1.35rem;
    font-weight: 800;
    color: var(--text-primary);
    margin-bottom: 1.25rem;
    padding-bottom: 0.5rem;
    border-bottom: 1px solid var(--border-color);
  }

  .articles-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(300px, 1fr));
    gap: 1.5rem;
  }

  .media-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(180px, 1fr));
    gap: 1.5rem;
  }

  .creators-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(260px, 1fr));
    gap: 1.25rem;
  }

  .creator-card {
    display: flex;
    align-items: center;
    gap: 1rem;
    padding: 1rem;
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-lg);
    transition: transform 0.15s ease;
  }

  .creator-card:hover {
    transform: translateY(-2px);
    border-color: var(--border-focus);
  }

  .creator-avatar {
    width: 48px;
    height: 48px;
    border-radius: 50%;
    overflow: hidden;
    background: var(--bg-secondary);
    flex-shrink: 0;
  }

  .creator-details {
    display: flex;
    flex-direction: column;
    gap: 0.15rem;
  }

  .creator-name {
    font-size: 1rem;
    font-weight: 700;
    color: var(--text-primary);
  }

  .creator-handle {
    font-size: 0.75rem;
    color: var(--text-muted);
  }

  .creator-bio {
    font-size: 0.8125rem;
    color: var(--text-secondary);
    margin-top: 0.25rem;
    display: -webkit-box;
    -webkit-line-clamp: 1;
    line-clamp: 1;
    -webkit-box-orient: vertical;
    overflow: hidden;
  }

  .search-initial {
    padding: 4rem 0;
    text-align: center;
  }

  .search-prompt {
    font-size: 1.125rem;
    color: var(--text-muted);
  }
</style>
