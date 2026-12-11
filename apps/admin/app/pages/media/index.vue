<script setup lang="ts">
const client = useArabicDiracoClient();
const mediaItems = ref<any[]>([]);
const totalCount = ref(0);

onMounted(async () => {
  try {
    const res = await client.getAdminMedia({ page: 1, pageSize: 20 });
    mediaItems.value = res.items;
    totalCount.value = res.totalCount;
  } catch {}
});
</script>

<template>
  <div class="page-container">
    <div class="page-header">
      <div>
        <h1 class="page-title">Central Media Library</h1>
        <p class="page-desc">Search and inspect all uploaded assets across Arabic Diraco services</p>
      </div>
    </div>
    <div class="table-container">
      <table class="data-table">
        <thead>
          <tr>
            <th>File Name</th>
            <th>Type</th>
            <th>Size</th>
            <th>Status</th>
            <th>Uploaded</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="m in mediaItems" :key="m.id">
            <td class="font-semibold">{{ m.originalFileName || m.fileName }}</td>
            <td>{{ m.mediaType }}</td>
            <td>{{ Math.round((m.fileSize || 0) / 1024) }} KB</td>
            <td><StatusBadge :status="m.status" /></td>
            <td>{{ new Date(m.createdAtUtc).toLocaleDateString() }}</td>
          </tr>
          <tr v-if="mediaItems.length === 0">
            <td colspan="5" class="empty-cell">No media assets found.</td>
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
