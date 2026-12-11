<script lang="ts">
  import { link } from '$lib/i18n';
  import type { SiteEntry } from '@arabicdiraco/sdk';
  import Icon from './Icon.svelte';
  import { entryIcon } from '$lib/content';

  /** Detail hero: a white framed box in the grey title band, media on the left. */
  export let entry: SiteEntry;
  export let backHref: string;
  export let backLabel: string;
  export let meta = '';
</script>

<section class="ad-band">
  <div class="ad-band-inner frame-inner">
    <a href={$link(backHref)} class="ad-back">{backLabel}</a>
    <div class="ad-frame">
      <div class="ad-frame-media">
        {#if entry.imageUrl}
          <img src={entry.imageUrl} alt="" />
        {:else}
          <Icon name={entryIcon(entry)} />
        {/if}
      </div>
      <div class="ad-frame-body">
        {#if entry.kicker}<p class="ad-kicker">{entry.kicker}</p>{/if}
        <h1 class="ad-title">{entry.title}</h1>
        {#if meta}<p class="ad-meta frame-meta">{meta}</p>{/if}
        {#if entry.summary}<p class="ad-subtitle">{entry.summary}</p>{/if}
        {#if $$slots.actions}
          <div class="ad-frame-actions"><slot name="actions" /></div>
        {/if}
      </div>
    </div>
  </div>
</section>

<style>
  .frame-inner {
    max-width: 52rem;
  }

  .frame-meta {
    margin-top: 0.375rem;
  }
</style>
