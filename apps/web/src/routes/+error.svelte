<script lang="ts">
  import { page } from '$app/stores';
  import ErrorState from '$components/common/ErrorState.svelte';
  import SeoHead from '$components/common/SeoHead.svelte';

  $: statusCode = $page.status;
  $: errorMessage = $page.error?.message || 'An unexpected error occurred';
  $: errorCode = ($page.error as any)?.code || `HTTP_${statusCode}`;
</script>

<SeoHead
  title="{statusCode} - Error | Arabic Diraco"
  description="An error occurred while loading this page on Arabic Diraco."
  noIndex={true}
/>

<div class="error-page-container container">
  <ErrorState
    statusCode={statusCode}
    title="{statusCode === 404 ? 'Page Not Found' : 'Something Went Wrong'}"
    message="{statusCode === 404 ? 'The page you requested could not be found or has moved.' : errorMessage}"
  />
</div>

<style>
  .error-page-container {
    padding: 4rem 1rem;
    display: flex;
    justify-content: center;
    align-items: center;
    min-height: 60vh;
  }
</style>
