<script lang="ts">
  export let kicker = '';
  export let title: string;
  export let href = '';
  export let headingId = '';
</script>

<header class="content-head">
  {#if kicker}
    <p class="content-kicker">{kicker}</p>
  {/if}
  <div class="content-head-row">
    <h2 class="content-title" id={headingId || undefined}>{title}</h2>
    {#if href}
      <a class="content-view-all" {href}>View all <span aria-hidden="true">→</span></a>
    {/if}
  </div>
</header>

<style>
  .content-head {
    margin-bottom: 1.35rem;
  }

  .content-kicker {
    margin: 0 0 0.375rem;
    font-size: 0.75rem;
    font-weight: 600;
    letter-spacing: 0.04em;
    text-transform: uppercase;
    color: var(--ad-muted);
  }

  .content-head-row {
    display: flex;
    align-items: baseline;
    justify-content: space-between;
    gap: 1rem;
  }

  .content-title {
    margin: 0;
    flex: 1;
    font-family: var(--ad-heading-font);
    font-size: 1.375rem;
    font-weight: 600;
    line-height: 1.3;
    color: var(--ad-navy);
  }

  .content-view-all {
    flex-shrink: 0;
    font-size: 0.875rem;
    font-weight: 600;
    color: var(--ad-palm);
    white-space: nowrap;
  }

  .content-view-all:hover {
    text-decoration: underline;
  }
</style>
