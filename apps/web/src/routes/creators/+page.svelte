<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import FollowButton from '$components/social/FollowButton.svelte';
  import EmptyState from '$components/common/EmptyState.svelte';

  export let data;

  $: totalPages = Math.ceil(data.totalCount / data.pageSize);
</script>

<SeoHead
  title="Creators & Journalists Directory — Arabic Diraco"
  description="Discover independent journalists, podcast hosts, writers, and artists publishing on Arabic Diraco."
/>

<div class="ad-band">
  <div class="ad-band-inner">
    <h1 class="ad-title">Creators & Authors</h1>
    <p class="ad-subtitle">Independent thinkers, investigative reporters, and storytellers from around the globe.</p>
  </div>
</div>

<div class="container creators-page">

  {#if data.creators && data.creators.length > 0}
    <div class="creators-grid">
      {#each data.creators as creator}
        <article class="creator-card">
          <div class="creator-top">
            <div class="creator-avatar">
              {#if creator.avatarUrl}
                <img src={creator.avatarUrl} alt="" class="avatar-img" />
              {:else}
                <div class="avatar-fallback">{creator.displayName[0]}</div>
              {/if}
            </div>

            <div class="creator-header-meta">
              <div class="name-row">
                <h2 class="creator-name">
                  <a href="/creators/{creator.username}">{creator.displayName}</a>
                </h2>
                {#if creator.isVerified}
                  <svg class="verified-icon" width="16" height="16" viewBox="0 0 24 24" fill="var(--accent)">
                    <path d="M12 2C6.48 2 2 6.48 2 12s4.48 10 10 10 10-4.48 10-10S17.52 2 12 2zm-2 15l-5-5 1.41-1.41L10 14.17l7.59-7.59L19 8l-9 9z"/>
                  </svg>
                {/if}
              </div>
              <span class="creator-handle">@{creator.username}</span>
            </div>
          </div>

          {#if creator.bio}
            <p class="creator-bio">{creator.bio}</p>
          {/if}

          <div class="creator-footer">
            <span class="follower-count">
              <strong>{creator.followerCount || 0}</strong> followers
            </span>

            <FollowButton
              creatorId={creator.id}
            />
          </div>
        </article>
      {/each}
    </div>

    {#if totalPages > 1}
      <nav class="pagination" aria-label="Creators pages">
        {#if data.currentPage > 1}
          <a href="/creators?page={data.currentPage - 1}" class="page-btn">Previous</a>
        {/if}

        <span class="page-info">Page {data.currentPage} of {totalPages}</span>

        {#if data.currentPage < totalPages}
          <a href="/creators?page={data.currentPage + 1}" class="page-btn">Next</a>
        {/if}
      </nav>
    {/if}
  {:else}
    <EmptyState
      title="No Creators Found"
      description="There are currently no creator profiles available."
    />
  {/if}
</div>

<style>
  .creators-page {
    padding-top: 2rem;
    padding-bottom: 5rem;
  }

  .creators-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(320px, 1fr));
    gap: 1.5rem;
  }

  .creator-card {
    display: flex;
    flex-direction: column;
    justify-content: space-between;
    gap: 1.25rem;
    padding: 1.5rem;
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-xl);
    transition: all 0.2s ease;
  }

  .creator-card:hover {
    transform: translateY(-2px);
    border-color: var(--border-focus);
    box-shadow: var(--shadow-md);
  }

  .creator-top {
    display: flex;
    align-items: center;
    gap: 1rem;
  }

  .creator-avatar {
    width: 56px;
    height: 56px;
    border-radius: 50%;
    overflow: hidden;
    background: var(--bg-secondary);
    flex-shrink: 0;
  }

  .avatar-img {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  .avatar-fallback {
    width: 100%;
    height: 100%;
    background: var(--accent);
    color: #FFFFFF;
    display: flex;
    align-items: center;
    justify-content: center;
    font-weight: 800;
    font-size: 1.25rem;
  }

  .name-row {
    display: flex;
    align-items: center;
    gap: 0.35rem;
  }

  .creator-name {
    font-size: 1.125rem;
    font-weight: 800;
    color: var(--text-primary);
  }

  .creator-name a:hover {
    color: var(--accent);
  }

  .creator-handle {
    font-size: 0.8125rem;
    color: var(--text-muted);
  }

  .creator-bio {
    font-size: 0.875rem;
    color: var(--text-secondary);
    line-height: 1.5;
    display: -webkit-box;
    -webkit-line-clamp: 2;
    line-clamp: 2;
    -webkit-box-orient: vertical;
    overflow: hidden;
  }

  .creator-footer {
    display: flex;
    justify-content: space-between;
    align-items: center;
    padding-top: 1rem;
    border-top: 1px solid var(--border-subtle);
  }

  .follower-count {
    font-size: 0.8125rem;
    color: var(--text-muted);
  }

  .follower-count strong {
    color: var(--text-primary);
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
  }

  .page-info {
    font-size: 0.875rem;
    color: var(--text-secondary);
  }
</style>
