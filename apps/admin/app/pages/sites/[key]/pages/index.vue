<script setup lang="ts">
import type { SitePageSummary } from '@arabicdiraco/sdk';

const route = useRoute();
const key = computed(() => String(route.params.key));
const client = useArabicDiracoClient();

const pages = ref<SitePageSummary[]>([]);
const loading = ref(true);
const error = ref('');

const publicPath = (slug: string) => (slug === 'home' ? '/' : `/${slug}`);

onMounted(async () => {
  try {
    pages.value = await client.getSitePagesAdmin(key.value);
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
        <h1 class="site-title">Pages</h1>
        <p class="site-desc">The homepage has the address "home". Corporate pages use addresses such as "corporate/governance".</p>
      </div>
      <div class="site-actions">
        <NuxtLink :to="`/sites/${key}/pages/new`" class="btn btn-primary">New page</NuxtLink>
      </div>
    </div>
    <p v-if="error" class="site-error">{{ error }}</p>

    <div class="site-card" style="padding: 0">
      <table class="site-table">
        <thead>
          <tr><th>Title</th><th>Address</th><th>Status</th><th>Updated</th></tr>
        </thead>
        <tbody>
          <tr v-for="p in pages" :key="p.id">
            <td><NuxtLink :to="`/sites/${key}/pages/${p.id}`">{{ p.title }}</NuxtLink></td>
            <td class="site-muted">{{ publicPath(p.slug) }}</td>
            <td><span :class="['site-badge', { 'is-live': p.isPublished }]">{{ p.isPublished ? 'Published' : 'Draft' }}</span></td>
            <td class="site-muted">{{ p.updatedAtUtc ? new Date(p.updatedAtUtc).toLocaleDateString() : '' }}</td>
          </tr>
          <tr v-if="!loading && !pages.length"><td colspan="4" class="site-muted">No pages yet.</td></tr>
        </tbody>
      </table>
    </div>
  </div>
</template>
