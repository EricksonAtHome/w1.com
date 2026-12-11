<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import MediaCard from '$components/media/MediaCard.svelte';
  import EmptyState from '$components/common/EmptyState.svelte';

  export let data;

  $: feed = data.discoveryFeed;
</script>

<SeoHead
  title="Discover — Cross-Format Media Explorer | Arabic Diraco"
  description="Explore trending journalism, podcasts, master audio tracks, and digital books curated across the Arabic Diraco ecosystem."
/>

<div class="ad-band">
  <div class="ad-band-inner">
    <h1 class="ad-title">Discover Arabic Diraco</h1>
    <p class="ad-subtitle">Curated stories, sound, and literature brought together in one unified feed.</p>
  </div>
</div>

<div class="container discover-page">

  <!-- Featured Discoveries -->
  {#if feed?.featured && feed.featured.length > 0}
    <section class="discover-section" aria-labelledby="featured-heading">
      <h2 id="featured-heading" class="section-title">Editor's Picks</h2>
      <div class="media-grid ad-swipe">
        {#each feed.featured as item}
          <MediaCard
            id={item.id}
            title={item.title}
            creator={item.creator?.displayName || item.creator?.username || 'Arabic Diraco'}
            artworkUrl={item.imageUrl}
            type={item.type.toLowerCase() === 'podcast' ? 'podcast' : item.type.toLowerCase() === 'book' ? 'book' : 'audio'}
            href="/{item.type.toLowerCase()}s/{item.id}"
            badge={item.type}
          />
        {/each}
      </div>
    </section>
  {/if}

  <!-- Trending Items -->
  {#if data.trending && data.trending.length > 0}
    <section class="discover-section" aria-labelledby="trending-heading">
      <h2 id="trending-heading" class="section-title">Trending Across Formats</h2>
      <div class="trending-grid ad-swipe">
        {#each data.trending as trend, idx}
          <div class="trending-card">
            <span class="trend-rank">0{idx + 1}</span>
            <div class="trend-body">
              <span class="trend-badge">{trend.type}</span>
              <h3 class="trend-title">
                <a href="/{trend.type.toLowerCase()}s/{trend.id}">{trend.title}</a>
              </h3>
              {#if trend.creator}
                <p class="trend-author">{trend.creator.displayName || trend.creator.username}</p>
              {/if}
              <span class="trend-views">{trend.playsOrViews.toLocaleString()} views • {trend.likes} likes</span>
            </div>
          </div>
        {/each}
      </div>
    </section>
  {/if}

  <!-- Recommended For You (if personalized) -->
  {#if feed?.forYou && feed.forYou.length > 0}
    <section class="discover-section" aria-labelledby="for-you-heading">
      <h2 id="for-you-heading" class="section-title">Recommended For You</h2>
      <div class="media-grid ad-swipe">
        {#each feed.forYou as item}
          <MediaCard
            id={item.id}
            title={item.title}
            creator={item.creator?.displayName || item.creator?.username || 'Arabic Diraco'}
            artworkUrl={item.imageUrl}
            type={item.type.toLowerCase() === 'podcast' ? 'podcast' : item.type.toLowerCase() === 'book' ? 'book' : 'audio'}
            href="/{item.type.toLowerCase()}s/{item.id}"
            badge={item.reason || item.type}
          />
        {/each}
      </div>
    </section>
  {/if}

  {#if (!feed?.featured || feed.featured.length === 0) && (!data.trending || data.trending.length === 0)}
    <EmptyState
      title="Discoveries Incoming"
      description="We're compiling fresh highlights across the platform. Check back shortly."
    />
  {/if}
</div>

<style>
  .discover-page {
    padding-top: 2rem;
    padding-bottom: 5rem;
  }

  .discover-section {
    margin-bottom: 4rem;
  }

  .section-title {
    font-size: 1.5rem;
    font-weight: 800;
    letter-spacing: -0.02em;
    color: var(--text-primary);
    margin-bottom: 1.5rem;
  }

  .media-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(180px, 1fr));
    gap: 1.5rem;
  }

  .trending-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(320px, 1fr));
    gap: 1.25rem;
  }

  .trending-card {
    display: flex;
    align-items: flex-start;
    gap: 1.25rem;
    padding: 1.25rem;
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-lg);
  }

  .trend-rank {
    font-size: 2rem;
    font-weight: 900;
    color: var(--text-muted);
    line-height: 1;
  }

  .trend-body {
    display: flex;
    flex-direction: column;
    gap: 0.25rem;
  }

  .trend-badge {
    font-size: 0.6875rem;
    font-weight: 700;
    text-transform: uppercase;
    color: var(--accent);
  }

  .trend-title {
    font-size: 1rem;
    font-weight: 700;
    color: var(--text-primary);
    line-height: 1.35;
  }

  .trend-title a:hover {
    color: var(--accent);
  }

  .trend-author {
    font-size: 0.8125rem;
    color: var(--text-secondary);
  }

  .trend-views {
    font-size: 0.75rem;
    color: var(--text-muted);
    margin-top: 0.25rem;
  }
</style>
