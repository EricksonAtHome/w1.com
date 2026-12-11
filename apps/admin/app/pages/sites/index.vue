<script setup lang="ts">
import type { Site } from '@arabicdiraco/sdk';

const client = useArabicDiracoClient();
const sites = ref<Site[]>([]);
const loading = ref(true);
const error = ref('');

onMounted(async () => {
  try {
    sites.value = await client.getSitesAdmin();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
});
</script>

<template>
  <div class="site-page">
    <div class="site-header">
      <div>
        <h1 class="site-title">Websites</h1>
        <p class="site-desc">Websites whose content is managed in this CMS.</p>
      </div>
    </div>
    <p v-if="error" class="site-error">{{ error }}</p>
    <p v-else-if="loading" class="site-muted">Loading…</p>
    <p v-else-if="!sites.length" class="site-muted">No websites yet. The DIRACO website is created automatically when the API starts.</p>
    <div class="site-grid">
      <NuxtLink v-for="site in sites" :key="site.id" :to="`/sites/${site.key}`" class="site-tile">
        <strong>{{ site.name }}</strong>
        <span>{{ site.tagline || site.key }}</span>
      </NuxtLink>
    </div>
  </div>
</template>
