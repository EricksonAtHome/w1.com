<script setup lang="ts">
const client = useArabicDiracoClient();
const tracks = ref<any[]>([]);

onMounted(async () => {
  try {
    const res = await client.getAudioTracks({ page: 1, pageSize: 20 });
    tracks.value = res.items;
  } catch {}
});
</script>

<template>
  <div class="page-container">
    <div class="page-header">
      <div>
        <h1 class="page-title">Audio Tracks Repository</h1>
        <p class="page-desc">Music tracks, spoken word assets, and encoded audio streams</p>
      </div>
    </div>
    <div class="table-container">
      <table class="data-table">
        <thead>
          <tr>
            <th>Track Name</th>
            <th>Artist</th>
            <th>Duration</th>
            <th>Genre</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="t in tracks" :key="t.id">
            <td class="font-semibold">{{ t.title }}</td>
            <td>{{ t.artist || 'Independent' }}</td>
            <td>{{ Math.floor((t.durationSeconds || 0) / 60) }}:{{ String((t.durationSeconds || 0) % 60).padStart(2, '0') }}</td>
            <td>{{ t.genre || 'General' }}</td>
          </tr>
          <tr v-if="tracks.length === 0">
            <td colspan="4" class="empty-cell">No audio tracks found.</td>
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
