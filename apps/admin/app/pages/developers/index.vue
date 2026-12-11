<script setup lang="ts">
const client = useArabicDiracoClient();
const apps = ref<any[]>([]);

onMounted(async () => {
  try {
    const res = await client.getAdminApplications(1, 20);
    apps.value = res.items;
  } catch {}
});
</script>

<template>
  <div class="page-container">
    <div class="page-header">
      <div>
        <h1 class="page-title">Developer Applications & API Ecosystem</h1>
        <p class="page-desc">Manage third-party registered applications, client IDs, and OAuth scopes</p>
      </div>
    </div>
    <div class="table-container">
      <table class="data-table">
        <thead>
          <tr>
            <th>Application</th>
            <th>Developer</th>
            <th>Client ID</th>
            <th>Environment</th>
            <th>Status</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="a in apps" :key="a.id">
            <td class="font-semibold">{{ a.name }}</td>
            <td>{{ a.developerName || 'Partner' }}</td>
            <td class="font-mono text-xs">{{ a.clientId }}</td>
            <td>{{ a.environment }}</td>
            <td><StatusBadge :status="a.status" /></td>
          </tr>
          <tr v-if="apps.length === 0">
            <td colspan="5" class="empty-cell">No third-party developer applications registered.</td>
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
.font-mono { font-family: var(--font-mono); }
.text-xs { font-size: 0.75rem; }
.empty-cell { text-align: center; padding: 3rem 0; color: var(--text-muted); }
</style>
