<script setup lang="ts">
const client = useArabicDiracoClient();
const reports = ref<any[]>([]);

onMounted(async () => {
  try {
    const res = await client.getModerationReports(undefined, 1, 20);
    reports.value = res.items;
  } catch {}
});

const handleResolve = async (id: string, decision: string) => {
  try {
    await client.resolveReport(id, { decision, notes: 'Handled via admin portal' });
    const res = await client.getModerationReports(undefined, 1, 20);
    reports.value = res.items;
  } catch (err: any) {
    alert('Resolution failed: ' + err.message);
  }
};
</script>

<template>
  <div class="page-container">
    <div class="page-header">
      <div>
        <h1 class="page-title">Moderation & Compliance Reports</h1>
        <p class="page-desc">Triage content violations, reported comments, and user abuse cases</p>
      </div>
    </div>
    <div class="table-container">
      <table class="data-table">
        <thead>
          <tr>
            <th>Content Type</th>
            <th>Reason</th>
            <th>Status</th>
            <th>Reported At</th>
            <th class="text-right">Triage Actions</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="r in reports" :key="r.id">
            <td class="font-semibold">{{ r.contentType }}</td>
            <td>{{ r.reason }}</td>
            <td><StatusBadge :status="r.status" /></td>
            <td>{{ new Date(r.createdAtUtc).toLocaleDateString() }}</td>
            <td class="text-right actions-cell">
              <button class="btn btn-sm btn-approve" @click="handleResolve(r.id, 'DISMISSED')">Dismiss</button>
              <button class="btn btn-sm btn-danger" @click="handleResolve(r.id, 'TAKEDOWN')">Take Down</button>
            </td>
          </tr>
          <tr v-if="reports.length === 0">
            <td colspan="5" class="empty-cell">All reported content has been resolved. Queue is clear!</td>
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
.text-right { text-align: right; }
.actions-cell { display: flex; justify-content: flex-end; gap: 0.5rem; }
.btn { padding: 0.25rem 0.5rem; border-radius: var(--radius-sm); font-size: 0.75rem; font-weight: 600; }
.btn-approve { background-color: var(--bg-tertiary); color: var(--text-primary); border: 1px solid var(--border-color); }
.btn-danger { background-color: var(--danger); color: var(--primary-foreground); }
.empty-cell { text-align: center; padding: 3rem 0; color: var(--text-muted); }
</style>
