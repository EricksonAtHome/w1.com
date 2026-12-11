<script lang="ts">
  import { page } from '$app/state';
</script>

<section class="err">
  <div class="p-wrap">
    <p class="code p-muted">{page.status}</p>
    <h1>{page.status === 404 ? 'Page not found' : 'Something went wrong'}</h1>
    <p class="p-muted">
      {page.status === 404 ? 'This page doesn’t exist or has moved.' : 'Please try again in a moment.'}
    </p>
    <a class="p-btn" href="/">Back to home</a>
  </div>
</section>

<style>
  .err {
    padding: clamp(3rem, 10vw, 6rem) 0;
  }
  .code {
    font-weight: 600;
    margin-bottom: 0.25rem;
  }
</style>
