<script lang="ts">
  import { enhance } from '$app/forms';
  import SeoHead from '$components/common/SeoHead.svelte';
  import EmptyState from '$components/common/EmptyState.svelte';
  import { playbackController } from '$lib/stores/player';

  export let data;

  $: playlist = data.playlist;

  function handlePlayAll() {
    if (!playlist.items || playlist.items.length === 0) return;

    const queue = (playlist.items || []).map(item => ({
      id: item.mediaId,
      title: item.title ?? 'Untitled',
      creator: item.creator ?? 'Arabic Diraco Artist',
      artworkUrl: item.artworkUrl,
      streamUrl: item.streamUrl || `/api/v1/audio/${item.mediaId}/stream`,
      type: 'audio' as const,
      durationSeconds: item.durationSeconds || 0
    }));

    playbackController.playTrack(queue[0], queue);
  }
</script>

<SeoHead
  title="{playlist.title} — Arabic Diraco Playlists"
  description={playlist.description || `Listen to ${playlist.title} on Arabic Diraco.`}
  noIndex={true}
/>

<div class="ad-band ad-band--detail">
  <div class="ad-band-inner">
    <a href="/playlists" class="ad-back">Back to Playlists</a>
    <header class="playlist-header">
      <div class="playlist-art">
        <svg width="48" height="48" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <polygon points="12 2 15.09 8.26 22 9.27 17 14.14 18.18 21.02 12 17.77 5.82 21.02 7 14.14 2 9.27 8.91 8.26 12 2"/>
        </svg>
      </div>

      <div class="playlist-meta">
        <span class="playlist-type">{playlist.isPublic ? 'Public Playlist' : 'Private Playlist'}</span>
        <h1 class="playlist-title">{playlist.title}</h1>
        {#if playlist.description}
          <p class="playlist-desc">{playlist.description}</p>
        {/if}
        <span class="item-count">{playlist.items?.length || 0} tracks</span>

        {#if playlist.items && playlist.items.length > 0}
          <div class="action-row">
            <button type="button" class="btn-play-all" on:click={handlePlayAll}>
              <svg width="18" height="18" viewBox="0 0 24 24" fill="currentColor">
                <polygon points="5 3 19 12 5 21 5 3"/>
              </svg>
              <span>Play All</span>
            </button>
          </div>
        {/if}
      </div>
    </header>
  </div>
</div>

<div class="container playlist-page">
  <!-- Playlist Items List -->
  {#if playlist.items && playlist.items.length > 0}
    <div class="items-list">
      {#each playlist.items as item, idx}
        <div class="item-row">
          <span class="item-idx">{idx + 1}</span>
          <div class="item-content">
            <h3 class="item-title">{item.title}</h3>
            {#if item.creator}
              <span class="item-creator">{item.creator}</span>
            {/if}
          </div>

          <form action="?/removeItem" method="POST" use:enhance>
            <input type="hidden" name="itemId" value={item.id} />
            <button type="submit" class="btn-remove-item" aria-label="Remove from playlist">
              &times;
            </button>
          </form>
        </div>
      {/each}
    </div>
  {:else}
    <EmptyState
      title="Playlist is Empty"
      description="This playlist doesn't contain any tracks or episodes yet. Browse audio or podcasts to add media."
    />
  {/if}
</div>

<style>
  .playlist-page {
    max-width: 860px;
    padding-top: 1.5rem;
    padding-bottom: 5rem;
  }

  .playlist-header {
    display: flex;
    flex-direction: column;
    gap: 1.5rem;
    margin-bottom: 3rem;
    padding-bottom: 2rem;
    border-bottom: 1px solid var(--border-color);
  }

  @media (min-width: 640px) {
    .playlist-header {
      flex-direction: row;
      align-items: center;
      gap: 2.5rem;
    }
  }

  .playlist-art {
    width: 140px;
    height: 140px;
    border-radius: var(--radius-xl);
    background: var(--bg-secondary);
    display: flex;
    align-items: center;
    justify-content: center;
    color: var(--accent);
    flex-shrink: 0;
  }

  .playlist-meta {
    display: flex;
    flex-direction: column;
    gap: 0.4rem;
  }

  .playlist-type {
    font-size: 0.75rem;
    font-weight: 700;
    text-transform: uppercase;
    color: var(--accent);
  }

  .playlist-title {
    font-size: 2rem;
    font-weight: 900;
    color: var(--text-primary);
  }

  .playlist-desc {
    font-size: 0.9375rem;
    color: var(--text-secondary);
  }

  .item-count {
    font-size: 0.8125rem;
    color: var(--text-muted);
  }

  .action-row {
    margin-top: 0.75rem;
  }

  .btn-play-all {
    display: inline-flex;
    align-items: center;
    gap: 0.5rem;
    padding: 0.65rem 1.5rem;
    border-radius: var(--radius-md);
    background: var(--accent);
    color: #FFFFFF;
    font-weight: 700;
    font-size: 0.875rem;
    transition: transform 0.15s ease;
  }

  .btn-play-all:hover {
    transform: scale(1.02);
  }

  .items-list {
    display: flex;
    flex-direction: column;
    gap: 0.5rem;
  }

  .item-row {
    display: flex;
    align-items: center;
    gap: 1.25rem;
    padding: 0.85rem 1.25rem;
    border-radius: var(--radius-lg);
    background: var(--bg-card);
    border: 1px solid var(--border-color);
  }

  .item-idx {
    font-size: 0.875rem;
    font-weight: 700;
    color: var(--text-muted);
    width: 20px;
  }

  .item-content {
    flex: 1;
    display: flex;
    flex-direction: column;
    gap: 0.15rem;
  }

  .item-title {
    font-size: 0.9375rem;
    font-weight: 700;
    color: var(--text-primary);
  }

  .item-creator {
    font-size: 0.8125rem;
    color: var(--text-secondary);
  }

  .btn-remove-item {
    font-size: 1.25rem;
    color: var(--text-muted);
    padding: 0.25rem 0.5rem;
    border-radius: var(--radius-md);
  }

  .btn-remove-item:hover {
    color: var(--danger);
    background: var(--danger-subtle);
  }
</style>
