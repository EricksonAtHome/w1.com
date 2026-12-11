<script setup lang="ts">
import { Download, Filter, Link2, RefreshCw, Search, ShieldAlert, ShieldCheck, X } from 'lucide-vue-next';
import type { CmsAuditChainReport, CmsAuditChainStatus, CmsAuditDetail, CmsAuditItem, CmsAuditQuery } from '@arabicdiraco/sdk';

/**
 * The audit trail: every important action, who did it (a person, an AI agent, an automation or the system), what
 * changed, and whether it was allowed. Records are sealed in a hash chain; the check below proves none was changed
 * or removed. Reading and exporting need permission to read the audit trail; the API checks it.
 */
useHead({ title: 'Audit trail' });

const client = useArabicDiracoClient();
const route = useRoute();
const router = useRouter();

const actionGroups = [
  { value: '', label: 'All actions' },
  { value: 'cms.record', label: 'Content records' },
  { value: 'cms.collection', label: 'Collections' },
  { value: 'cms.role', label: 'Roles' },
  { value: 'cms.user', label: 'People and roles' },
  { value: 'approval', label: 'Approvals' },
  { value: 'security', label: 'Security events' },
  { value: 'audit', label: 'Audit checks and exports' },
  { value: 'cms.module', label: 'Modules' },
];

const filters = reactive<CmsAuditQuery>({
  q: String(route.query.q ?? ''),
  action: String(route.query.action ?? ''),
  actorType: String(route.query.actorType ?? ''),
  outcome: String(route.query.outcome ?? ''),
  entityId: String(route.query.entityId ?? ''),
  approvalId: String(route.query.approvalId ?? ''),
  from: String(route.query.from ?? ''),
  to: String(route.query.to ?? ''),
});
const page = ref(Number(route.query.page) || 1);
const pageSize = 50;

const items = ref<CmsAuditItem[]>([]);
const total = ref(0);
const chain = ref<CmsAuditChainStatus | null>(null);
const loading = ref(true);
const error = ref('');
const showFilters = ref(!!(filters.actorType || filters.outcome || filters.from || filters.to || filters.entityId || filters.approvalId));

/** Dates from the inputs are local days; the API takes UTC times. */
const query = computed<CmsAuditQuery>(() => ({
  q: filters.q?.trim() || undefined,
  action: filters.action || undefined,
  actorType: filters.actorType || undefined,
  outcome: filters.outcome || undefined,
  entityId: filters.entityId?.trim() || undefined,
  approvalId: filters.approvalId?.trim() || undefined,
  from: filters.from ? new Date(`${filters.from}T00:00:00`).toISOString() : undefined,
  to: filters.to ? cmsEndOfDay(filters.to) : undefined,
}));

async function load() {
  loading.value = true;
  error.value = '';
  try {
    const res = await client.cms.audit({ ...query.value, page: page.value, pageSize });
    items.value = res.items;
    total.value = res.total;
    chain.value = res.chain;
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

let timer: ReturnType<typeof setTimeout> | undefined;
watch(
  () => ({ ...filters }),
  () => {
    clearTimeout(timer);
    timer = setTimeout(() => {
      page.value = 1;
      const q: Record<string, string> = {};
      for (const [k, v] of Object.entries(filters)) if (v) q[k] = String(v);
      router.replace({ query: q });
      load();
    }, 250);
  },
);
const activeFilters = computed(() => [filters.actorType, filters.outcome, filters.from, filters.to, filters.entityId, filters.approvalId].filter(Boolean).length);
function clearFilters() {
  Object.assign(filters, { q: '', action: '', actorType: '', outcome: '', entityId: '', approvalId: '', from: '', to: '' });
}

// ---- detail ----
const detail = ref<CmsAuditDetail | null>(null);
const detailError = ref('');
async function open(item: CmsAuditItem) {
  detailError.value = '';
  detail.value = { item, changes: [] };
  try {
    detail.value = await client.cms.auditRecord(item.id);
  } catch (err) {
    detailError.value = errorMessage(err);
  }
}
function showRelated(kind: 'entityId' | 'approvalId', value?: string | null) {
  if (!value) return;
  detail.value = null;
  clearFilters();
  filters[kind] = value;
  showFilters.value = true;
}

// ---- chain check and export ----
const verifying = ref(false);
const report = ref<CmsAuditChainReport | null>(null);
const verifyError = ref('');
async function verify() {
  verifying.value = true;
  verifyError.value = '';
  try {
    report.value = await client.cms.verifyAuditChain();
    chain.value = report.value.status;
    load();
  } catch (err) {
    verifyError.value = errorMessage(err);
  } finally {
    verifying.value = false;
  }
}

const exporting = ref<'' | 'csv' | 'json'>('');
async function exportAs(format: 'csv' | 'json') {
  exporting.value = format;
  error.value = '';
  try {
    const file = await client.cms.exportAudit(query.value, format);
    cmsSaveFile(file.blob, file.fileName ?? `audit.${format}`);
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    exporting.value = '';
  }
}

const outcomeClass = (o: string) => (o === 'denied' || o === 'failed' ? 'danger' : 'published');
const short = (id?: string | null) => (id ? (id.length > 12 ? `${id.slice(0, 8)}…` : id) : '');
const pages = computed(() => Math.max(1, Math.ceil(total.value / pageSize)));
function go(p: number) {
  page.value = Math.min(Math.max(1, p), pages.value);
  load();
}

onMounted(load);
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">Audit trail</h1>
        <p class="cms-desc">
          Every important action: who did it, what changed, and whether it was allowed. Records can't be edited or
          removed; the chain check proves it.
        </p>
      </div>
      <div class="cms-actions">
        <button type="button" class="btn btn-secondary" :disabled="!!exporting" @click="exportAs('csv')"><Download :size="16" /> {{ exporting === 'csv' ? 'Exporting…' : 'CSV' }}</button>
        <button type="button" class="btn btn-secondary" :disabled="!!exporting" @click="exportAs('json')"><Download :size="16" /> {{ exporting === 'json' ? 'Exporting…' : 'JSON' }}</button>
      </div>
    </div>

    <!-- chain status -->
    <section v-if="chain" class="cms-card audit-chain" :class="{ bad: report && !report.check.intact }">
      <component :is="report && !report.check.intact ? ShieldAlert : ShieldCheck" :size="22" class="audit-chain-icon" />
      <div class="audit-chain-text">
        <strong v-if="report && !report.check.intact">The chain is broken at record {{ report.check.brokenAtSequence }}: {{ report.check.problem }}</strong>
        <strong v-else-if="report">Checked {{ report.check.checked.toLocaleString() }} records: none was changed or removed.</strong>
        <strong v-else>{{ chain.sealedCount.toLocaleString() }} records sealed{{ chain.unsealedCount ? `, ${chain.unsealedCount} waiting` : '' }}</strong>
        <span class="cms-muted">
          {{ chain.keyed ? 'Sealed with a secret key.' : 'Sealed without a secret key (set Audit:ChainKey to stop anyone with database access from re-sealing).' }}
          {{ chain.databaseGuard ? 'The database refuses edits and deletes.' : 'This database has no edit guard (PostgreSQL adds one).' }}
          <template v-if="report && report.check.sealedWithOtherKey"> {{ report.check.sealedWithOtherKey }} older records were sealed with a previous key.</template>
        </span>
        <button v-if="report && !report.check.intact && report.check.brokenAuditLogId" type="button" class="btn btn-ghost btn-sm" style="align-self: flex-start"
          @click="open({ id: report.check.brokenAuditLogId } as CmsAuditItem)">Open that record</button>
        <span v-if="verifyError" class="cms-error">{{ verifyError }}</span>
      </div>
      <button type="button" class="btn btn-secondary btn-sm" :disabled="verifying" @click="verify"><RefreshCw :size="15" :class="{ spin: verifying }" /> {{ verifying ? 'Checking…' : 'Check chain' }}</button>
    </section>

    <!-- filters -->
    <div class="cms-toolbar">
      <div style="position: relative; flex: 1; min-width: 12rem; max-width: 22rem">
        <Search :size="15" style="position: absolute; left: 0.75rem; top: 50%; transform: translateY(-50%); color: var(--muted-foreground)" />
        <input v-model="filters.q" class="form-input" style="padding-left: 2.25rem" placeholder="Search e-mail, action or record" aria-label="Search the audit trail" />
      </div>
      <select v-model="filters.action" class="form-input cms-select" style="width: auto" aria-label="Kind of action">
        <option v-for="g in actionGroups" :key="g.value" :value="g.value">{{ g.label }}</option>
      </select>
      <button type="button" class="btn btn-secondary btn-sm" :aria-expanded="showFilters" @click="showFilters = !showFilters">
        <Filter :size="15" /> Filters<span v-if="activeFilters" class="cms-badge">{{ activeFilters }}</span>
      </button>
      <button v-if="activeFilters || filters.q || filters.action" type="button" class="btn btn-ghost btn-sm" @click="clearFilters"><X :size="15" /> Clear</button>
    </div>
    <div v-if="showFilters" class="cms-card cms-form audit-filters">
      <div class="cms-field">
        <label class="cms-label" for="af-actor">Done by</label>
        <select id="af-actor" v-model="filters.actorType" class="form-input cms-select">
          <option value="">Anyone</option>
          <option v-for="(label, key) in cmsActorLabels" :key="key" :value="key">{{ label }}</option>
        </select>
      </div>
      <div class="cms-field">
        <label class="cms-label" for="af-outcome">Result</label>
        <select id="af-outcome" v-model="filters.outcome" class="form-input cms-select">
          <option value="">Any</option>
          <option value="success">Done</option>
          <option value="denied">Refused</option>
          <option value="failed">Failed</option>
        </select>
      </div>
      <div class="cms-field">
        <label class="cms-label" for="af-from">From</label>
        <input id="af-from" v-model="filters.from" type="date" class="form-input" />
      </div>
      <div class="cms-field">
        <label class="cms-label" for="af-to">Until</label>
        <input id="af-to" v-model="filters.to" type="date" class="form-input" />
      </div>
      <div class="cms-field">
        <label class="cms-label" for="af-entity">Record id</label>
        <input id="af-entity" v-model="filters.entityId" class="form-input cms-mono" placeholder="Any" />
      </div>
      <div class="cms-field">
        <label class="cms-label" for="af-approval">Approval id</label>
        <input id="af-approval" v-model="filters.approvalId" class="form-input cms-mono" placeholder="Any" />
      </div>
    </div>

    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-else-if="loading && !items.length" class="cms-muted">Loading…</p>
    <div v-else class="cms-table-wrap">
      <table class="cms-table">
        <thead>
          <tr><th>When</th><th>Who</th><th>Action</th><th>Record</th><th>Result</th><th /></tr>
        </thead>
        <tbody>
          <tr v-for="i in items" :key="i.id" class="audit-row" tabindex="0" @click="open(i)" @keydown.enter="open(i)">
            <td>{{ cmsDate(i.timestampUtc) }}</td>
            <td>
              <span>{{ i.userEmail || cmsActorLabels[i.actorType] || i.actorType }}</span>
              <span v-if="i.actorType !== 'user'" class="cms-badge" style="margin-left: 0.375rem">{{ cmsActorLabels[i.actorType] ?? i.actorType }}</span>
            </td>
            <td class="cms-mono">{{ i.action }}</td>
            <td><span class="cms-muted">{{ i.entityName }}</span> <span class="cms-mono">{{ short(i.entityId) }}</span></td>
            <td>
              <span class="cms-badge" :class="outcomeClass(i.outcome)">{{ i.outcome === 'success' ? 'Done' : i.outcome === 'denied' ? 'Refused' : i.outcome === 'failed' ? 'Failed' : i.outcome }}</span>
              <Link2 v-if="i.approvalId" :size="14" class="cms-muted" style="margin-left: 0.25rem; vertical-align: -2px" aria-label="Approved request" />
            </td>
            <td class="cms-muted" style="text-align: right">{{ i.sequence ? `#${i.sequence}` : 'not sealed yet' }}</td>
          </tr>
          <tr v-if="!items.length"><td colspan="6" class="cms-muted">Nothing matches these filters.</td></tr>
        </tbody>
      </table>
    </div>
    <div v-if="total > pageSize" class="cms-toolbar" style="justify-content: space-between">
      <span class="cms-muted">{{ total.toLocaleString() }} records · page {{ page }} of {{ pages }}</span>
      <div class="cms-actions">
        <button type="button" class="btn btn-secondary btn-sm" :disabled="page <= 1" @click="go(page - 1)">Previous</button>
        <button type="button" class="btn btn-secondary btn-sm" :disabled="page >= pages" @click="go(page + 1)">Next</button>
      </div>
    </div>

    <!-- detail -->
    <AppModal :open="!!detail" :title="detail?.item.action ?? 'Audit record'" :description="detail?.item.timestampUtc ? cmsDate(detail.item.timestampUtc) : undefined" size="lg" @close="detail = null">
      <p v-if="detailError" class="cms-error">{{ detailError }}</p>
      <div v-else-if="detail" class="audit-detail">
        <dl class="audit-facts">
          <dt>Done by</dt>
          <dd>{{ detail.item.userEmail || '—' }} <span class="cms-badge">{{ cmsActorLabels[detail.item.actorType] ?? detail.item.actorType }}</span>
            <span v-if="detail.item.actorId" class="cms-muted cms-mono"> {{ detail.item.actorId }}</span></dd>
          <template v-if="detail.item.onBehalfOfUserId"><dt>On behalf of</dt><dd class="cms-mono">{{ detail.item.onBehalfOfUserId }}</dd></template>
          <dt>Record</dt>
          <dd>{{ detail.item.entityName }} <a v-if="detail.item.entityId" href="#" class="cms-mono" @click.prevent="showRelated('entityId', detail.item.entityId)">{{ detail.item.entityId }}</a></dd>
          <dt>Result</dt>
          <dd><span class="cms-badge" :class="outcomeClass(detail.item.outcome)">{{ detail.item.outcome }}</span></dd>
          <template v-if="detail.approval">
            <dt>Approval</dt>
            <dd>
              <a href="#" @click.prevent="showRelated('approvalId', detail.approval.id)">{{ detail.approval.title }}</a>
              <span class="cms-muted"> · asked by {{ detail.approval.requestedByEmail ?? '—' }}, {{ detail.approval.status }} by {{ detail.approval.decidedByEmail ?? '—' }}</span>
            </dd>
          </template>
          <template v-if="detail.item.ipAddress"><dt>From</dt><dd class="cms-mono">{{ detail.item.ipAddress }}</dd></template>
          <template v-if="detail.userAgent"><dt>Browser</dt><dd class="cms-muted" style="overflow-wrap: anywhere">{{ detail.userAgent }}</dd></template>
          <dt>Seal</dt>
          <dd class="cms-mono" style="overflow-wrap: anywhere">
            <template v-if="detail.hash">#{{ detail.item.sequence }} · {{ detail.hash.slice(0, 16) }}…</template>
            <span v-else class="cms-muted">Not sealed yet (within seconds).</span>
          </dd>
        </dl>
        <template v-if="detail.changes.length || detail.item.hasChanges">
          <h3 class="audit-sub">What changed</h3>
          <CmsDiffList :changes="detail.changes" empty="Before and after are the same." />
        </template>
        <template v-if="detail.details">
          <h3 class="audit-sub">Details</h3>
          <pre class="audit-json">{{ cmsPretty(detail.details) }}</pre>
        </template>
      </div>
      <template #footer>
        <button type="button" class="btn btn-secondary" @click="detail = null">Close</button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.audit-chain { display: flex; align-items: flex-start; gap: 0.75rem; }
.audit-chain-icon { color: var(--success); flex-shrink: 0; margin-top: 0.125rem; }
.audit-chain.bad .audit-chain-icon { color: var(--danger); }
.audit-chain.bad { border-color: var(--danger); }
.audit-chain-text { flex: 1; display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.875rem; min-width: 0; }
.audit-filters { display: grid; grid-template-columns: repeat(auto-fill, minmax(11rem, 1fr)); gap: 0.75rem; }
.audit-row { cursor: pointer; }
.audit-row:hover td, .audit-row:focus-visible td { background: var(--muted); }
.audit-detail { display: flex; flex-direction: column; gap: 1rem; font-size: 0.875rem; }
.audit-facts { display: grid; grid-template-columns: max-content 1fr; gap: 0.5rem 1rem; margin: 0; }
.audit-facts dt { color: var(--muted-foreground); }
.audit-facts dd { margin: 0; min-width: 0; }
.audit-sub { font-size: 0.8125rem; font-weight: 600; margin: 0; }
.audit-json { margin: 0; padding: 0.625rem; background: var(--muted); border-radius: var(--radius-md); font-family: var(--font-mono); font-size: 0.75rem; white-space: pre-wrap; overflow-wrap: anywhere; max-height: 16rem; overflow: auto; }
.spin { animation: spin 1s linear infinite; }
@keyframes spin { to { transform: rotate(360deg); } }
@media (max-width: 640px) {
  .audit-chain { flex-wrap: wrap; }
  .audit-facts { grid-template-columns: 1fr; gap: 0.125rem; }
  .audit-facts dd { margin-bottom: 0.5rem; }
}
</style>
