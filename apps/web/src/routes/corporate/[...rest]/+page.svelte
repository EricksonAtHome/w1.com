<script lang="ts">
  import CorporatePage from '$components/corporate/CorporatePage.svelte';
  import type { PageData } from './$types';

  export let data: PageData;
</script>

<CorporatePage page={data.page} site={data.site} collections={data.collections} />
