<script lang="ts">
  import Blocks from '$lib/components/Blocks.svelte';
  import PageBand from '$lib/components/PageBand.svelte';
  import Seo from '$lib/components/Seo.svelte';
  import type { PageData } from './$types';

  export let data: PageData;

  $: page = data.page;
</script>

<Seo site={data.site} title={page.seoTitle || page.title} description={page.seoDescription || page.summary} image={page.ogImageUrl} />

<PageBand title={page.title} kicker={page.kicker} subtitle={page.summary} backHref={page.backHref} backLabel={page.backLabel} />

<div class="ad-main">
  {#if page.heroImageUrl}
    <img class="page-image" src={page.heroImageUrl} alt="" />
  {/if}
  <Blocks site={data.site} sections={page.sections} collections={data.collections} />
</div>

<style>
  .page-image {
    width: 100%;
    max-height: 26rem;
    object-fit: cover;
    border-radius: 12px;
    margin-top: 2rem;
  }
</style>
