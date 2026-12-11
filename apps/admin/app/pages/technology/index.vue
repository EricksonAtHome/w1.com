<script setup lang="ts">
import { FileUp, Package, Plus, Search, ShieldCheck } from 'lucide-vue-next';
import type { SbomSnapshot, TechnologyAccess, TechnologyCatalog, TechnologyLicenceCheck, TechnologyProjectList } from '@arabicdiraco/sdk';

useHead({ title: 'Technology registry' });

const client = useArabicDiracoClient();
const route = useRoute();
const router = useRouter();

type Tab = 'projects' | 'sboms' | 'policy';
const tabs: Tab[] = ['projects', 'sboms', 'policy'];
const tabLabel: Record<Tab, string> = { projects: 'Projects', sboms: 'Software bills of materials', policy: 'Licence policy' };
const tab = ref<Tab>(tabs.includes(route.query.tab as Tab) ? (route.query.tab as Tab) : 'projects');
watch(tab, (t) => router.replace({ query: { ...route.query, tab: t === 'projects' ? undefined : t } }));

const catalog = ref<TechnologyCatalog | null>(null);
const access = ref<TechnologyAccess | null>(null);
const list = ref<TechnologyProjectList | null>(null);
const loading = ref(true);
const error = ref('');
const notice = ref('');
const filter = reactive({ q: '', classification: '', licenceClass: '', stage: '' });

let searchTimer: ReturnType<typeof setTimeout> | undefined;
async function loadProjects() {
  error.value = '';
  try {
    list.value = await client.technology.projects({ ...filter, q: filter.q.trim() });
  } catch (err) {
    error.value = errorMessage(err);
  }
}
watch(() => [filter.classification, filter.licenceClass, filter.stage], loadProjects);
watch(() => filter.q, () => {
  clearTimeout(searchTimer);
  searchTimer = setTimeout(loadProjects, 250);
});

const classLabel = (key: string) => catalog.value?.licenceClasses.find((c) => c.key === key)?.label ?? key;
const restricted = computed(() => {
  const by = list.value?.counts.byLicenceClass ?? {};
  return Object.entries(by).filter(([k]) => !['permissive', 'public_domain'].includes(k)).reduce((n, [, v]) => n + v, 0);
});

// ---- new project ----
const open = ref(false);
const saving = ref(false);
const keyTouched = ref(false);
const form = reactive({ name: '', key: '', repositoryUrl: '', category: 'other', method: 'library', licenceExpression: '', purpose: '', language: '' });
const formErrors = ref<Record<string, string>>({});
const formError = ref('');

watch(() => form.repositoryUrl, (url) => {
  const m = /github\.com\/([^/\s]+)\/([^/\s#?]+)/i.exec(url);
  if (!m) return;
  const repo = m[2]!.replace(/\.git$/i, '');
  if (!form.name.trim()) form.name = repo;
  if (!keyTouched.value) form.key = slugify(repo).slice(0, 64);
});
watch(() => form.name, (name) => {
  if (!keyTouched.value && !/github\.com/i.test(form.repositoryUrl)) form.key = slugify(name).slice(0, 64);
});

function openNew() {
  Object.assign(form, { name: '', key: '', repositoryUrl: '', category: 'other', method: 'library', licenceExpression: '', purpose: '', language: '' });
  keyTouched.value = false;
  formErrors.value = {};
  formError.value = '';
  open.value = true;
}

async function create() {
  saving.value = true;
  formErrors.value = {};
  formError.value = '';
  try {
    const p = await client.technology.createProject({
      key: form.key.trim(), name: form.name.trim(), repositoryUrl: form.repositoryUrl.trim(), category: form.category,
      method: form.method, licenceExpression: form.licenceExpression.trim(), purpose: form.purpose.trim(), language: form.language.trim() || undefined,
    });
    open.value = false;
    await navigateTo(`/technology/${p.key}`);
  } catch (err) {
    formErrors.value = cmsFieldErrors(err);
    formError.value = errorMessage(err);
  } finally {
    saving.value = false;
  }
}

// ---- SBOMs ----
const sboms = ref<SbomSnapshot[] | null>(null);
const sbomError = ref('');
const importing = ref(false);
const fileInput = ref<HTMLInputElement | null>(null);

async function loadSboms() {
  sbomError.value = '';
  try {
    sboms.value = await client.technology.sboms();
  } catch (err) {
    sbomError.value = errorMessage(err);
  }
}

async function importFile(e: Event) {
  const file = (e.target as HTMLInputElement).files?.[0];
  if (!file) return;
  importing.value = true;
  sbomError.value = '';
  notice.value = '';
  try {
    if (file.size > 15 * 1024 * 1024) throw new Error('The file is larger than 15 MB.');
    const snap = await client.technology.importSbom(await file.text(), file.name.replace(/\.(cdx\.)?json$/i, ''));
    notice.value = `${snap.name} imported: ${snap.componentCount} components, ${snap.allowedCount} allowed.`;
    await loadSboms();
    await navigateTo(`/technology/sbom/${snap.id}`);
  } catch (err) {
    sbomError.value = errorMessage(err);
  } finally {
    importing.value = false;
    if (fileInput.value) fileInput.value.value = '';
  }
}

watch(tab, (t) => {
  if (t === 'sboms' && !sboms.value) loadSboms();
});
const visibleTabs = computed(() => tabs.filter((t) => t !== 'sboms' || access.value?.canReadSbom));

// ---- licence check ----
const checkExpr = ref('');
const checkResult = ref<TechnologyLicenceCheck | null>(null);
const checkError = ref('');
async function runCheck() {
  checkError.value = '';
  checkResult.value = null;
  if (!checkExpr.value.trim()) return;
  try {
    checkResult.value = await client.technology.checkLicence(checkExpr.value.trim());
  } catch (err) {
    checkError.value = errorMessage(err);
  }
}

onMounted(async () => {
  loading.value = true;
  try {
    [catalog.value, access.value] = await Promise.all([client.technology.catalog(), client.technology.access()]);
    await loadProjects();
    if (tab.value === 'sboms') {
      if (access.value?.canReadSbom) await loadSboms();
      else tab.value = 'projects';
    }
    if (route.query.new && list.value?.canCreate) openNew();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
});
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">Technology registry</h1>
        <p class="cms-desc">
          Open-source projects DIRACO uses or studies, with their licence, repository health and integration stage.
          The licence policy decides what each licence allows; approval for integration is decided by someone else.
        </p>
      </div>
      <button v-if="list?.canCreate" type="button" class="btn btn-primary" @click="openNew"><Plus :size="16" /> New project</button>
    </div>

    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-if="notice" class="cms-success">{{ notice }}</p>
    <p v-if="loading" class="cms-muted">Loading…</p>

    <template v-else-if="list && catalog">
      <div class="cms-grid tr-stats">
        <StatCard title="Projects" :value="list.counts.total" />
        <StatCard title="Approved for integration" :value="list.counts.byClassification.approved_integration ?? 0" />
        <StatCard title="Need attention" :value="list.counts.attention" subtitle="Stale, archived or recent serious advisories" />
        <StatCard title="Restricted licences" :value="restricted" subtitle="Copyleft, source-available, commercial or unknown" />
      </div>

      <div class="cms-tabs" role="tablist" aria-label="Registry sections">
        <button v-for="t in visibleTabs" :key="t" type="button" role="tab" class="cms-tab" :class="{ active: tab === t }" :aria-selected="tab === t" @click="tab = t">
          {{ tabLabel[t] }}
        </button>
      </div>

      <!-- Projects -->
      <section v-if="tab === 'projects'" class="cms-page" style="gap: 0.75rem">
        <div class="cms-toolbar tr-filters">
          <div class="tr-search">
            <Search :size="15" />
            <input v-model="filter.q" class="form-input search-input" type="search" placeholder="Search name, purpose or repository" aria-label="Search projects" />
          </div>
          <select v-model="filter.classification" class="form-input cms-select" aria-label="Classification">
            <option value="">All classifications</option>
            <option v-for="c in catalog.classifications" :key="c" :value="c">{{ techClassificationLabel[c] ?? c }}</option>
          </select>
          <select v-model="filter.licenceClass" class="form-input cms-select" aria-label="Licence class">
            <option value="">All licences</option>
            <option v-for="c in catalog.licenceClasses" :key="c.key" :value="c.key">{{ c.label }}</option>
          </select>
          <select v-model="filter.stage" class="form-input cms-select" aria-label="Stage">
            <option value="">All stages</option>
            <option v-for="s in catalog.stages" :key="s" :value="s">{{ techStageLabel[s] ?? s }}</option>
          </select>
        </div>

        <div v-if="!list.items.length" class="cms-card cms-empty">
          <template v-if="filter.q || filter.classification || filter.licenceClass || filter.stage">
            <strong>No projects match</strong>
            <span>Change the search or filters.</span>
          </template>
          <template v-else>
            <strong>No projects yet</strong>
            <span>Add an open-source project you use or are considering, such as a GitHub repository. Its licence is checked against the policy straight away.</span>
            <button v-if="list.canCreate" type="button" class="btn btn-primary" @click="openNew"><Plus :size="16" /> New project</button>
          </template>
        </div>

        <div v-else class="tr-list">
          <NuxtLink v-for="p in list.items" :key="p.id" :to="`/technology/${p.key}`" class="cms-card tr-row">
            <div class="tr-row-main">
              <span class="cms-tile-icon"><Package :size="16" /></span>
              <div class="tr-row-text">
                <strong>{{ p.name }}</strong>
                <span class="cms-muted tr-purpose">{{ p.purpose }}</span>
              </div>
            </div>
            <div class="cms-chips tr-row-chips">
              <span class="cms-badge" :class="techClassificationBadge(p.classification)">{{ techClassificationLabel[p.classification] ?? p.classification }}</span>
              <span class="cms-badge">{{ techStageLabel[p.stage] ?? p.stage }}</span>
              <span class="cms-badge" :class="techLicenceBadge(p.licence)" :title="p.licence.reason">
                {{ p.licence.expression ?? 'No licence' }} · {{ techLicenceText(p.licence) }}
              </span>
              <span class="cms-badge" :class="techMaintenanceBadge(p.maintenanceStatus)">{{ techMaintenanceLabel[p.maintenanceStatus] ?? p.maintenanceStatus }}</span>
              <span v-if="p.securityStatus !== 'unknown'" class="cms-badge" :class="techSecurityBadge(p.securityStatus)">{{ techSecurityLabel[p.securityStatus] }}</span>
              <span v-if="p.pendingApprovals.length" class="cms-badge changed">Approval pending</span>
            </div>
          </NuxtLink>
        </div>
      </section>

      <!-- SBOMs -->
      <section v-else-if="tab === 'sboms'" class="cms-page" style="gap: 0.75rem">
        <p class="cms-muted">
          A software bill of materials lists every package a build ships, with its licence. CI makes one for each commit
          (CycloneDX JSON, the <span class="cms-mono">sbom-…</span> artifact); import it here to keep a record and check each licence against the policy.
        </p>
        <div v-if="access?.canImportSbom" class="cms-toolbar">
          <label class="btn btn-secondary btn-sm tr-file" :class="{ disabled: importing }">
            <FileUp :size="14" /> {{ importing ? 'Importing…' : 'Import CycloneDX JSON' }}
            <input ref="fileInput" type="file" accept=".json,application/json" :disabled="importing" @change="importFile" />
          </label>
        </div>
        <p v-if="sbomError" class="cms-error">{{ sbomError }}</p>
        <p v-if="!sboms && !sbomError" class="cms-muted">Loading…</p>
        <div v-else-if="sboms && !sboms.length" class="cms-card cms-empty">
          <strong>No SBOMs imported yet</strong>
          <span>Download the SBOM artifact from a CI run and import it.</span>
        </div>
        <div v-else-if="sboms" class="cms-table-wrap">
          <table class="cms-table tr-table">
            <thead><tr><th>Name</th><th>Commit</th><th class="tr-num">Components</th><th>Licences</th><th>Imported</th></tr></thead>
            <tbody>
              <tr v-for="s in sboms" :key="s.id" class="tr-click" tabindex="0" @click="navigateTo(`/technology/sbom/${s.id}`)" @keydown.enter="navigateTo(`/technology/sbom/${s.id}`)">
                <td><strong>{{ s.name }}</strong><span v-if="s.branch" class="cms-muted tr-sub">{{ s.branch }}</span></td>
                <td class="cms-mono">{{ s.commit ? s.commit.slice(0, 8) : '—' }}</td>
                <td class="tr-num">{{ s.componentCount }}</td>
                <td>
                  <div class="cms-chips">
                    <span class="cms-badge published">{{ s.allowedCount }} allowed</span>
                    <span v-if="s.reviewCount" class="cms-badge changed">{{ s.reviewCount }} review</span>
                    <span v-if="s.ownerCount" class="cms-badge changed">{{ s.ownerCount }} owner</span>
                    <span v-if="s.forbiddenCount" class="cms-badge danger">{{ s.forbiddenCount }} not allowed</span>
                  </div>
                </td>
                <td>{{ cmsDate(s.createdAtUtc) }}<span v-if="s.importedByEmail" class="cms-muted tr-sub">{{ s.importedByEmail }}</span></td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>

      <!-- Policy -->
      <section v-else class="cms-page" style="gap: 0.75rem">
        <p class="cms-muted">
          What each kind of licence allows, by how DIRACO would use the code. Policy version {{ catalog.policyVersion }}.
          The same policy file is used by the API and by the CI licence check.
        </p>
        <div class="cms-card tr-check">
          <form class="tr-check-form" @submit.prevent="runCheck">
            <label class="cms-label" for="tr-expr">Check a licence</label>
            <div class="tr-check-row">
              <input id="tr-expr" v-model="checkExpr" class="form-input cms-mono" placeholder="MIT OR Apache-2.0" maxlength="200" />
              <button type="submit" class="btn btn-secondary" :disabled="!checkExpr.trim()"><ShieldCheck :size="15" /> Check</button>
            </div>
            <span class="cms-hint">An SPDX expression, such as <span class="cms-mono">GPL-2.0-only WITH Classpath-exception-2.0</span>.</span>
          </form>
          <p v-if="checkError" class="cms-error">{{ checkError }}</p>
          <div v-if="checkResult" class="tr-check-result">
            <span><span class="cms-mono">{{ checkResult.expression || '(empty)' }}</span> is <strong>{{ checkResult.classLabel }}</strong></span>
            <div class="cms-chips">
              <span v-for="m in catalog.methods" :key="m" class="cms-badge" :class="techOutcomeBadge(checkResult.outcomes[m])">
                {{ techMethodShort[m] }}: {{ techOutcomeLabel[checkResult.outcomes[m]] }}
              </span>
            </div>
          </div>
        </div>
        <div class="cms-table-wrap">
          <table class="cms-table tr-table tr-policy">
            <thead><tr><th>Licence class</th><th v-for="m in catalog.methods" :key="m">{{ techMethodShort[m] }}</th></tr></thead>
            <tbody>
              <tr v-for="c in catalog.licenceClasses" :key="c.key">
                <td><strong>{{ c.label }}</strong><span v-if="list.counts.byLicenceClass[c.key]" class="cms-muted tr-sub">{{ list.counts.byLicenceClass[c.key] }} in the registry</span></td>
                <td v-for="m in catalog.methods" :key="m"><span class="cms-badge" :class="techOutcomeBadge(c.rules[m])">{{ techOutcomeLabel[c.rules[m]] }}</span></td>
              </tr>
            </tbody>
          </table>
        </div>
        <p class="cms-hint">
          Library: compiled or bundled into DIRACO. Service: runs on its own and is reached over the network. Tool: used
          to build or test, never shipped. Reference: only studied, no code used.
        </p>
      </section>
    </template>

    <AppModal :open="open" title="New project" description="Paste a GitHub address to fill in the name; inspect it afterwards for the licence, activity and advisories."
              :busy="saving" @close="open = false">
      <form id="tr-form" class="cms-form" @submit.prevent="create">
        <div class="cms-field w-full" :class="{ 'has-error': formErrors.repositoryUrl }">
          <label class="cms-label" for="tr-repo">Repository</label>
          <input id="tr-repo" v-model="form.repositoryUrl" class="form-input cms-mono" placeholder="https://github.com/owner/repo" autofocus />
          <span v-if="formErrors.repositoryUrl" class="cms-field-error">{{ formErrors.repositoryUrl }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.name }">
          <label class="cms-label" for="tr-name">Name<span class="req">*</span></label>
          <input id="tr-name" v-model="form.name" class="form-input" placeholder="Meilisearch" required />
          <span v-if="formErrors.name" class="cms-field-error">{{ formErrors.name }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.key }">
          <label class="cms-label" for="tr-key">Identifier<span class="req">*</span></label>
          <input id="tr-key" v-model="form.key" class="form-input cms-mono" placeholder="meilisearch" maxlength="64" @input="keyTouched = true" />
          <span class="cms-hint">Lowercase letters, digits, dots and hyphens. It can't be changed later.</span>
          <span v-if="formErrors.key" class="cms-field-error">{{ formErrors.key }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.method }">
          <label class="cms-label" for="tr-method">How it would be used</label>
          <select id="tr-method" v-model="form.method" class="form-input cms-select">
            <option v-for="m in catalog?.methods ?? []" :key="m" :value="m">{{ techMethodLabel[m] ?? m }}</option>
          </select>
          <span v-if="formErrors.method" class="cms-field-error">{{ formErrors.method }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.category }">
          <label class="cms-label" for="tr-cat">Category</label>
          <select id="tr-cat" v-model="form.category" class="form-input cms-select">
            <option v-for="c in catalog?.categories ?? []" :key="c" :value="c">{{ techCategoryLabel[c] ?? c }}</option>
          </select>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.licenceExpression }">
          <label class="cms-label" for="tr-lic">Licence</label>
          <input id="tr-lic" v-model="form.licenceExpression" class="form-input cms-mono" placeholder="MIT" maxlength="200" />
          <span class="cms-hint">Leave empty to take it from GitHub when you inspect.</span>
          <span v-if="formErrors.licenceExpression" class="cms-field-error">{{ formErrors.licenceExpression }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.language }">
          <label class="cms-label" for="tr-lang">Language</label>
          <input id="tr-lang" v-model="form.language" class="form-input" placeholder="Rust" maxlength="40" />
          <span v-if="formErrors.language" class="cms-field-error">{{ formErrors.language }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': formErrors.purpose }">
          <label class="cms-label" for="tr-purpose">Purpose<span class="req">*</span></label>
          <textarea id="tr-purpose" v-model="form.purpose" class="form-input" rows="2" maxlength="1000" placeholder="What problem it would solve for DIRACO" />
          <span v-if="formErrors.purpose" class="cms-field-error">{{ formErrors.purpose }}</span>
        </div>
        <p v-if="formError && !Object.keys(formErrors).length" class="cms-error w-full">{{ formError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="saving" @click="open = false">Cancel</button>
        <button type="submit" form="tr-form" class="btn btn-primary" :disabled="saving || !form.name.trim() || !form.key.trim() || !form.purpose.trim()">
          {{ saving ? 'Adding…' : 'Add project' }}
        </button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.tr-stats { grid-template-columns: repeat(auto-fit, minmax(min(100%, 11rem), 1fr)); }
.tr-filters { flex-wrap: wrap; }
.tr-filters .cms-select { width: auto; min-width: 0; flex: 1 1 10rem; }
.tr-search { position: relative; display: flex; align-items: center; flex: 2 1 14rem; min-width: 0; }
.tr-search svg { position: absolute; left: 0.75rem; color: var(--muted-foreground); pointer-events: none; }
.tr-search input { padding-left: 2.25rem; width: 100%; }
.tr-list { display: flex; flex-direction: column; gap: 0.5rem; }
.tr-row { display: flex; flex-direction: column; gap: 0.5rem; text-decoration: none; color: inherit; min-width: 0; }
.tr-row:hover, .tr-row:focus-visible { border-color: var(--primary); }
.tr-row-main { display: flex; align-items: flex-start; gap: 0.625rem; min-width: 0; }
.tr-row-text { display: flex; flex-direction: column; gap: 0.125rem; min-width: 0; }
.tr-purpose { font-size: 0.8125rem; display: -webkit-box; -webkit-line-clamp: 2; line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; overflow-wrap: anywhere; }
.tr-row-chips .cms-badge { max-width: 100%; overflow-wrap: anywhere; white-space: normal; }
.tr-table td { vertical-align: top; }
.tr-num { text-align: right; }
.tr-sub { display: block; font-size: 0.75rem; overflow-wrap: anywhere; }
.tr-click { cursor: pointer; }
.tr-click:hover td { background: var(--muted); }
.tr-file { position: relative; overflow: hidden; cursor: pointer; }
.tr-file.disabled { opacity: 0.6; pointer-events: none; }
.tr-file input { position: absolute; inset: 0; opacity: 0; cursor: pointer; }
.tr-check { display: flex; flex-direction: column; gap: 0.75rem; }
.tr-check-form { display: flex; flex-direction: column; gap: 0.375rem; }
.tr-check-row { display: flex; gap: 0.5rem; }
.tr-check-row input { flex: 1; min-width: 0; }
.tr-check-result { display: flex; flex-direction: column; gap: 0.5rem; overflow-wrap: anywhere; }
@media (max-width: 640px) {
  .cms-form > .w-half { grid-column: span 6; }
  .tr-check-row { flex-direction: column; }
}
</style>
