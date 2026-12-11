<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import MediaCard from '$components/media/MediaCard.svelte';
  import EmptyState from '$components/common/EmptyState.svelte';
  import { playbackController } from '$lib/stores/player';
  import type { AudioTrack } from '@arabicdiraco/sdk';

  export let data;

  const genres = [
    { name: 'All Genres', href: '/audio' },
    { name: 'Electronic', href: '/audio?genre=Electronic' },
    { name: 'Ambient', href: '/audio?genre=Ambient' },
    { name: 'Classical', href: '/audio?genre=Classical' },
    { name: 'Jazz', href: '/audio?genre=Jazz' },
    { name: 'Soundtrack', href: '/audio?genre=Soundtrack' },
    { name: 'Lo-Fi', href: '/audio?genre=Lo-Fi' }
  ];

  $: totalPages = Math.ceil(data.totalCount / data.pageSize);

  function handlePlayAll() {
    if (!data.tracks || data.tracks.length === 0) return;
    const queue = data.tracks.map(t => ({
      id: t.id,
      title: t.title,
      creator: t.artist || t.creator?.displayName || 'Arabic Diraco Artist',
      artworkUrl: t.coverImageUrl,
      streamUrl: t.streamUrl || `/api/v1/audio/${t.id}/stream`,
      type: 'audio' as const,
      durationSeconds: t.durationSeconds || 0
    }));

    playbackController.playTrack(queue[0], queue);
  }
</script>

<SeoHead
  title="High-Fidelity Audio & Music — Arabic Diraco"
  description="Stream studio-master audio tracks, ambient soundscapes, orchestral works, and independent music on Arabic Diraco."
/>

<div class="ad-band">
  <div class="ad-band-inner">
    <div class="header-main">
      <div>
        <h1 class="ad-title">Audio & Music</h1>
        <p class="ad-subtitle">Studio-quality audio, soundtracks, and independent productions delivered in uncompressed high-fidelity.</p>
      </div>

      {#if data.tracks && data.tracks.length > 0}
        <button type="button" class="play-all-btn" on:click={handlePlayAll}>
          <svg width="18" height="18" viewBox="0 0 24 24" fill="currentColor">
            <polygon points="5 3 19 12 5 21 5 3" />
          </svg>
          <span>Play All</span>
        </button>
      {/if}
    </div>

    <!-- Genre Filter Pills -->
    <nav class="ad-chips" aria-label="Audio Genres">
      {#each genres as g}
        <a
          href={g.href}
          class="ad-chip"
          class:active={(!data.selectedGenre && g.href === '/audio') || (data.selectedGenre && g.href.includes(data.selectedGenre))}
        >
          {g.name}
        </a>
      {/each}
    </nav>
  </div>
</div>

<div class="container audio-page">

  {#if data.tracks && data.tracks.length > 0}
    <div class="tracks-grid">
      {#each data.tracks as track}
        <MediaCard
          id={track.id}
          title={track.title}
          creator={track.artist || track.creator?.displayName || 'Arabic Diraco Artist'}
          artworkUrl={track.coverImageUrl}
          type="audio"
          href="/audio/{track.id}"
          streamUrl={track.streamUrl || `/api/v1/audio/${track.id}/stream`}
          durationSeconds={track.durationSeconds}
          badge={track.genre}
        />
      {/each}
    </div>

    <!-- Pagination -->
    {#if totalPages > 1}
      <nav class="pagination" aria-label="Audio pages">
        {#if data.currentPage > 1}
          <a href="/audio?page={data.currentPage - 1}{data.selectedGenre ? `&genre=${data.selectedGenre}` : ''}" class="page-btn">Previous</a>
        {/if}

        <span class="page-info">Page {data.currentPage} of {totalPages}</span>

        {#if data.currentPage < totalPages}
          <a href="/audio?page={data.currentPage + 1}{data.selectedGenre ? `&genre=${data.selectedGenre}` : ''}" class="page-btn">Next</a>
        {/if}
      </nav>
    {/if}
  {:else}
    <EmptyState
      title="No Audio Tracks Found"
      description="There are currently no audio tracks found matching your selection."
    />
  {/if}
</div>

<style>
  .audio-page {
    padding-top: 2rem;
    padding-bottom: 4rem;
  }

  .header-main {
    display: flex;
    justify-content: space-between;
    align-items: flex-start;
    gap: 1.5rem;
    flex-wrap: wrap;
    margin-bottom: 1.5rem;
  }

  .play-all-btn {
    display: inline-flex;
    align-items: center;
    gap: 0.5rem;
    padding: 0.65rem 1.4rem;
    border-radius: var(--radius-md);
    background: var(--accent);
    color: #FFFFFF;
    font-weight: 700;
    font-size: 0.9375rem;
    transition: transform 0.15s ease;
  }

  .play-all-btn:hover {
    transform: scale(1.03);
  }

  .tracks-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(200px, 1fr));
    gap: 2rem;
  }

  .pagination {
    display: flex;
    justify-content: center;
    align-items: center;
    gap: 1rem;
    margin-top: 3.5rem;
    padding-top: 2rem;
    border-top: 1px solid var(--border-subtle);
  }

  .page-btn {
    padding: 0.5rem 1.25rem;
    border-radius: var(--radius-md);
    background: var(--bg-secondary);
    color: var(--text-primary);
    font-weight: 600;
    font-size: 0.875rem;
    transition: background 0.15s ease;
  }

  .page-btn:hover {
    background: var(--bg-tertiary);
  }

  .page-info {
    font-size: 0.875rem;
    color: var(--text-secondary);
  }
</style>
