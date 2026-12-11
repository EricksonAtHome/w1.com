<script setup lang="ts">
const config = useRuntimeConfig();
</script>

<template>
  <div class="page-container">
    <div class="page-header">
      <div>
        <h1 class="page-title">Platform Settings & Environment</h1>
        <p class="page-desc">Runtime variables and administrative security parameters</p>
      </div>
    </div>

    <div class="card">
      <h2 class="card-title">Connected API Endpoint</h2>
      <div class="setting-item">
        <span class="setting-label">Public API URL:</span>
        <span class="font-mono text-sm">{{ config.public?.arabicDiracoApiUrl || 'http://localhost:5000' }}</span>
      </div>
      <div class="setting-item">
        <span class="setting-label">Internal API URL:</span>
        <span class="font-mono text-sm">{{ config.arabicDiracoInternalApiUrl || 'http://localhost:5000' }}</span>
      </div>
    </div>
  </div>
</template>

<style scoped>
.page-container { display: flex; flex-direction: column; gap: 1.5rem; }
.page-title { font-size: 1.5rem; font-weight: 700; color: var(--text-primary); }
.page-desc { font-size: 0.875rem; color: var(--text-muted); }
.card { background-color: var(--bg-card); border: 1px solid var(--border-color); border-radius: var(--radius-md); padding: 1.5rem; display: flex; flex-direction: column; gap: 1rem; }
.card-title { font-size: 1rem; font-weight: 600; color: var(--text-primary); }
.setting-item { display: flex; align-items: center; gap: 1rem; font-size: 0.875rem; }
.setting-label { color: var(--text-secondary); width: 140px; font-weight: 500; }
.font-mono { font-family: var(--font-mono); color: var(--text-primary); }
.text-sm { font-size: 0.8125rem; }
</style>
