<script lang="ts">
  import { parseText } from '$lib/text';

  let { text }: { text: string | null | undefined } = $props();
  const parts = $derived(parseText(text));
</script>

{#if parts.length}
  <div class="prose">
    {#each parts as part}
      {#if part.kind === 'ul'}
        <ul>
          {#each part.items as item}<li>{item}</li>{/each}
        </ul>
      {:else if part.kind === 'h'}
        <h3>{part.text}</h3>
      {:else}
        <p>{part.text}</p>
      {/if}
    {/each}
  </div>
{/if}

<style>
  .prose {
    max-width: 68ch;
  }
  .prose :global(p:last-child),
  .prose :global(ul:last-child) {
    margin-bottom: 0;
  }
  ul {
    margin: 0 0 1rem;
    padding-inline-start: 1.25rem;
  }
  li + li {
    margin-top: 0.35rem;
  }
  h3 {
    margin-top: 1.25rem;
  }
</style>
