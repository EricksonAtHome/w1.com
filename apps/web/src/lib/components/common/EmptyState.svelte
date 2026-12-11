<script lang="ts">
  export let title: string = 'No content found';
  export let message: string = 'There is currently nothing to display here.';
  export let description: string | undefined = undefined;
  export let actionLabel: string | undefined = undefined;
  export let actionHref: string | undefined = undefined;

  $: displayMessage = description || message;
</script>

<div class="empty-state">
  <div class="icon-circle" aria-hidden="true">
    <slot name="icon">
      <svg width="32" height="32" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
        <circle cx="12" cy="12" r="10" />
        <line x1="8" y1="12" x2="16" y2="12" />
      </svg>
    </slot>
  </div>
  <h3 class="title">{title}</h3>
  <p class="message">{displayMessage}</p>

  {#if actionLabel && actionHref}
    <a href={actionHref} class="action-btn">{actionLabel}</a>
  {:else}
    <slot name="action" />
  {/if}
</div>

<style>
  .empty-state {
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    padding: 3.5rem 1.5rem;
    text-align: center;
    background: #ffffff;
    border: 1px solid var(--ad-line);
    border-radius: 12px;
    margin: 1.5rem 0;
  }

  .icon-circle {
    width: 64px;
    height: 64px;
    border-radius: 50%;
    background: var(--ad-icon-bg);
    color: var(--ad-palm);
    display: flex;
    align-items: center;
    justify-content: center;
    margin-bottom: 1rem;
  }

  .title {
    font-size: 1.125rem;
    font-weight: 600;
    color: var(--text-primary);
    margin-bottom: 0.5rem;
  }

  .message {
    font-size: 0.875rem;
    color: var(--text-secondary);
    max-width: 420px;
    line-height: 1.5;
    margin-bottom: 1.25rem;
  }

  .action-btn {
    display: inline-flex;
    align-items: center;
    padding: 0.5rem 1.25rem;
    font-size: 0.875rem;
    font-weight: 600;
    min-height: 3rem;
    justify-content: center;
    background: var(--accent);
    color: #FFFFFF;
    border-radius: var(--radius-md);
    transition: background 0.15s ease;
  }

  .action-btn:hover {
    background: var(--accent-hover);
  }
</style>
