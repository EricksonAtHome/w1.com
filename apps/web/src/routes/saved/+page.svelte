<script lang="ts">
  import { itemHref } from '$lib/home/sectionPresentation';
  import { enhance } from '$app/forms';
  import SeoHead from '$components/common/SeoHead.svelte';
  import EmptyState from '$components/common/EmptyState.svelte';

  export let data;

  const typeOptions = [
    { label: 'All Saved', value: '' },
    { label: 'Articles', value: 'Article' },
    { label: 'Podcasts', value: 'Podcast' },
    { label: 'Episodes', value: 'PodcastEpisode' },
    { label: 'Audio', value: 'Audio' },
    { label: 'Books', value: 'Book' }
  ];
</script>

<SeoHead
  title="Saved Content & Bookmarks — Arabic Diraco"
  description="Access your saved articles, episodes, and books."
  noIndex={true}
/>

<div class="ad-band">
  <div class="ad-band-inner">
    <h1 class="ad-title">Saved Content</h1>
    <p class="ad-subtitle">Your personal archive of stories, episodes, and books saved for later.</p>

    <!-- Type Pills -->
    <nav class="ad-chips" aria-label="Filter saved content by type">
      {#each typeOptions as opt}
        <a
          href="/saved{opt.value ? `?type=${opt.value}` : ''}"
          class="ad-chip"
          class:active={(!data.selectedType && !opt.value) || (data.selectedType === opt.value)}
        >
          {opt.label}
        </a>
      {/each}
    </nav>
  </div>
</div>

<div class="container saved-page">

  {#if data.savedItems && data.savedItems.length > 0}
    <div class="saved-grid">
      {#each data.savedItems as item}
        <article class="saved-item-card">
          <div class="card-main">
            <span class="type-badge">{item.contentType}</span>
            <h2 class="card-title">
              <a href={itemHref({ type: item.contentType, id: item.slug || item.contentId })}>{item.title}</a>
            </h2>
            {#if item.author}
              <p class="card-author">{item.author}</p>
            {/if}
          </div>

          <div class="card-footer">
            <form action="?/remove" method="POST" use:enhance>
              <input type="hidden" name="id" value={item.id} />
              <button type="submit" class="btn-remove" aria-label="Remove from saved">
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <path d="M3 6h18"/>
                  <path d="M19 6v14c0 1-1 2-2 2H7c-1 0-2-1-2-2V6"/>
                  <path d="M8 6V4c0-1 1-2 2-2h4c1 0 2 1 2 2v2"/>
                </svg>
                <span>Remove</span>
              </button>
            </form>
          </div>
        </article>
      {/each}
    </div>
  {:else}
    <EmptyState
      title="No Saved Content"
      description="You haven't saved any items {data.selectedType ? `under ${data.selectedType}` : ''} yet. Click the bookmark icon on any story, show, or book to save it."
    />
  {/if}
</div>

<style>
  .saved-page {
    padding-top: 2rem;
    padding-bottom: 5rem;
  }

  .saved-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(280px, 1fr));
    gap: 1.5rem;
  }

  .saved-item-card {
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-xl);
    padding: 1.5rem;
    display: flex;
    flex-direction: column;
    justify-content: space-between;
    gap: 1.25rem;
    transition: all 0.15s ease;
  }

  .saved-item-card:hover {
    transform: translateY(-2px);
    border-color: var(--border-focus);
  }

  .card-main {
    display: flex;
    flex-direction: column;
    gap: 0.35rem;
  }

  .type-badge {
    font-size: 0.6875rem;
    font-weight: 700;
    text-transform: uppercase;
    color: var(--accent);
  }

  .card-title {
    font-size: 1.125rem;
    font-weight: 700;
    color: var(--text-primary);
    line-height: 1.35;
  }

  .card-title a:hover {
    color: var(--accent);
  }

  .card-author {
    font-size: 0.8125rem;
    color: var(--text-muted);
  }

  .card-footer {
    display: flex;
    justify-content: flex-end;
    padding-top: 0.75rem;
    border-top: 1px solid var(--border-subtle);
  }

  .btn-remove {
    display: inline-flex;
    align-items: center;
    gap: 0.35rem;
    font-size: 0.75rem;
    color: var(--text-muted);
    font-weight: 600;
    transition: color 0.15s ease;
  }

  .btn-remove:hover {
    color: var(--danger);
  }
</style>
