<script lang="ts">
  import { getBrowserClient } from '$lib/api';
  import type { ContentType } from '@arabicdiraco/sdk';

  export let contentId: string;
  export let contentType: ContentType = 'Article';
  export let count: number = 0;
  export let isLiked: boolean = false;

  let isLoading = false;

  async function handleToggleLike() {
    if (isLoading) return;
    isLoading = true;

    // Optimistic toggle
    isLiked = !isLiked;
    count = isLiked ? count + 1 : Math.max(0, count - 1);

    try {
      const client = getBrowserClient();
      const res = await client.toggleReaction({
        contentId,
        contentType,
        reactionType: 'Like'
      });
      isLiked = res.isLiked;
      count = res.newCount;
    } catch {
      // Revert on error
      isLiked = !isLiked;
      count = isLiked ? count + 1 : Math.max(0, count - 1);
    } finally {
      isLoading = false;
    }
  }
</script>

<button
  type="button"
  class="like-btn"
  class:liked={isLiked}
  on:click={handleToggleLike}
  disabled={isLoading}
  aria-label={isLiked ? 'Unlike' : 'Like'}
  aria-pressed={isLiked}
>
  <svg width="20" height="20" viewBox="0 0 24 24" fill={isLiked ? 'currentColor' : 'none'} stroke="currentColor" stroke-width="2">
    <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
  </svg>
  <span class="count">{count}</span>
</button>

<style>
  .like-btn {
    display: inline-flex;
    align-items: center;
    gap: 0.4rem;
    padding: 0.4rem 0.8rem;
    border-radius: var(--radius-md);
    background: var(--bg-secondary);
    color: var(--text-secondary);
    font-size: 0.875rem;
    font-weight: 600;
    transition: all 0.15s ease;
  }

  .like-btn:hover {
    color: var(--danger);
    background: var(--danger-subtle);
  }

  .like-btn.liked {
    color: var(--danger);
    background: var(--danger-subtle);
  }

  .count {
    font-variant-numeric: tabular-nums;
  }
</style>
