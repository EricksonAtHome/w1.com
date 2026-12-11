<script setup lang="ts">
import { Search } from 'lucide-vue-next';
import type { SbomSnapshotDetail } from '@arabicdiraco/sdk';

const client = useArabicDiracoClient();
const route = useRoute();
const id = computed(() => String(route.params.id));

const detail = ref<SbomSnapshotDetail | null>(null);
const loading = ref(true);
const busy = ref(false);
const error = ref('');
const pageSize = 100;
const filter = reactive({ outcome: '', ecosystem: '', q: '', page: 1 });

useHead(() => ({ title: detail.value ? `${detail.value.snapshot.name} · SBOM` : 'SBOM' }));

async function load() {
  busy.value = true;
  error.value = '';
  try {
    detail.value = await client.technology.sbom(id.value, { ...filter, q: filter.q.trim(), pageSize });
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    busy.value = false;
    loading.value = false;
  }
}

watch(() => [filter.outcome, filter.ecosystem], () => {
  filter.page = 1;
  load();
});
let timer: ReturnType<typeof setTimeout> | undefined;
watch(() => filter.q, () => {
  clearTimeout(timer);
  timer = setTimeout(() => {
    filter.page = 1;
    load();
  }, 250);
});
function goToPage(page: number) {
  filter.page = page;
  load();
}

const s = computed(() => detail.value?.snapshot);
const ecosystems = computed(() => Object.entries(detail.value?.byEcosystem ?? {}).sort((a, b) => b[1] - a[1]));
const outcomeCounts = computed(() => {
  const x = s.value;
  return x ? [
    { key: 'allowed', count: x.allowedCount },
    { key: 'review', count: x.reviewCount },
    { key: 'owner', count: x.ownerCount },
    { key: 'forbidden', count: x.forbiddenCount },
  ] : [];
});

onMounted(load);
</script>

<template>
  <div class="cms-page">
    <div class="cms-crumbs"><NuxtLink to="/technology?tab=sboms">Software bills of materials</NuxtLink><span>/</span></div>

    <p v-if="loading" class="cms-muted">Loading…</p>
    <p v-else-if="error && !detail" class="cms-error">{{ error }}</p>

    <template v-else-if="detail && s">
      <div class="cms-head">
        <div class="sb-title">
          <h1 class="cms-title">{{ s.name }}</h1>
          <p class="cms-desc">
            CycloneDX {{ s.specVersion }}
            <template v-if="s.commit"> · commit <span class="cms-mono">{{ s.commit.slice(0, 12) }}</span></template>
            <template v-if="s.branch"> · <WrapText :text="s.branch" after="/" /></template>
            <template v-if="s.generatedAtUtc"> · made {{ cmsDate(s.generatedAtUtc) }}</template>
            · imported {{ cmsDate(s.createdAtUtc) }}<template v-if="s.importedByEmail"> by {{ s.importedByEmail }}</template>
          </p>
        </div>
      </div>

      <div class="cms-grid sb-stats">
        <StatCard title="Components" :value="s.componentCount" />
        <button v-for="o in outcomeCounts" :key="o.key" type="button" class="sb-stat" :class="{ active: filter.outcome === o.key }"
                :aria-pressed="filter.outcome === o.key" @click="filter.outcome = filter.outcome === o.key ? '' : o.key">
          <span class="cms-badge" :class="techOutcomeBadge(o.key)">{{ techOutcomeLabel[o.key] }}</span>
          <strong>{{ o.count }}</strong>
        </button>
      </div>

      <div v-if="s.forbiddenCount || s.ownerCount" class="cms-warning">
        <span>
          {{ s.forbiddenCount + s.ownerCount }} {{ s.forbiddenCount + s.ownerCount === 1 ? 'component has a licence' : 'components have licences' }}
          the policy doesn't allow for how they're used. CI fails on these unless an exception is recorded in
          <span class="cms-mono">tools/supplychain/licence-exceptions.json</span>.
        </span>
      </div>

      <div class="cms-toolbar sb-filters">
        <div class="sb-search">
          <Search :size="15" />
          <input v-model="filter.q" class="form-input search-input" type="search" placeholder="Search name, package URL or licence" aria-label="Search components" />
        </div>
        <select v-model="filter.ecosystem" class="form-input cms-select" aria-label="Ecosystem">
          <option value="">All ecosystems</option>
          <option v-for="[e, n] in ecosystems" :key="e" :value="e">{{ e }} ({{ n }})</option>
        </select>
        <select v-model="filter.outcome" class="form-input cms-select" aria-label="Licence outcome">
          <option value="">All outcomes</option>
          <option v-for="o in outcomeCounts" :key="o.key" :value="o.key">{{ techOutcomeLabel[o.key] }}</option>
        </select>
      </div>

      <p v-if="error" class="cms-error">{{ error }}</p>
      <div class="cms-table-wrap" :aria-busy="busy">
        <table class="cms-table sb-table">
          <thead><tr><th>Component</th><th>Version</th><th>Licence</th><th>Used as</th><th>Outcome</th></tr></thead>
          <tbody>
            <tr v-for="(c, i) in detail.components" :key="`${c.purl ?? c.name}-${i}`">
              <td>
                <strong class="sb-name">{{ c.name }}</strong>
                <span class="cms-muted sb-sub">{{ c.ecosystem }}</span>
              </td>
              <td class="cms-mono sb-ver">{{ c.version ?? '—' }}</td>
              <td><span class="cms-mono sb-lic">{{ c.licenceExpression ?? 'None declared' }}</span></td>
              <td>{{ techMethodShort[c.method] ?? c.method }}</td>
              <td><span class="cms-badge" :class="techOutcomeBadge(c.outcome)">{{ techOutcomeLabel[c.outcome] ?? c.outcome }}</span></td>
            </tr>
            <tr v-if="!detail.components.length"><td colspan="5" class="cms-muted">No components match.</td></tr>
          </tbody>
        </table>
      </div>
      <Pagination v-if="detail.total > pageSize" :page="filter.page" :page-size="pageSize" :total-count="detail.total" @change="goToPage" />
    </template>
  </div>
</template>

<style scoped>
.sb-title { min-width: 0; }
.sb-title .cms-desc { overflow-wrap: anywhere; }
.sb-stats { grid-template-columns: repeat(auto-fit, minmax(min(100%, 9rem), 1fr)); }
.sb-stat {
  display: flex; flex-direction: column; align-items: flex-start; gap: 0.5rem; padding: 1rem; text-align: left; cursor: pointer;
  background: var(--card); color: var(--card-foreground); border: 1px solid var(--border); border-radius: var(--radius-lg);
}
.sb-stat strong { font-size: 1.5rem; font-weight: 600; }
.sb-stat:hover { background: var(--muted); }
.sb-stat.active { border-color: var(--primary); box-shadow: 0 0 0 1px var(--primary); }
.sb-filters { flex-wrap: wrap; }
.sb-filters .cms-select { width: auto; min-width: 0; flex: 1 1 10rem; }
.sb-search { position: relative; display: flex; align-items: center; flex: 2 1 14rem; min-width: 0; }
.sb-search svg { position: absolute; left: 0.75rem; color: var(--muted-foreground); pointer-events: none; }
.sb-search input { padding-left: 2.25rem; width: 100%; }
.sb-table td { vertical-align: top; }
.sb-name, .sb-lic { overflow-wrap: anywhere; }
.sb-sub { display: block; font-size: 0.75rem; }
.sb-ver { white-space: nowrap; }
</style>
