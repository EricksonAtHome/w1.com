<script lang="ts">
  import { link, t } from '$lib/i18n';
  import { page } from '$app/stores';
  import PageBand from '$lib/components/PageBand.svelte';
</script>

<svelte:head>
  <title>{$page.status === 404 ? $t('notFound') : $t('somethingWrong')} | {$page.data.site?.name ?? 'DIRACO'}</title>
</svelte:head>

<PageBand
  kicker={`Error ${$page.status}`}
  title={$page.status === 404 ? $t('notFound') : $t('somethingWrong')}
  subtitle={$page.status === 404 ? $t('notFoundText') : $page.error?.message}
/>
<div class="ad-main">
  <div class="ad-actions">
    <a class="ad-btn" href={$link('/')}>{$t('goHome')}</a>
  </div>
</div>
