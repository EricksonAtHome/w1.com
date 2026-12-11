<script lang="ts">
  import type { SiteBlock } from '@arabicdiraco/sdk';
  import { isExternal, safeHref } from '$lib/text';
  import BlockHead from './BlockHead.svelte';

  /**
   * Plans with their price as the editor typed it (the page never calculates amounts). When a plan has a yearly
   * price, visitors can switch between the monthly and the yearly price.
   */
  let { block }: { block: SiteBlock } = $props();
  const plans = $derived((block.items ?? []).filter((i) => i.title));
  const hasYearly = $derived(plans.some((p) => p.valueAlt));
  let yearly = $state(false);
</script>

<section class="section p-wrap">
  <BlockHead {block} />
  {#if hasYearly}
    <div class="switch" role="group" aria-label={`${block.monthlyLabel || 'Monthly'} / ${block.yearlyLabel || 'Yearly'}`}>
      <button type="button" aria-pressed={!yearly} onclick={() => (yearly = false)}>{block.monthlyLabel || 'Monthly'}</button>
      <button type="button" aria-pressed={yearly} onclick={() => (yearly = true)}>
        {block.yearlyLabel || 'Yearly'}{#if block.yearlyNote}<span class="save">{block.yearlyNote}</span>{/if}
      </button>
    </div>
  {/if}

  <div class="row">
    {#each plans as plan}
      {@const price = yearly ? plan.valueAlt || plan.value : plan.value}
      {@const href = safeHref(plan.href)}
      <!-- Under a yearly price, the monthly note ("per month") would be wrong, so only the yearly note is shown. -->
      {@const note = yearly && plan.valueAlt ? plan.noteAlt : plan.note}
      <article class="plan" class:featured={plan.featured}>
        <div class="top">
          <h3>{plan.title}</h3>
          {#if plan.text}<p class="desc">{plan.text}</p>{/if}
        </div>
        <div class="amount">
          {#if price}<p class="price" aria-live="polite">{price}</p>{/if}
          {#if note}<p class="note">{note}</p>{/if}
        </div>
        <div class="action">
          {#if plan.buttonLabel && href}
            <a class="p-btn" {href} target={isExternal(href) ? '_blank' : undefined} rel={isExternal(href) ? 'noopener noreferrer' : undefined}>{plan.buttonLabel}</a>
          {/if}
        </div>
        <div class="includes">
          {#if plan.list?.some((l) => l.trim())}
            <ul>
              {#each plan.list.filter((l) => l.trim()) as line}
                <li>
                  <svg viewBox="0 0 24 24" width="16" height="16" aria-hidden="true"><path d="M5 12.5l4.2 4.2L19 7" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" /></svg>
                  {line}
                </li>
              {/each}
            </ul>
          {/if}
        </div>
      </article>
    {/each}
  </div>
</section>

<style>
  .section {
    padding-top: clamp(3rem, 7vw, 5rem);
  }
  .switch {
    display: flex;
    width: max-content;
    max-width: 100%;
    margin: -0.75rem auto clamp(1.5rem, 4vw, 2.25rem);
    padding: 0.25rem;
    border-radius: 999px;
    background: var(--p-fill);
  }
  .switch button {
    display: inline-flex;
    align-items: center;
    gap: 0.5rem;
    min-height: 2.5rem;
    padding: 0 1.125rem;
    border: 0;
    border-radius: 999px;
    background: transparent;
    color: var(--p-muted);
    font: 600 0.875rem var(--p-heading-font);
    cursor: pointer;
  }
  .switch button[aria-pressed='true'] {
    background: var(--p-ink);
    color: #fff;
  }
  .save {
    padding: 0.125rem 0.5rem;
    border-radius: 999px;
    background: rgba(77, 116, 164, 0.14);
    color: var(--p-accent);
    font-size: 0.75rem;
  }
  [aria-pressed='true'] .save {
    background: rgba(255, 255, 255, 0.18);
    color: #fff;
  }
  /* Each plan spans four shared rows (name, price, button, list), so prices and buttons line up across plans. */
  .row {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 16rem), 1fr));
    gap: 1rem;
  }
  .plan {
    display: grid;
    grid-row: span 4;
    grid-template-rows: subgrid;
    row-gap: 0;
    align-content: start;
    padding: 1.5rem;
    border-radius: var(--p-radius-lg);
    background: var(--p-fill);
    min-width: 0;
  }
  .plan.featured {
    background: var(--p-ink);
    color: #fff;
  }
  .plan.featured h3,
  .plan.featured .price {
    color: #fff;
  }
  .desc {
    color: var(--p-muted);
    font-size: 0.9375rem;
    margin-bottom: 0.75rem;
  }
  .featured .desc,
  .featured .note {
    color: rgba(255, 255, 255, 0.7);
  }
  .price {
    font-family: var(--p-heading-font);
    font-weight: 800;
    font-size: clamp(2rem, 4vw, 2.5rem);
    letter-spacing: -0.02em;
    color: var(--p-ink);
    line-height: 1.1;
    margin: 0.25rem 0 0.25rem;
  }
  .note {
    color: var(--p-muted);
    font-size: 0.875rem;
  }
  .action .p-btn {
    width: 100%;
    margin: 1rem 0 1.25rem;
    background: #fff;
    color: var(--p-ink);
  }
  .action .p-btn:hover {
    background: #ebebee;
  }
  .plan.featured .p-btn:hover {
    background: #ebebee;
  }
  ul {
    list-style: none;
    margin: 0;
    padding: 1rem 0 0;
    border-top: 1px solid var(--p-card-line);
    display: flex;
    flex-direction: column;
    gap: 0.5rem;
    font-size: 0.9375rem;
  }
  .featured ul {
    border-top-color: rgba(255, 255, 255, 0.16);
  }
  li {
    display: flex;
    gap: 0.5rem;
    align-items: flex-start;
  }
  li svg {
    flex: none;
    margin-top: 0.25rem;
    color: var(--p-accent);
  }
  .featured li svg {
    color: #fff;
  }
  @media (max-width: 760px) {
    .row {
      grid-template-columns: none;
      grid-template-rows: repeat(4, auto);
      grid-auto-flow: column;
      grid-auto-columns: 84%;
      gap: 0.75rem;
      overflow-x: auto;
      scroll-snap-type: x mandatory;
      margin: 0 calc(-1 * var(--p-gutter));
      padding: 0 var(--p-gutter);
      scroll-padding-inline: var(--p-gutter);
      scrollbar-width: none;
    }
    .row::-webkit-scrollbar {
      display: none;
    }
    .plan {
      scroll-snap-align: start;
    }
  }
</style>
