<script lang="ts">
  import { enhance } from '$app/forms';
  import SeoHead from '$components/common/SeoHead.svelte';
  import Button from '$components/common/Button.svelte';
  import EmptyState from '$components/common/EmptyState.svelte';

  export let data;
  export let form;

  let isCreateModalOpen = false;
  let isSubmitting = false;
</script>

<SeoHead
  title="My Playlists — Arabic Diraco"
  description="Manage your custom audio and podcast playlists on Arabic Diraco."
  noIndex={true}
/>

<div class="ad-band">
  <div class="ad-band-inner">
    <div class="header-row">
      <div>
        <h1 class="ad-title">My Playlists</h1>
        <p class="ad-subtitle">Custom queues and collections across podcasts and music.</p>
      </div>

      <button
        type="button"
        class="create-btn"
        on:click={() => (isCreateModalOpen = true)}
      >
        + New Playlist
      </button>
    </div>
  </div>
</div>

<div class="container playlists-page">

  {#if isCreateModalOpen}
    <div class="modal-backdrop" role="dialog" aria-modal="true" aria-labelledby="modal-title">
      <div class="modal-card">
        <div class="modal-header">
          <h2 id="modal-title" class="modal-title">Create Playlist</h2>
          <button type="button" class="close-btn" on:click={() => (isCreateModalOpen = false)} aria-label="Close modal">&times;</button>
        </div>

        {#if form?.error}
          <div class="alert alert-error">{form.error}</div>
        {/if}

        <form
          method="POST"
          action="?/create"
          class="modal-form"
          use:enhance={() => {
            isSubmitting = true;
            return async ({ update, result }) => {
              isSubmitting = false;
              if (result.type === 'success') {
                isCreateModalOpen = false;
              }
              await update();
            };
          }}
        >
          <div class="form-group">
            <label for="title" class="form-label">Playlist Title</label>
            <input
              type="text"
              id="title"
              name="title"
              class="form-input"
              placeholder="e.g. Daily Briefs & Deep Sound"
              required
            />
          </div>

          <div class="form-group">
            <label for="description" class="form-label">Description (optional)</label>
            <textarea
              id="description"
              name="description"
              rows="3"
              class="form-input"
              placeholder="What is this collection about?"
            ></textarea>
          </div>

          <div class="form-check">
            <input type="checkbox" id="isPublic" name="isPublic" class="checkbox-input" />
            <label for="isPublic" class="check-label">Make this playlist public on your profile</label>
          </div>

          <div class="modal-actions">
            <Button
              type="button"
              variant="secondary"
              on:click={() => (isCreateModalOpen = false)}
            >
              Cancel
            </Button>
            <Button
              type="submit"
              variant="primary"
              loading={isSubmitting}
            >
              Create Playlist
            </Button>
          </div>
        </form>
      </div>
    </div>
  {/if}

  {#if data.playlists && data.playlists.length > 0}
    <div class="playlists-grid">
      {#each data.playlists as pl}
        <article class="playlist-card">
          <div class="playlist-icon-box">
            <svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <polygon points="12 2 15.09 8.26 22 9.27 17 14.14 18.18 21.02 12 17.77 5.82 21.02 7 14.14 2 9.27 8.91 8.26 12 2"/>
            </svg>
          </div>
          <div class="playlist-info">
            <h2 class="playlist-name">
              <a href="/playlists/{pl.id}">{pl.title}</a>
            </h2>
            {#if pl.description}
              <p class="playlist-desc">{pl.description}</p>
            {/if}
            <span class="items-count">{pl.items?.length || 0} tracks</span>
          </div>
        </article>
      {/each}
    </div>
  {:else}
    <EmptyState
      title="No Playlists Created"
      description="You haven't created any playlists yet. Start organizing your favorite tracks and episodes."
    />
  {/if}
</div>

<style>
  .playlists-page {
    padding-top: 2rem;
    padding-bottom: 5rem;
  }

  .header-row {
    display: flex;
    justify-content: space-between;
    align-items: flex-end;
    flex-wrap: wrap;
    gap: 1rem;
  }

  .create-btn {
    padding: 0.6rem 1.4rem;
    border-radius: var(--radius-md);
    background: var(--accent);
    color: #FFFFFF;
    font-weight: 700;
    font-size: 0.875rem;
    transition: transform 0.15s ease;
  }

  .create-btn:hover {
    transform: scale(1.02);
  }

  .playlists-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(280px, 1fr));
    gap: 1.5rem;
  }

  .playlist-card {
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-xl);
    padding: 1.5rem;
    display: flex;
    gap: 1.25rem;
    align-items: flex-start;
    transition: all 0.2s ease;
  }

  .playlist-card:hover {
    transform: translateY(-2px);
    border-color: var(--border-focus);
  }

  .playlist-icon-box {
    width: 56px;
    height: 56px;
    border-radius: var(--radius-lg);
    background: var(--bg-secondary);
    display: flex;
    align-items: center;
    justify-content: center;
    color: var(--accent);
    flex-shrink: 0;
  }

  .playlist-info {
    display: flex;
    flex-direction: column;
    gap: 0.35rem;
  }

  .playlist-name {
    font-size: 1.125rem;
    font-weight: 700;
    color: var(--text-primary);
  }

  .playlist-name a:hover {
    color: var(--accent);
  }

  .playlist-desc {
    font-size: 0.8125rem;
    color: var(--text-secondary);
    display: -webkit-box;
    -webkit-line-clamp: 2;
    line-clamp: 2;
    -webkit-box-orient: vertical;
    overflow: hidden;
  }

  .items-count {
    font-size: 0.75rem;
    color: var(--text-muted);
    font-weight: 600;
  }

  /* Modal */
  .modal-backdrop {
    position: fixed;
    top: 0;
    left: 0;
    right: 0;
    bottom: 0;
    background: rgba(0, 0, 0, 0.6);
    backdrop-filter: blur(4px);
    display: flex;
    align-items: center;
    justify-content: center;
    z-index: 200;
    padding: 1rem;
  }

  .modal-card {
    width: 100%;
    max-width: 480px;
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-xl);
    padding: 2rem;
    box-shadow: var(--shadow-xl);
  }

  .modal-header {
    display: flex;
    justify-content: space-between;
    align-items: center;
    margin-bottom: 1.5rem;
  }

  .modal-title {
    font-size: 1.35rem;
    font-weight: 800;
    color: var(--text-primary);
  }

  .close-btn {
    font-size: 1.5rem;
    color: var(--text-muted);
  }

  .modal-form {
    display: flex;
    flex-direction: column;
    gap: 1.25rem;
  }

  .form-group {
    display: flex;
    flex-direction: column;
    gap: 0.4rem;
  }

  .form-label {
    font-size: 0.875rem;
    font-weight: 600;
    color: var(--text-primary);
  }

  .form-input {
    width: 100%;
    padding: 0.65rem 0.85rem;
    border-radius: var(--radius-md);
    border: 1px solid var(--border-color);
    background: var(--bg-secondary);
    color: var(--text-primary);
    font-size: 0.9375rem;
  }

  .form-check {
    display: flex;
    align-items: center;
    gap: 0.5rem;
  }

  .check-label {
    font-size: 0.875rem;
    color: var(--text-secondary);
  }

  .modal-actions {
    display: flex;
    justify-content: flex-end;
    gap: 0.75rem;
    margin-top: 1rem;
  }

  .alert-error {
    background: var(--danger-subtle);
    border: 1px solid var(--danger);
    color: var(--danger);
    padding: 0.75rem 1rem;
    border-radius: var(--radius-md);
    font-size: 0.875rem;
    margin-bottom: 1rem;
  }
</style>
