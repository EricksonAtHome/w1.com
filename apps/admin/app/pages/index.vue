<script setup lang="ts">
const client = useArabicDiracoClient();
const { isAdmin, user } = useAuth();
const { counts } = useAdminUi();
const { visibleGroups } = useAdminNav();
// People who are not administrators get shortcuts to what they may open, not platform counters they can't read.
const shortcuts = computed(() => visibleGroups.value.filter((g) => g.id !== 'overview' && g.items.length));

const stats = ref<any>(null);
const jobStats = ref<any>(null);
const recentLogs = ref<any[]>([]);
const isLoading = ref(true);

const loadDashboard = async () => {
  if (!isAdmin.value) {
    isLoading.value = false;
    return;
  }
  isLoading.value = true;
  try {
    const [pStats, jStats, logs] = await Promise.allSettled([
      client.getPlatformStats(),
      client.getJobStats(),
      client.getAuditLogs(1, 8),
    ]);

    if (pStats.status === 'fulfilled') stats.value = pStats.value;
    if (jStats.status === 'fulfilled') jobStats.value = jStats.value;
    if (logs.status === 'fulfilled') recentLogs.value = logs.value.items;
  } finally {
    isLoading.value = false;
  }
};

onMounted(() => {
  loadDashboard();
});
</script>

<template>
  <div class="dashboard-page">
    <div class="page-header">
      <div>
        <h1 class="page-title">Platform Dashboard</h1>
        <p class="page-desc">Real-time system counters and operational posture</p>
      </div>
      <button v-if="isAdmin" class="btn btn-primary" @click="loadDashboard">Refresh Data</button>
    </div>

    <template v-if="!isAdmin">
      <NuxtLink v-if="counts.approvals" to="/security/approvals" class="card dash-alert">
        {{ counts.approvals }} request{{ counts.approvals === 1 ? '' : 's' }} waiting for your approval →
      </NuxtLink>
      <div class="card">
        <div class="card-header">
          <h2 class="card-title">Welcome{{ user?.displayName ? `, ${user.displayName}` : '' }}</h2>
          <NuxtLink to="/security/approvals?scope=mine" class="card-link">My requests →</NuxtLink>
        </div>
        <div class="dash-shortcuts">
          <section v-for="g in shortcuts" :key="g.id">
            <h3 class="counter-label">{{ g.title }}</h3>
            <NuxtLink v-for="item in g.items" :key="item.path" :to="item.path" class="dash-link">
              <component :is="item.icon" :size="16" aria-hidden="true" />
              {{ item.label }}
            </NuxtLink>
          </section>
        </div>
      </div>
    </template>

    <template v-else>

      <!-- Stat Cards Grid -->
      <div class="stats-grid">
        <StatCard
          title="Total Users"
          :value="stats?.totalUsers ?? '—'"
          subtitle="Registered user accounts"
        />
        <StatCard
          title="Creators"
          :value="stats?.totalCreators ?? '—'"
          subtitle="Verified & active creators"
        />
        <StatCard
          title="Published News"
          :value="stats?.totalArticles ?? '—'"
          subtitle="Editorial & breaking stories"
        />
        <StatCard
          title="Pending Reports"
          :value="stats?.pendingReportsCount ?? '—'"
          subtitle="Awaiting moderator triage"
          :change="stats?.pendingReportsCount > 0 ? 'Requires Action' : undefined"
          :is-positive="false"
        />
      </div>

      <!-- Second Row: Media Queue & Activity -->
      <div class="dashboard-columns">
        <!-- Media Queue Status -->
        <div class="card">
          <div class="card-header">
            <h2 class="card-title">Media Processing Pipeline</h2>
            <NuxtLink to="/media/jobs" class="card-link">View Queue →</NuxtLink>
          </div>
          <div class="queue-counters">
            <div class="counter-item">
              <span class="counter-num">{{ jobStats?.mediaJobs?.queued ?? 0 }}</span>
              <span class="counter-label">Queued</span>
            </div>
            <div class="counter-item">
              <span class="counter-num">{{ jobStats?.mediaJobs?.processing ?? 0 }}</span>
              <span class="counter-label">Processing</span>
            </div>
            <div class="counter-item">
              <span class="counter-num">{{ jobStats?.mediaJobs?.completed ?? 0 }}</span>
              <span class="counter-label">Completed</span>
            </div>
            <div class="counter-item danger">
              <span class="counter-num">{{ jobStats?.mediaJobs?.deadLetter ?? 0 }}</span>
              <span class="counter-label">Dead-Letter</span>
            </div>
          </div>
        </div>

        <!-- Recent Audit Logs -->
        <div class="card">
          <div class="card-header">
            <h2 class="card-title">Recent Administrative Audit Trail</h2>
            <NuxtLink to="/system/audit" class="card-link">Full Trail →</NuxtLink>
          </div>
          <div class="audit-list">
            <div v-for="log in recentLogs" :key="log.id" class="audit-item">
              <div class="audit-main">
                <span class="audit-action">{{ log.action }}</span>
                <span class="audit-entity">{{ log.entityName }}</span>
              </div>
              <div class="audit-meta">
                <span>{{ log.userEmail || 'System' }}</span>
                <span>•</span>
                <span>{{ new Date(log.timestampUtc).toLocaleTimeString() }}</span>
              </div>
            </div>
            <div v-if="recentLogs.length === 0" class="empty-state">
              No recent audit events recorded.
            </div>
          </div>
        </div>
      </div>
    </template>
  </div>
</template>

<style scoped>
.dash-alert {
  display: block;
  font-weight: 600;
  color: var(--text-primary);
  text-decoration: none;
}
.dash-shortcuts {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(min(100%, 14rem), 1fr));
  gap: 1.25rem;
}
.dash-shortcuts h3 {
  margin: 0 0 0.5rem;
  text-transform: uppercase;
}
.dash-link {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  padding: 0.35rem 0;
  color: var(--text-primary);
  text-decoration: none;
  font-size: 0.875rem;
}
.dash-link:hover {
  text-decoration: underline;
}
.dashboard-page {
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
.stats-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(220px, 100%), 1fr));
  gap: 1rem;
}
.dashboard-columns {
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
  gap: 1.5rem;
}
@media (max-width: 900px) {
  .dashboard-columns {
    grid-template-columns: minmax(0, 1fr);
  }
}
.card {
  background-color: var(--bg-card);
  border: 1px solid var(--border-color);
  border-radius: var(--radius-md);
  padding: 1.25rem;
  display: flex;
  flex-direction: column;
  gap: 1rem;
}
.card-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  border-bottom: 1px solid var(--border-color);
  padding-bottom: 0.75rem;
}
.card-title {
  font-size: 0.9375rem;
  font-weight: 600;
  color: var(--text-primary);
}
.card-link {
  font-size: 0.75rem;
  color: var(--accent-primary);
  font-weight: 500;
}
.queue-counters {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  gap: 0.75rem;
  text-align: center;
  padding: 1rem 0;
}
.counter-num {
  font-size: 1.5rem;
  font-weight: 700;
  color: var(--text-primary);
  display: block;
}
.counter-label {
  font-size: 0.75rem;
  color: var(--text-secondary);
}
.counter-item.danger .counter-num {
  color: var(--danger);
}
.audit-list {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
}
.audit-item {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 0.25rem 0.75rem;
  min-width: 0;
  padding: 0.5rem 0;
  border-bottom: 1px solid var(--border-color);
  font-size: 0.8125rem;
}
.audit-main {
  min-width: 0;
  overflow-wrap: anywhere;
}
.audit-action {
  font-weight: 600;
  color: var(--text-primary);
  margin-right: 0.5rem;
}
.audit-entity {
  color: var(--text-muted);
}
.audit-meta {
  color: var(--text-muted);
  font-size: 0.75rem;
  display: flex;
  flex-wrap: wrap;
  gap: 0.35rem;
  min-width: 0;
  overflow-wrap: anywhere;
}
.empty-state {
  text-align: center;
  padding: 2rem 0;
  color: var(--text-muted);
  font-size: 0.875rem;
}
.btn {
  padding: 0.5rem 1rem;
  border-radius: var(--radius-md);
  font-size: 0.875rem;
  font-weight: 500;
}
.btn-primary {
  background-color: var(--primary);
  color: var(--primary-foreground);
}
</style>
