<script lang="ts">
  import Blocks from '$lib/components/Blocks.svelte';

  let { data } = $props();
</script>

{#if data.home}
  <Blocks page={data.home.page} site={data.site} collections={data.home.collections} />
{:else}
  <!-- No website content yet: the product's own name and description, from the registry. -->
  <header class="intro">
    <div class="p-wrap">
      <h1>{data.product.name}</h1>
      {#if data.product.description}<p class="lead">{data.product.description}</p>{/if}
    </div>
  </header>
{/if}

<style>
  .intro {
    background: var(--p-band);
    padding: clamp(3rem, 8vw, 5.5rem) 0;
  }
  .lead {
    font-size: clamp(1.0625rem, 2vw, 1.25rem);
    color: var(--p-muted);
    max-width: 52ch;
    margin: 0;
  }
</style>
