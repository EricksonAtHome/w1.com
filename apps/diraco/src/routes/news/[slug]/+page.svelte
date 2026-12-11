<script lang="ts">
  import { lang, t } from '$lib/i18n';
  import DetailFrame from '$lib/components/DetailFrame.svelte';
  import RichText from '$lib/components/RichText.svelte';
  import Seo from '$lib/components/Seo.svelte';
  import { formatDate } from '$lib/content';
  import type { PageData } from './$types';

  export let data: PageData;

  $: entry = data.entry;
</script>

<Seo site={data.site} type="article" title={entry.seoTitle || entry.title} description={entry.seoDescription || entry.summary} image={entry.imageUrl} />

<DetailFrame {entry} backHref="/news" backLabel={$t('backToNews')} meta={formatDate(entry.publishedAtUtc, $lang)} />

<div class="ad-main ad-main--narrow">
  <article class="ad-section">
    <RichText text={entry.body} />
    {#if entry.fields.length}
      <dl class="ad-facts facts">
        {#each entry.fields as field}
          <dt>{field.label}</dt>
          <dd>{field.value}</dd>
        {/each}
      </dl>
    {/if}
  </article>
</div>

<style>
  .facts {
    margin-top: 1.75rem;
    padding-top: 1.25rem;
    border-top: 1px solid var(--ad-line);
  }
</style>
