<script lang="ts">
  import { getBrowserClient } from '$lib/api';

  export let creatorId: string;
  export let isFollowing: boolean = false;
  export let followerCount: number = 0;

  let isLoading = false;

  async function handleToggleFollow() {
    if (isLoading) return;
    isLoading = true;

    // Optimistic toggle
    isFollowing = !isFollowing;
    followerCount = isFollowing ? followerCount + 1 : Math.max(0, followerCount - 1);

    try {
      const client = getBrowserClient();
      if (isFollowing) {
        const res = await client.followCreator(creatorId);
        isFollowing = res.isFollowing;
        followerCount = res.followerCount;
      } else {
        const res = await client.unfollowCreator(creatorId);
        isFollowing = res.isFollowing;
        followerCount = res.followerCount;
      }
    } catch {
      // Revert on error
      isFollowing = !isFollowing;
      followerCount = isFollowing ? followerCount + 1 : Math.max(0, followerCount - 1);
    } finally {
      isLoading = false;
    }
  }
</script>

<button
  type="button"
  class="follow-btn"
  class:following={isFollowing}
  on:click={handleToggleFollow}
  disabled={isLoading}
  aria-label={isFollowing ? 'Unfollow creator' : 'Follow creator'}
  aria-pressed={isFollowing}
>
  {#if isFollowing}
    <span>Following</span>
  {:else}
    <span>+ Follow</span>
  {/if}
</button>

<style>
  .follow-btn {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    padding: 0.45rem 1.15rem;
    font-size: 0.875rem;
    font-weight: 600;
    border-radius: 12px;
    border: 0;
    background: var(--ad-ink);
    color: #ffffff;
    font-family: var(--ad-heading-font);
    transition: all 0.15s ease;
  }

  .follow-btn:hover {
    background: #2a2e35;
  }

  .follow-btn.following {
    background: var(--ad-fill);
    color: var(--ad-ink);
  }

  .follow-btn.following:hover {
    color: var(--danger);
    background: var(--danger-subtle);
    border-color: transparent;
  }
</style>
