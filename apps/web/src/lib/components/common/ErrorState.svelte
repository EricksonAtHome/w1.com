<script lang="ts">
  export let statusCode: number = 500;
  export let title: string = 'Something went wrong';
  export let message: string = 'We were unable to load the requested content. Please try again.';
  export let requestId: string | undefined = undefined;
  export let onRetry: (() => void) | undefined = undefined;
</script>

<div class="error-card" role="alert">
  <div class="status-badge">HTTP {statusCode}</div>
  <h2 class="title">{title}</h2>
  <p class="message">{message}</p>

  {#if requestId}
    <div class="request-id">
      <span>Reference ID:</span> <code>{requestId}</code>
    </div>
  {/if}

  <div class="actions">
    {#if onRetry}
      <button class="retry-btn" on:click={onRetry}>Try Again</button>
    {/if}
    <a href="/" class="home-btn">Return to Home</a>
  </div>
</div>

<style>
  .error-card {
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    text-align: center;
    padding: 3rem 1.5rem;
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-lg);
    box-shadow: var(--shadow-sm);
    max-width: 540px;
    margin: 2rem auto;
  }

  .status-badge {
    display: inline-block;
    padding: 0.25rem 0.75rem;
    border-radius: var(--radius-md);
    background: var(--danger-subtle);
    color: var(--danger);
    font-size: 0.8125rem;
    font-weight: 700;
    margin-bottom: 1rem;
  }

  .title {
    font-size: 1.25rem;
    font-weight: 700;
    color: var(--text-primary);
    margin-bottom: 0.5rem;
  }

  .message {
    font-size: 0.9375rem;
    color: var(--text-secondary);
    line-height: 1.5;
    margin-bottom: 1.25rem;
  }

  .request-id {
    font-size: 0.75rem;
    color: var(--text-muted);
    background: var(--bg-secondary);
    padding: 0.35rem 0.75rem;
    border-radius: var(--radius-sm);
    margin-bottom: 1.5rem;
  }

  .request-id code {
    font-family: var(--font-mono);
    color: var(--text-primary);
  }

  .actions {
    display: flex;
    gap: 0.75rem;
    flex-wrap: wrap;
    justify-content: center;
  }

  .retry-btn {
    padding: 0.5rem 1.25rem;
    font-size: 0.875rem;
    font-weight: 600;
    background: var(--accent);
    color: #FFFFFF;
    border-radius: var(--radius-md);
    transition: background 0.15s ease;
  }

  .retry-btn:hover {
    background: var(--accent-hover);
  }

  .home-btn {
    padding: 0.5rem 1.25rem;
    font-size: 0.875rem;
    font-weight: 600;
    background: var(--bg-tertiary);
    color: var(--text-primary);
    border-radius: var(--radius-md);
    transition: background 0.15s ease;
  }

  .home-btn:hover {
    background: var(--border-color);
  }
</style>
