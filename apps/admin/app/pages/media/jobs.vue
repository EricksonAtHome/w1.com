<script setup lang="ts">
const client = useArabicDiracoClient();

const deadLetterJobs = ref<any[]>([]);
const jobStats = ref<any>(null);
const isLoading = ref(true);
const actionMessage = ref('');

const loadJobs = async () => {
  isLoading.value = true;
  try {
    const [dl, stats] = await Promise.allSettled([
      client.getDeadLetterJobs(1, 50),
      client.getJobStats(),
    ]);

    if (dl.status === 'fulfilled') deadLetterJobs.value = dl.value;
    if (stats.status === 'fulfilled') jobStats.value = stats.value;
  } finally {
    isLoading.value = false;
  }
};

const retryJob = async (jobId: string) => {
  try {
    const res = await client.retryDeadLetterJob(jobId);
    actionMessage.value = res.message || 'Job queued for retry';
    await loadJobs();
  } catch (err: any) {
    actionMessage.value = 'Failed to retry job: ' + err.message;
  }
};

onMounted(() => {
  loadJobs();
});
</script>

<template>
  <div class="jobs-page">
    <div class="page-header">
      <div>
        <h1 class="page-title">Media Processing & Background Jobs</h1>
        <p class="page-desc">Monitor pipeline queues and retry dead-letter jobs</p>
      </div>
      <button class="btn btn-primary" @click="loadJobs">Refresh Queue</button>
    </div>

    <div v-if="actionMessage" class="alert-banner">
      {{ actionMessage }}
    </div>

    <!-- Counters -->
    <div class="stats-grid">
      <StatCard title="Queued" :value="jobStats?.mediaJobs?.queued ?? 0" subtitle="Pending worker pickup" />
      <StatCard title="In Processing" :value="jobStats?.mediaJobs?.processing ?? 0" subtitle="Active transcoding tasks" />
      <StatCard title="Completed" :value="jobStats?.mediaJobs?.completed ?? 0" subtitle="Ready for distribution" />
      <StatCard title="Dead-Letter" :value="jobStats?.mediaJobs?.deadLetter ?? 0" subtitle="Exceeded retry limits" :change="jobStats?.mediaJobs?.deadLetter > 0 ? 'Action Needed' : undefined" :is-positive="false" />
    </div>

    <!-- Dead Letter Queue Table -->
    <div class="section-container">
      <div class="section-header">
        <h2 class="section-title">Dead-Letter Queue Inspection</h2>
        <span class="section-badge">{{ deadLetterJobs.length }} jobs</span>
      </div>

      <div class="table-container">
        <table class="data-table">
          <thead>
            <tr>
              <th>Job ID</th>
              <th>Asset</th>
              <th>Type</th>
              <th>Attempts</th>
              <th>Error Detail</th>
              <th class="text-right">Action</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="job in deadLetterJobs" :key="job.id">
              <td class="font-mono text-xs">{{ job.id.slice(0, 8) }}...</td>
              <td>{{ job.mediaTitle || job.mediaId }}</td>
              <td>{{ job.jobType }}</td>
              <td>{{ job.attempts }} / {{ job.maxAttempts }}</td>
              <td class="error-text">{{ job.errorMessage || job.errorCode || 'Transcoding timeout' }}</td>
              <td class="text-right">
                <button class="btn-retry" @click="retryJob(job.id)">Retry Job</button>
              </td>
            </tr>
            <tr v-if="deadLetterJobs.length === 0 && !isLoading">
              <td colspan="6" class="empty-cell">Dead-letter queue is clear. No failed jobs.</td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>
  </div>
</template>

<style scoped>
.jobs-page {
  display: flex;
  flex-direction: column;
  gap: 1.5rem;
}
.page-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
}
.page-title {
  font-size: 1.5rem;
  font-weight: 700;
  color: var(--text-primary);
}
.page-desc {
  font-size: 0.875rem;
  color: var(--text-muted);
}
.alert-banner {
  padding: 0.75rem 1rem;
  background-color: var(--info-bg);
  border: 1px solid var(--info);
  color: var(--info);
  border-radius: var(--radius-md);
  font-size: 0.8125rem;
}
.stats-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(200px, 1fr));
  gap: 1rem;
}
.section-container {
  background-color: var(--bg-card);
  border: 1px solid var(--border-color);
  border-radius: var(--radius-md);
  overflow: hidden;
}
.section-header {
  padding: 1rem 1.25rem;
  display: flex;
  align-items: center;
  justify-content: space-between;
  border-bottom: 1px solid var(--border-color);
}
.section-title {
  font-size: 1rem;
  font-weight: 600;
  color: var(--text-primary);
}
.section-badge {
  font-size: 0.75rem;
  padding: 0.15rem 0.5rem;
  background-color: var(--danger-bg);
  color: var(--danger);
  border-radius: var(--radius-sm);
  font-weight: 600;
}
.data-table {
  width: 100%;
  border-collapse: collapse;
  font-size: 0.875rem;
}
th {
  text-align: left;
  padding: 0.75rem 1.25rem;
  font-size: 0.75rem;
  text-transform: uppercase;
  color: var(--text-muted);
  border-bottom: 1px solid var(--border-color);
  background-color: var(--bg-secondary);
}
td {
  padding: 0.875rem 1.25rem;
  border-bottom: 1px solid var(--border-color);
  color: var(--text-secondary);
}
.text-right {
  text-align: right;
}
.error-text {
  color: var(--danger);
  font-size: 0.8125rem;
  max-width: 320px;
}
.btn-retry {
  padding: 0.35rem 0.75rem;
  background-color: var(--accent-primary);
  color: var(--primary-foreground);
  border-radius: var(--radius-sm);
  font-size: 0.75rem;
  font-weight: 600;
}
.btn-retry:hover {
  background-color: var(--accent-hover);
}
.empty-cell {
  text-align: center;
  padding: 3rem 0;
  color: var(--text-muted);
}
.btn-primary {
  padding: 0.5rem 1rem;
  background-color: var(--accent-primary);
  color: var(--primary-foreground);
  border-radius: var(--radius-md);
  font-size: 0.875rem;
  font-weight: 500;
}
.font-mono {
  font-family: var(--font-mono);
}
.text-xs {
  font-size: 0.75rem;
}
</style>
