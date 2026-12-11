<script setup lang="ts">
import type { SiteEntry } from '@arabicdiraco/sdk';

const route = useRoute();
const key = computed(() => String(route.params.key));
const collection = computed(() => findSiteCollection(String(route.params.collection)));
const client = useArabicDiracoClient();

const entries = ref<SiteEntry[]>([]);
const loading = ref(true);
const error = ref('');

onMounted(async () => {
  try {
    entries.value = await client.getSiteEntriesAdmin(key.value, collection.value.key);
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
        <p class="site-crumbs"><NuxtLink to="/sites">Websites</NuxtLink> / <NuxtLink :to="`/sites/${key}`">{{ key }}</NuxtLink></p>
        <h1 class="site-title">{{ collection.label }}</h1>
        <p class="site-desc">{{ collection.description }}</p>
      </div>
      <div class="site-actions">
        <NuxtLink :to="`/sites/${key}/collections/${collection.key}/new`" class="btn btn-primary">New {{ collection.singular }}</NuxtLink>
      </div>
    </div>
    <p v-if="error" class="site-error">{{ error }}</p>

    <div class="site-card" style="padding: 0">
      <table class="site-table">
        <thead>
          <tr><th>Title</th><th>{{ collection.kickerLabel.split(' (')[0] }}</th><th>Status</th><th>Order</th></tr>
        </thead>
        <tbody>
          <tr v-for="e in entries" :key="e.id">
            <td><NuxtLink :to="`/sites/${key}/collections/${collection.key}/${e.id}`">{{ e.title }}</NuxtLink></td>
            <td class="site-muted">{{ e.kicker }}</td>
            <td>
              <span :class="['site-badge', { 'is-live': e.isPublished }]">{{ e.isPublished ? 'Published' : 'Draft' }}</span>
              <span v-if="e.isFeatured" class="site-badge" style="margin-left: 0.25rem">Featured</span>
            </td>
            <td class="site-muted">{{ e.sortOrder }}</td>
          </tr>
          <tr v-if="!loading && !entries.length"><td colspan="4" class="site-muted">Nothing here yet.</td></tr>
        </tbody>
      </table>
    </div>
  </div>
</template>
