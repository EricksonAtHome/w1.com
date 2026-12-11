<script setup lang="ts">
const client = useArabicDiracoClient();
const payouts = ref<any[]>([]);

onMounted(async () => {
  try {
    const res = await client.getAdminPayouts({ limit: 50 });
    payouts.value = res;
  } catch {}
});
</script>

<template>
  <div class="page-container">
    <div class="page-header">
      <div>
        <h1 class="page-title">Creator Payouts & Disbursements</h1>
        <p class="page-desc">Creator revenue withdrawals, settlement status, and reference numbers</p>
      </div>
    </div>
    <div class="table-container">
      <table class="data-table">
        <thead>
          <tr>
            <th>Payout Reference</th>
            <th>Amount</th>
            <th>Status</th>
            <th>Requested Date</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="p in payouts" :key="p.id">
            <td class="font-mono text-xs">{{ p.referenceId || p.id.slice(0, 8) }}</td>
            <td class="font-semibold">${{ p.amount }} {{ p.currency }}</td>
            <td><StatusBadge :status="p.status" /></td>
            <td>{{ new Date(p.requestedAtUtc).toLocaleDateString() }}</td>
          </tr>
          <tr v-if="payouts.length === 0">
            <td colspan="4" class="empty-cell">No pending or completed creator payouts.</td>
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
