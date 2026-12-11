<script setup lang="ts">
import type { Site, SiteCollectionCount, SitePageSummary } from '@arabicdiraco/sdk';

const route = useRoute();
const key = computed(() => String(route.params.key));
const client = useArabicDiracoClient();

const site = ref<Site | null>(null);
const pages = ref<SitePageSummary[]>([]);
const counts = ref<SiteCollectionCount[]>([]);
const error = ref('');

const countOf = (collection: string) => counts.value.find((c) => c.collection === collection)?.count ?? 0;

onMounted(async () => {
  try {
    [site.value, pages.value, counts.value] = await Promise.all([
      client.getSiteAdmin(key.value),
      client.getSitePagesAdmin(key.value),
      client.getSiteCollectionsAdmin(key.value)
    ]);
  } catch (err) {
    error.value = errorMessage(err);
  }
});
</script>

<template>
  <div class="site-page">
    <div class="site-header">
      <div>
        <p class="site-crumbs"><NuxtLink to="/sites">Websites</NuxtLink></p>
        <h1 class="site-title">{{ site?.name || key }}</h1>
        <p class="site-desc">Everything on this website is edited here: settings, pages and collections.</p>
      </div>
    </div>
    <p v-if="error" class="site-error">{{ error }}</p>

    <section class="site-card">
      <h2 class="site-card-title">Website</h2>
      <div class="site-grid">
        <NuxtLink :to="`/sites/${key}/settings`" class="site-tile">
          <strong>Global settings</strong>
          <span>Name, logo, contact details, navigation, footer and default SEO</span>
        </NuxtLink>
        <NuxtLink :to="`/sites/${key}/pages`" class="site-tile">
          <strong>Pages</strong>
          <span>{{ pages.length }} pages, including the homepage and corporate pages</span>
        </NuxtLink>
      </div>
    </section>

    <section class="site-card">
      <h2 class="site-card-title">Collections</h2>
      <div class="site-grid">
        <NuxtLink v-for="c in siteCollections" :key="c.key" :to="`/sites/${key}/collections/${c.key}`" class="site-tile">
          <strong>{{ c.label }}</strong>
          <span>{{ countOf(c.key) }} {{ countOf(c.key) === 1 ? 'item' : 'items' }}</span>
        </NuxtLink>
      </div>
    </section>
  </div>
</template>
