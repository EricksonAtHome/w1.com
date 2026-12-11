<script lang="ts">
  export let variant: 'primary' | 'secondary' | 'outline' | 'ghost' | 'danger' = 'primary';
  export let size: 'sm' | 'md' | 'lg' = 'md';
  export let type: 'button' | 'submit' | 'reset' = 'button';
  export let disabled: boolean = false;
  export let loading: boolean = false;
  export let href: string | undefined = undefined;
  export let ariaLabel: string | undefined = undefined;
  export let fullWidth: boolean = false;
</script>

{#if href}
  <a
    {href}
    class="btn btn-{variant} btn-{size} {fullWidth ? 'btn-full' : ''} {$$props.class || ''}"
    aria-label={ariaLabel}
    on:click
  >
    <slot />
  </a>
{:else}
  <button
    {type}
    {disabled}
    class="btn btn-{variant} btn-{size} {fullWidth ? 'btn-full' : ''} {$$props.class || ''}"
    aria-label={ariaLabel}
    aria-busy={loading}
    on:click
  >
    {#if loading}
      <span class="spinner" aria-hidden="true"></span>
    {/if}
    <slot />
  </button>
{/if}

<style>
  .btn {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    gap: 0.5rem;
    font-family: var(--ad-heading-font);
    font-weight: 600;
    border-radius: var(--radius-md);
    transition: all 0.15s ease;
    white-space: nowrap;
    user-select: none;
    text-decoration: none;
  }

  .btn:disabled {
    opacity: 0.5;
    cursor: not-allowed;
  }

  /* Sizes */
  .btn-sm {
    padding: 0.35rem 0.75rem;
    font-size: 0.8125rem;
  }

  .btn-md {
    padding: 0.5rem 1rem;
    font-size: 0.875rem;
  }

  .btn-lg {
    min-height: 3rem;
    padding: 0.75rem 1.5rem;
    font-size: 1rem;
    border-radius: var(--radius-md);
  }

  .btn-full {
    width: 100%;
  }

  /* Variants */
  .btn-primary {
    background-color: var(--accent);
    color: #FFFFFF;
  }

  .btn-primary:hover:not(:disabled) {
    background-color: var(--accent-hover);
  }

  .btn-secondary {
    background-color: #ffffff;
    color: var(--ad-navy);
    border: 1px solid var(--ad-input-line);
  }

  .btn-secondary:hover:not(:disabled) {
    background-color: var(--ad-band);
  }

  .btn-outline {
    background-color: transparent;
    color: var(--text-primary);
    border: 1px solid var(--ad-input-line);
  }

  .btn-outline:hover:not(:disabled) {
    background-color: var(--bg-tertiary);
    border-color: var(--text-muted);
  }

  .btn-ghost {
    background-color: transparent;
    color: var(--text-primary);
  }

  .btn-ghost:hover:not(:disabled) {
    background-color: var(--bg-tertiary);
  }

  .btn-danger {
    background-color: var(--danger);
    color: #FFFFFF;
  }

  .btn-danger:hover:not(:disabled) {
    opacity: 0.9;
  }

  .spinner {
    width: 14px;
    height: 14px;
    border: 2px solid rgba(255, 255, 255, 0.3);
    border-top-color: #FFFFFF;
    border-radius: 50%;
    animation: spin 0.6s linear infinite;
  }

  @keyframes spin {
    to { transform: rotate(360deg); }
  }
</style>
