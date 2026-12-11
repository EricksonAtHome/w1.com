<script lang="ts">
  import ErrorState from '$components/common/ErrorState.svelte';
  import SeoHead from '$components/common/SeoHead.svelte';

  export let data;
</script>

<SeoHead title="Sign-in | Arabic Diraco" description="Sign-in could not be completed." noIndex={true} />

<div class="auth-error container">
  <ErrorState statusCode={data.status} title={data.title} message={data.message} />
</div>

<style>
  .auth-error {
    padding: 4rem 1rem;
    display: flex;
    justify-content: center;
  }
</style>
