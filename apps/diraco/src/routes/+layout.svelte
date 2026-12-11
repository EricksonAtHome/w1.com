<script lang="ts">
  import { t } from '$lib/i18n';
  import '../app.css';
  import Header from '$lib/components/Header.svelte';
  import Footer from '$lib/components/Footer.svelte';
  import type { LayoutData } from './$types';

  export let data: LayoutData;
</script>

<a href="#main" class="skip-link">{$t('skipToContent')}</a>
<Header site={data.site} user={data.user} lang={data.lang} />
<main id="main" tabindex="-1">
  <slot />
</main>
<Footer site={data.site} />

<style>
  main {
    flex: 1;
    display: block;
    outline: none;
  }
</style>
