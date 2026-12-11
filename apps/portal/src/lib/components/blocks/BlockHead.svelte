<script lang="ts">
  import type { SiteBlock } from '@arabicdiraco/sdk';

  /** Centred heading and intro sentence of a landing-page section. */
  let { block, dark = false }: { block: SiteBlock; dark?: boolean } = $props();
</script>

{#if block.heading || block.intro}
  <div class="head" class:dark>
    {#if block.heading}<h2>{block.heading}</h2>{/if}
    {#if block.intro}<p>{block.intro}</p>{/if}
  </div>
{/if}

<style>
  .head {
    text-align: center;
    max-width: 40rem;
    margin: 0 auto clamp(1.75rem, 4vw, 2.75rem);
  }
  h2 {
    font-size: clamp(1.625rem, 3.6vw, 2.5rem);
    letter-spacing: -0.02em;
    margin-bottom: 0.625rem;
  }
  p {
    color: var(--p-muted);
    margin: 0;
  }
  .dark h2 {
    color: #fff;
  }
  .dark p {
    color: rgba(255, 255, 255, 0.68);
  }
</style>
