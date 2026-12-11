<script setup lang="ts">
const client = useArabicDiracoClient();
const revenue = ref<any>(null);

onMounted(async () => {
  try {
    const res = await client.getAdminRevenueSummary();
    revenue.value = res;
  } catch {}
});
</script>

<template>
  <div class="page-container">
    <div class="page-header">
      <div>
        <h1 class="page-title">Platform Intelligence & Analytics</h1>
        <p class="page-desc">Consolidated metrics for platform revenue, audience engagement, and creator volume</p>
      </div>
    </div>

    <div class="stats-grid">
      <StatCard title="Gross Volume" :value="`$${revenue?.grossVolume ?? 0}`" subtitle="Total processed subscription volume" />
      <StatCard title="Platform Fees" :value="`$${revenue?.platformFees ?? 0}`" subtitle="Retained ecosystem commission" />
      <StatCard title="Creator Payouts" :value="`$${revenue?.creatorPayouts ?? 0}`" subtitle="Disbursed creator earnings" />
      <StatCard title="Active Subscriptions" :value="revenue?.activeSubscriptions ?? 0" subtitle="Paid active memberships" />
    </div>
  </div>
</template>

<style scoped>
.page-container { display: flex; flex-direction: column; gap: 1.5rem; }
.page-title { font-size: 1.5rem; font-weight: 700; color: var(--text-primary); }
.page-desc { font-size: 0.875rem; color: var(--text-muted); }
.stats-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 1rem; }
</style>
