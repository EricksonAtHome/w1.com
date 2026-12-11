<script setup lang="ts">
const client = useArabicDiracoClient();
const podcasts = ref<any[]>([]);
const totalCount = ref(0);

onMounted(async () => {
  try {
    const res = await client.getPodcasts({ page: 1, pageSize: 20 });
    podcasts.value = res.items;
    totalCount.value = res.totalCount;
  } catch {}
});
</script>

<template>
  <div class="page-container">
    <div class="page-header">
      <div>
        <h1 class="page-title">Podcast Series Administration</h1>
        <p class="page-desc">Catalog of audio talk shows, series, and RSS metadata</p>
      </div>
    </div>
    <div class="table-container">
      <table class="data-table">
        <thead>
          <tr>
            <th>Show Title</th>
            <th>Creator</th>
            <th>Episodes</th>
            <th>Category</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="p in podcasts" :key="p.id">
            <td class="font-semibold">{{ p.title }}</td>
            <td>{{ p.creator?.displayName || p.creator?.username || 'Arabic Diraco Studios' }}</td>
            <td>{{ p.episodeCount ?? 0 }}</td>
            <td>{{ p.category || 'General' }}</td>
          </tr>
          <tr v-if="podcasts.length === 0">
            <td colspan="4" class="empty-cell">No podcast series found.</td>
          </tr>
        </tbody>
      </table>
    </div>
  </div>
</template>

<style scoped>
.page-container { display: flex; flex-direction: column; gap: 1.25rem; }
.page-title { font-size: 1.5rem; font-weight: 700; color: var(--text-primary); }
.page-desc { font-size: 0.875rem; color: var(--text-muted); }
.table-container { background-color: var(--bg-card); border: 1px solid var(--border-color); border-radius: var(--radius-md); overflow: hidden; }
.data-table { width: 100%; border-collapse: collapse; font-size: 0.875rem; }
th { text-align: left; padding: 0.75rem 1.25rem; font-size: 0.75rem; text-transform: uppercase; color: var(--text-muted); border-bottom: 1px solid var(--border-color); background-color: var(--bg-secondary); }
td { padding: 0.875rem 1.25rem; border-bottom: 1px solid var(--border-color); color: var(--text-secondary); }
.font-semibold { font-weight: 600; color: var(--text-primary); }
.empty-cell { text-align: center; padding: 3rem 0; color: var(--text-muted); }
</style>
