<script lang="ts">
  import Blocks from '$lib/components/Blocks.svelte';

  let { data } = $props();
</script>

<Blocks page={data.page} site={data.site} collections={data.collections} />
