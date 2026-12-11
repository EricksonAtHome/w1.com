<script setup lang="ts">
const client = useArabicDiracoClient();
const subscriptions = ref<any[]>([]);

onMounted(async () => {
  try {
    const res = await client.getAdminSubscriptions({ limit: 50 });
    subscriptions.value = res;
  } catch {}
});
</script>

<template>
  <div class="page-container">
    <div class="page-header">
      <div>
        <h1 class="page-title">Creator Subscriptions</h1>
        <p class="page-desc">Overview of active paid fan subscriptions across creators</p>
      </div>
    </div>
    <div class="table-container">
      <table class="data-table">
        <thead>
          <tr>
            <th>Creator</th>
            <th>Monthly Price</th>
            <th>Status</th>
            <th>Started At</th>
            <th>Expires</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="s in subscriptions" :key="s.id">
            <td class="font-semibold">{{ s.creatorDisplayName || s.creatorUsername }}</td>
            <td>${{ s.price }} {{ s.currency }}</td>
            <td><StatusBadge :status="s.isActive ? 'ACTIVE' : 'EXPIRED'" /></td>
            <td>{{ new Date(s.startedAtUtc).toLocaleDateString() }}</td>
            <td>{{ new Date(s.expiresAtUtc).toLocaleDateString() }}</td>
          </tr>
          <tr v-if="subscriptions.length === 0">
            <td colspan="5" class="empty-cell">No active creator subscriptions.</td>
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
