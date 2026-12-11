<script setup lang="ts">
const client = useArabicDiracoClient();

const health = ref<any>(null);
const status = ref<any>(null);
const isLoading = ref(true);

const loadHealth = async () => {
  isLoading.value = true;
  try {
    const [h, s] = await Promise.allSettled([
      client.getSystemHealth(),
      client.getStatus(),
    ]);

    if (h.status === 'fulfilled') health.value = h.value;
    if (s.status === 'fulfilled') status.value = s.value;
  } finally {
    isLoading.value = false;
  }
};

onMounted(() => {
  loadHealth();
});
</script>

<template>
  <div class="health-page">
    <div class="page-header">
      <div>
        <h1 class="page-title">System Health & Infrastructure</h1>
        <p class="page-desc">Real-time health probes, readiness checks, and microservice status</p>
      </div>
      <button class="btn btn-primary" @click="loadHealth">Probe Health</button>
    </div>

    <!-- Overview Status Card -->
    <div class="card status-overview">
      <div class="overview-content">
        <span class="pulse-indicator" :class="health?.status?.toLowerCase() || 'healthy'"></span>
        <div>
          <h2 class="overview-title">Overall System Status: {{ health?.status || 'Operational' }}</h2>
          <p class="overview-sub">Checked at {{ health?.timestampUtc ? new Date(health.timestampUtc).toLocaleTimeString() : 'now' }}</p>
        </div>
      </div>
      <span class="version-tag">Arabic Diraco API v{{ status?.version || '1.0.0' }}</span>
    </div>

    <!-- Health Checks Grid -->
    <div class="health-grid">
      <div class="card check-card" v-for="(check, name) in health?.checks" :key="name">
        <div class="check-header">
          <span class="check-name">{{ name }}</span>
          <StatusBadge :status="check.status" />
        </div>
        <div class="check-body">
          <span class="check-status-label">{{ check.status }}</span>
          <p v-if="check.error" class="check-error">{{ check.error }}</p>
        </div>
      </div>
    </div>
  </div>
</template>

<style scoped>
.health-page {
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
.card {
  background-color: var(--bg-card);
  border: 1px solid var(--border-color);
  border-radius: var(--radius-md);
  padding: 1.25rem;
}
.status-overview {
  display: flex;
  align-items: center;
  justify-content: space-between;
}
.overview-content {
  display: flex;
  align-items: center;
  gap: 1rem;
}
.pulse-indicator {
  width: 14px;
  height: 14px;
  border-radius: 50%;
  background-color: var(--success);
  box-shadow: 0 0 0 4px var(--success-bg);
}
.pulse-indicator.unhealthy {
  background-color: var(--danger);
  box-shadow: 0 0 0 4px var(--danger-bg);
}
.overview-title {
  font-size: 1.125rem;
  font-weight: 600;
  color: var(--text-primary);
}
.overview-sub {
  font-size: 0.75rem;
  color: var(--text-muted);
}
.version-tag {
  font-size: 0.75rem;
  font-weight: 600;
  color: var(--text-secondary);
  background-color: var(--bg-secondary);
  padding: 0.25rem 0.6rem;
  border-radius: var(--radius-sm);
}
.health-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(240px, 1fr));
  gap: 1rem;
}
.check-card {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
}
.check-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
}
.check-name {
  font-size: 0.875rem;
  font-weight: 600;
  color: var(--text-primary);
  text-transform: capitalize;
}
.check-status-label {
  font-size: 0.8125rem;
  color: var(--text-secondary);
}
.check-error {
  color: var(--danger);
  font-size: 0.75rem;
  margin-top: 0.5rem;
}
.btn-primary {
  padding: 0.5rem 1rem;
  background-color: var(--accent-primary);
  color: var(--primary-foreground);
  border-radius: var(--radius-md);
  font-size: 0.875rem;
  font-weight: 500;
}
</style>
