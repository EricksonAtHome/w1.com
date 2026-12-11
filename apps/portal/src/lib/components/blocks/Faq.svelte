<script lang="ts">
  import type { SiteBlock } from '@arabicdiraco/sdk';
  import Prose from '../Prose.svelte';
  import { isExternal, safeHref } from '$lib/text';
  import BlockHead from './BlockHead.svelte';

  /** Questions that open to show their answer (the first is open), and a line with a button for other questions. */
  let { block }: { block: SiteBlock } = $props();
  const items = $derived((block.items ?? []).filter((i) => i.title));
  const button = $derived(block.buttonLabel ? safeHref(block.buttonHref) : undefined);
</script>

<section class="section p-wrap">
  <BlockHead {block} />
  <div class="list">
    {#each items as item, i}
      <details open={i === 0}>
        <summary>
          <span>{item.title}</span>
          <svg viewBox="0 0 24 24" width="18" height="18" aria-hidden="true"><path d="M12 5v14M5 12h14" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" /></svg>
        </summary>
        {#if item.text}<div class="answer"><Prose text={item.text} /></div>{/if}
      </details>
    {/each}
    {#if block.body || button}
      <div class="ask">
        {#if block.body}<p>{block.body}</p>{/if}
        {#if button}<a class="p-btn" href={button} target={isExternal(button) ? '_blank' : undefined} rel={isExternal(button) ? 'noopener noreferrer' : undefined}>{block.buttonLabel}</a>{/if}
      </div>
    {/if}
  </div>
</section>

<style>
  .section {
    padding-top: clamp(3rem, 7vw, 5rem);
  }
  .list {
    max-width: 46rem;
    margin: 0 auto;
    display: flex;
    flex-direction: column;
    gap: 0.625rem;
  }
  details {
    border-radius: var(--p-radius-lg);
    background: var(--p-fill);
  }
  summary {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 1rem;
    padding: 1.125rem 1.25rem;
    cursor: pointer;
    list-style: none;
    font: 600 1rem/1.35 var(--p-heading-font);
    color: var(--p-ink);
  }
  summary::-webkit-details-marker {
    display: none;
  }
  summary svg {
    flex: none;
    transition: transform 0.2s ease;
  }
  details[open] summary svg {
    transform: rotate(45deg);
  }
  .answer {
    padding: 0 1.25rem 1.125rem;
    color: var(--p-muted);
  }
  .answer :global(p:last-child) {
    margin-bottom: 0;
  }
  .ask {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 1rem;
    flex-wrap: wrap;
    margin-top: 0.5rem;
    padding: 0.625rem 0.625rem 0.625rem 1.25rem;
    border-radius: 999px;
    border: 1px solid var(--p-card-line);
  }
  .ask p {
    margin: 0;
    font-weight: 600;
    color: var(--p-ink);
  }
  @media (max-width: 520px) {
    .ask {
      border-radius: var(--p-radius-lg);
      padding: 1rem;
    }
    .ask .p-btn {
      width: 100%;
    }
  }
</style>
