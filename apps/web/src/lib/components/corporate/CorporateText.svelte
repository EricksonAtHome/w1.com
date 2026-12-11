<script lang="ts">
  import { parseText } from '$lib/corporate/content';

  export let text: string | null | undefined;

  $: parts = parseText(text);
</script>

{#if parts.length}
  <div class="co-prose">
    {#each parts as part}
      {#if part.kind === 'p'}
        <p>{part.text}</p>
      {:else if part.kind === 'h'}
        <h3>{part.text}</h3>
      {:else}
        <ul>
          {#each part.items as item}<li>{item}</li>{/each}
        </ul>
      {/if}
    {/each}
  </div>
{/if}

<style>
  .co-prose {
    max-width: 44rem;
    font-size: 1.0625rem;
    line-height: 1.7;
    color: var(--ad-text);
  }

  .co-prose p {
    margin: 0 0 1rem;
  }

  .co-prose h3 {
    margin: 1.5rem 0 0.5rem;
    font-family: var(--ad-heading-font);
    font-size: 1.0625rem;
    font-weight: 700;
    letter-spacing: -0.015em;
    color: var(--ad-ink);
  }

  .co-prose ul {
    margin: 0 0 1rem;
    padding-left: 1.25rem;
  }

  .co-prose li {
    margin-bottom: 0.375rem;
  }

  .co-prose > :last-child {
    margin-bottom: 0;
  }
</style>
