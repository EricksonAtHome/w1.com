<script setup lang="ts">
const client = useArabicDiracoClient();
const stations = ref<any[]>([]);

onMounted(async () => {
  try {
    const res = await client.getRadioStations();
    stations.value = res;
  } catch {}
});
</script>

<template>
  <div class="page-container">
    <div class="page-header">
      <div>
        <h1 class="page-title">Broadcast Radio Stations</h1>
        <p class="page-desc">Manage digital broadcast streams, logos, and listener frequency</p>
      </div>
    </div>
    <div class="table-container">
      <table class="data-table">
        <thead>
          <tr>
            <th>Station Name</th>
            <th>Genre</th>
            <th>Status</th>
            <th>Current Program</th>
            <th>Listeners</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="s in stations" :key="s.id">
            <td class="font-semibold">{{ s.name }}</td>
            <td>{{ s.genre || 'Various' }}</td>
            <td>
              <StatusBadge :status="s.isLive ? 'ACTIVE' : 'OFFLINE'" />
            </td>
            <td>{{ s.currentProgram || 'Regular Broadcast' }}</td>
            <td>{{ s.listenerCount ?? 0 }}</td>
          </tr>
          <tr v-if="stations.length === 0">
            <td colspan="5" class="empty-cell">No radio stations configured.</td>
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
