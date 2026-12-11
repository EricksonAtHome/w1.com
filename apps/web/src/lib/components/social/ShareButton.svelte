<script lang="ts">
  export let title: string;
  export let url: string = typeof window !== 'undefined' ? window.location.href : '';

  let copied = false;

  async function handleShare() {
    if (typeof navigator !== 'undefined' && navigator.share) {
      try {
        await navigator.share({
          title,
          url: url || window.location.href
        });
        return;
      } catch {
        // Fallback to clipboard
      }
    }

    if (typeof navigator !== 'undefined' && navigator.clipboard) {
      await navigator.clipboard.writeText(url || window.location.href);
      copied = true;
      setTimeout(() => (copied = false), 2000);
    }
  }
</script>

<button
  type="button"
  class="share-btn"
  on:click={handleShare}
  aria-label="Share content"
>
  <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
    <circle cx="18" cy="5" r="3" />
    <circle cx="6" cy="12" r="3" />
    <circle cx="18" cy="19" r="3" />
    <line x1="8.59" y1="13.51" x2="15.42" y2="17.49" />
    <line x1="15.41" y1="6.51" x2="8.59" y2="10.49" />
  </svg>
  <span>{copied ? 'Link Copied!' : 'Share'}</span>
</button>

<style>
  .share-btn {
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

  .share-btn:hover {
    color: var(--text-primary);
    background: var(--bg-tertiary);
  }
</style>
