<script setup lang="ts">
const client = useArabicDiracoClient();
const jobStats = ref<any>(null);

onMounted(async () => {
  try {
    const res = await client.getJobStats();
    jobStats.value = res;
  } catch {}
});
</script>

<template>
  <div class="page-container">
    <div class="page-header">
      <div>
        <h1 class="page-title">Background Tasks & Outbox Queues</h1>
        <p class="page-desc">Telemetry on asynchronous workers, messaging outbox, and background dispatchers</p>
      </div>
    </div>

    <div class="stats-grid">
      <StatCard title="Outbox Pending" :value="jobStats?.outbox?.pending ?? 0" subtitle="Messages waiting to be delivered" />
      <StatCard title="Outbox Processed" :value="jobStats?.outbox?.processed ?? 0" subtitle="Total dispatched events" />
      <StatCard title="Media Total Tasks" :value="jobStats?.mediaJobs?.total ?? 0" subtitle="Cumulative processing jobs" />
    </div>
  </div>
</template>

<style scoped>
.page-container { display: flex; flex-direction: column; gap: 1.5rem; }
.page-title { font-size: 1.5rem; font-weight: 700; color: var(--text-primary); }
.page-desc { font-size: 0.875rem; color: var(--text-muted); }
.stats-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 1rem; }
</style>
