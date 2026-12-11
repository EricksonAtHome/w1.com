<script lang="ts">
  import { link, t } from '$lib/i18n';
  import DetailFrame from '$lib/components/DetailFrame.svelte';
  import EntryList from '$lib/components/EntryList.svelte';
  import RichText from '$lib/components/RichText.svelte';
  import Seo from '$lib/components/Seo.svelte';
  import { reveal } from '$lib/reveal';
  import { isExternal } from '$lib/content';
  import type { PageData } from './$types';

  export let data: PageData;

  $: entry = data.entry;
</script>

<Seo site={data.site} title={entry.seoTitle || entry.title} description={entry.seoDescription || entry.summary} image={entry.imageUrl} />

<DetailFrame {entry} backHref="/group" backLabel={$t('backToGroup')}>
  <svelte:fragment slot="actions">
    {#if entry.link}
      <a class="ad-btn ad-btn--small" href={$link(entry.link)} rel={isExternal(entry.link) ? 'noopener' : undefined}>{$t('learnMoreAbout', { name: entry.title })}</a>
    {/if}
  </svelte:fragment>
</DetailFrame>

<div class="ad-main ad-main--narrow">
  {#if entry.body}
    <section class="ad-section" use:reveal>
      <h2 class="visually-hidden">{$t('overview')}</h2>
      <RichText text={entry.body} />
    </section>
  {/if}

  {#if entry.fields.length}
    <section class="ad-section" use:reveal>
      <div class="ad-section-head"><h2>{$t('keyInformation')}</h2></div>
      <dl class="ad-facts">
        {#each entry.fields as field}
          <dt>{field.label}</dt>
          <dd>{field.value}</dd>
        {/each}
      </dl>
    </section>
  {/if}

  {#if data.others.length}
    <section class="ad-section" use:reveal>
      <div class="ad-section-head">
        <h2>{$t('otherActivities')}</h2>
        <a class="ad-link" href={$link('/group')}>{$t('allActivities')}</a>
      </div>
      <EntryList entries={data.others} layout="cards" />
    </section>
  {/if}
</div>
