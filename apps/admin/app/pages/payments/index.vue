<script setup lang="ts">
const client = useArabicDiracoClient();
const payments = ref<any[]>([]);

onMounted(async () => {
  try {
    const res = await client.getAdminPayments({ limit: 50 });
    payments.value = res;
  } catch {}
});
</script>

<template>
  <div class="page-container">
    <div class="page-header">
      <div>
        <h1 class="page-title">Financial Transactions & Payments</h1>
        <p class="page-desc">Ledger of processed payments, provider IDs, and settlements</p>
      </div>
    </div>
    <div class="table-container">
      <table class="data-table">
        <thead>
          <tr>
            <th>Transaction ID</th>
            <th>Amount</th>
            <th>Provider</th>
            <th>Description</th>
            <th>Date</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="p in payments" :key="p.id">
            <td class="font-mono text-xs">{{ p.id.slice(0, 8) }}...</td>
            <td class="font-semibold">${{ p.amount }} {{ p.currency }}</td>
            <td>{{ p.provider }}</td>
            <td>{{ p.description || 'Fan Subscription' }}</td>
            <td>{{ new Date(p.createdAtUtc).toLocaleDateString() }}</td>
          </tr>
          <tr v-if="payments.length === 0">
            <td colspan="5" class="empty-cell">No payment transactions recorded.</td>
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
