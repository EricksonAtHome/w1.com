<script lang="ts">
  import { parseText } from '$lib/content';

  export let text: string | null | undefined;

  $: parts = parseText(text);
</script>

{#if parts.length}
  <div class="ad-prose">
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
