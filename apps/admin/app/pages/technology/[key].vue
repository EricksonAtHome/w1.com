<script setup lang="ts">
import { ExternalLink, Pencil, RefreshCw, Send, ShieldAlert, Trash2 } from 'lucide-vue-next';
import type { TechnologyAccess, TechnologyCatalog, TechnologyDecision, TechnologyProject, TechnologyProjectInput } from '@arabicdiraco/sdk';

const client = useArabicDiracoClient();
const route = useRoute();
const key = computed(() => String(route.params.key));

const project = ref<TechnologyProject | null>(null);
const history = ref<TechnologyDecision[]>([]);
const catalog = ref<TechnologyCatalog | null>(null);
const access = ref<TechnologyAccess | null>(null);
const loading = ref(true);
const error = ref('');
const notice = ref('');
const actionError = ref('');

useHead(() => ({ title: project.value ? `${project.value.name} · Technology registry` : 'Technology registry' }));

async function load() {
  error.value = '';
  try {
    const [p, h] = await Promise.all([client.technology.project(key.value), client.technology.history(key.value)]);
    project.value = p;
    history.value = h;
  } catch (err) {
    error.value = errorMessage(err);
  }
}

const p = computed(() => project.value);
const isApproved = computed(() => p.value?.classification === 'approved_integration');
const waiting = computed(() => (p.value?.pendingApprovals.length ?? 0) > 0);
const approveRequest = computed(() => p.value?.pendingApprovals.find((a) => a.operation === 'technology.approve'));
const licenceRequest = computed(() => p.value?.pendingApprovals.find((a) => a.operation === 'technology.licence.accept'));
const needsLicenceAcceptance = computed(() => p.value?.licence.outcome === 'owner' && !p.value.licence.accepted);
const canSendForApproval = computed(() =>
  !!p.value && !!access.value?.canSubmit && !isApproved.value && p.value.classification !== 'rejected' && !approveRequest.value);
const lifecycle = computed(() => catalog.value?.stages ?? []);
const stageIndex = computed(() => lifecycle.value.indexOf(p.value?.stage ?? ''));
const isGitHub = computed(() => /^https:\/\/github\.com\//i.test(p.value?.repositoryUrl ?? ''));

// ---- inspect ----
const inspecting = ref(false);
async function inspect() {
  if (!p.value) return;
  inspecting.value = true;
  actionError.value = '';
  notice.value = '';
  try {
    project.value = await client.technology.inspect(p.value.key);
    history.value = await client.technology.history(p.value.key);
    notice.value = 'Read the repository on GitHub.';
  } catch (err) {
    actionError.value = errorMessage(err);
  } finally {
    inspecting.value = false;
  }
}

// ---- edit ----
const editOpen = ref(false);
const saving = ref(false);
const formErrors = ref<Record<string, string>>({});
const formError = ref('');
const form = reactive({
  name: '', repositoryUrl: '', language: '', category: 'other', method: 'library', licenceExpression: '', licenceNotes: '', purpose: '',
  integrationLocation: '', version: '', dependencies: '', upgradePolicy: '', owner: '', decisionNotes: '', stage: '', classification: '', note: '',
});

const stageChoices = computed(() => {
  if (!p.value) return [];
  const all = lifecycle.value;
  const allowed = isApproved.value ? ['integration', 'testing', 'monitoring'] : all.slice(0, all.indexOf('approval'));
  return allowed.includes(p.value.stage) ? allowed : [p.value.stage, ...allowed];
});
const classificationChoices = computed(() => {
  const direct = ['evaluate', 'approved_reference', 'rejected'];
  return isApproved.value ? ['approved_integration', ...direct] : direct;
});

function openEdit() {
  const x = p.value;
  if (!x) return;
  Object.assign(form, {
    name: x.name, repositoryUrl: x.repositoryUrl ?? '', language: x.language ?? '', category: x.category, method: x.method,
    licenceExpression: x.licence.expression ?? '', licenceNotes: x.licenceNotes ?? '', purpose: x.purpose,
    integrationLocation: x.integrationLocation ?? '', version: x.version ?? '', dependencies: x.dependencies ?? '',
    upgradePolicy: x.upgradePolicy ?? '', owner: x.owner ?? '', decisionNotes: x.decisionNotes ?? '', stage: x.stage,
    classification: x.classification, note: '',
  });
  formErrors.value = {};
  formError.value = '';
  editOpen.value = true;
}

const resetsApproval = computed(() => isApproved.value && !!p.value &&
  (form.licenceExpression.trim() !== (p.value.licence.expression ?? '') || form.method !== p.value.method || form.classification !== 'approved_integration'));

async function save() {
  const x = p.value;
  if (!x) return;
  saving.value = true;
  formErrors.value = {};
  formError.value = '';
  const body: TechnologyProjectInput = {
    name: form.name.trim(), repositoryUrl: form.repositoryUrl.trim(), language: form.language.trim(), category: form.category, method: form.method,
    purpose: form.purpose.trim(), integrationLocation: form.integrationLocation.trim(), version: form.version.trim(),
    licenceNotes: form.licenceNotes.trim(), dependencies: form.dependencies.trim(), upgradePolicy: form.upgradePolicy.trim(), owner: form.owner.trim(),
    decisionNotes: form.decisionNotes.trim(), note: form.note.trim() || undefined,
  };
  if (form.licenceExpression.trim() !== (x.licence.expression ?? '')) body.licenceExpression = form.licenceExpression.trim();
  if (form.stage !== x.stage) body.stage = form.stage;
  if (form.classification !== x.classification) body.classification = form.classification;
  try {
    project.value = await client.technology.updateProject(x.key, body);
    history.value = await client.technology.history(x.key);
    editOpen.value = false;
    notice.value = 'Saved.';
  } catch (err) {
    formErrors.value = cmsFieldErrors(err);
    formError.value = errorMessage(err);
  } finally {
    saving.value = false;
  }
}

// ---- send for approval / licence acceptance ----
const askOpen = ref<'' | 'approve' | 'licence'>('');
const askReason = ref('');
const asking = ref(false);
const askError = ref('');
function openAsk(kind: 'approve' | 'licence') {
  askOpen.value = kind;
  askReason.value = '';
  askError.value = '';
}
async function ask() {
  const x = p.value;
  if (!x) return;
  asking.value = true;
  askError.value = '';
  try {
    if (askOpen.value === 'approve') await client.technology.submit(x.key, askReason.value.trim() || undefined);
    else await client.technology.requestLicenceAcceptance(x.key, askReason.value.trim());
    notice.value = askOpen.value === 'approve'
      ? 'Sent for approval. Someone else decides it under Approvals.'
      : 'Asked for licence acceptance. Two people decide it under Approvals.';
    askOpen.value = '';
    await load();
  } catch (err) {
    askError.value = errorMessage(err);
  } finally {
    asking.value = false;
  }
}

// ---- delete ----
const deleteOpen = ref(false);
async function remove() {
  if (!p.value) return;
  deleteOpen.value = false;
  actionError.value = '';
  try {
    await client.technology.deleteProject(p.value.key);
    await navigateTo('/technology');
  } catch (err) {
    actionError.value = errorMessage(err);
  }
}

const shortDate = (v?: string | null) => (v ? cmsDate(v, false) : '—');
function decisionText(d: TechnologyDecision) {
  if (d.kind === 'stage' && d.toStage) return `${techStageLabel[d.fromStage ?? ''] ?? d.fromStage ?? '—'} → ${techStageLabel[d.toStage] ?? d.toStage}`;
  if ((d.kind === 'classification' || d.kind === 'approval_reset') && d.toClassification)
    return `${techClassificationLabel[d.fromClassification ?? ''] ?? '—'} → ${techClassificationLabel[d.toClassification] ?? d.toClassification}`;
  return '';
}

onMounted(async () => {
  loading.value = true;
  try {
    [catalog.value, access.value] = await Promise.all([client.technology.catalog(), client.technology.access()]);
    await load();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
});
</script>

<template>
  <div class="cms-page">
    <div class="cms-crumbs"><NuxtLink to="/technology">Technology registry</NuxtLink><span>/</span></div>

    <p v-if="loading" class="cms-muted">Loading…</p>
    <p v-else-if="error" class="cms-error">{{ error }}</p>

    <template v-else-if="p && catalog">
      <div class="cms-head">
        <div class="td-title">
          <h1 class="cms-title">{{ p.name }}</h1>
          <p class="cms-desc">{{ p.purpose }}</p>
          <div class="cms-chips">
            <span class="cms-badge" :class="techClassificationBadge(p.classification)">{{ techClassificationLabel[p.classification] ?? p.classification }}</span>
            <span class="cms-badge">{{ techCategoryLabel[p.category] ?? p.category }}</span>
            <span class="cms-badge cms-mono">{{ p.key }}</span>
            <a v-if="p.repositoryUrl" :href="p.repositoryUrl" target="_blank" rel="noopener noreferrer" class="cms-badge td-repo">
              <WrapText :text="p.repositoryUrl.replace(/^https:\/\//, '')" after="/" /> <ExternalLink :size="12" />
            </a>
          </div>
        </div>
        <div class="cms-actions td-actions">
          <button v-if="access?.canUpdate && p.canInspect" type="button" class="btn btn-secondary" :disabled="inspecting" @click="inspect">
            <RefreshCw :size="15" :class="{ spin: inspecting }" /> {{ inspecting ? 'Inspecting…' : 'Inspect' }}
          </button>
          <button v-if="access?.canUpdate" type="button" class="btn btn-secondary" @click="openEdit"><Pencil :size="15" /> Edit</button>
          <button v-if="canSendForApproval" type="button" class="btn btn-primary" :disabled="p.blockers.length > 0"
                  :title="p.blockers.length ? 'Resolve the points below first' : undefined" @click="openAsk('approve')">
            <Send :size="15" /> Send for approval
          </button>
        </div>
      </div>

      <p v-if="notice" class="cms-success">{{ notice }}</p>
      <p v-if="actionError" class="cms-error">{{ actionError }}</p>

      <div v-if="waiting" class="cms-warning td-pending">
        <div v-for="a in p.pendingApprovals" :key="a.id">
          <strong>{{ a.operation === 'technology.approve' ? 'Waiting for approval for integration' : 'Waiting for licence acceptance' }}</strong>
          <span> · {{ a.approvalCount }} of {{ a.requiredApprovals }} {{ a.requiredApprovals === 1 ? 'approval' : 'approvals' }}</span>
          <span v-if="a.requestedByEmail"> · asked by {{ a.requestedByEmail }}</span>
        </div>
        <NuxtLink to="/security/approvals" class="btn btn-secondary btn-sm">Open approvals</NuxtLink>
      </div>

      <!-- Lifecycle -->
      <section class="cms-card td-card">
        <h2 class="td-h2">Integration lifecycle</h2>
        <ol class="td-steps">
          <li v-for="(s, i) in lifecycle" :key="s" :class="{ done: i < stageIndex, current: i === stageIndex }" :aria-current="i === stageIndex ? 'step' : undefined">
            <span class="td-dot" aria-hidden="true">{{ i + 1 }}</span>
            <span>{{ techStageLabel[s] ?? s }}</span>
          </li>
        </ol>
        <div v-if="!isApproved && p.classification !== 'rejected' && p.blockers.length" class="td-blockers">
          <strong>Before it can be sent for approval</strong>
          <ul><li v-for="b in p.blockers" :key="b">{{ b }}</li></ul>
        </div>
        <p v-else-if="isApproved" class="cms-muted">
          Approved for integration by {{ p.approvedByEmail ?? 'someone' }} on {{ shortDate(p.approvedAtUtc) }}.
          Changing the licence or how it is used withdraws the approval.
        </p>
        <p v-else-if="p.classification === 'rejected'" class="cms-muted">Rejected. Set the classification back to Needs evaluation to reconsider it.</p>
        <p v-else-if="!approveRequest" class="cms-muted">Ready to send for approval.</p>
      </section>

      <div class="cms-grid td-grid">
        <!-- Licence -->
        <section class="cms-card td-card">
          <h2 class="td-h2">Licence</h2>
          <div class="cms-chips">
            <span class="cms-badge cms-mono">{{ p.licence.expression ?? 'No licence found' }}</span>
            <span class="cms-badge" :class="techLicenceBadge(p.licence)">{{ techLicenceText(p.licence) }}</span>
          </div>
          <dl class="td-facts">
            <div><dt>Licence class</dt><dd>{{ p.licence.classLabel }}</dd></div>
            <div><dt>Used as</dt><dd>{{ techMethodLabel[p.method] ?? p.method }}</dd></div>
          </dl>
          <p class="td-reason">{{ p.licence.reason }}</p>
          <p v-if="p.licence.accepted" class="cms-muted td-small">Accepted by {{ p.licence.acceptedByEmail ?? 'the owner' }} on {{ shortDate(p.licence.acceptedAtUtc) }}.</p>
          <p v-if="p.licenceNotes" class="td-notes"><strong>Licence notes:</strong> {{ p.licenceNotes }}</p>
          <button v-if="needsLicenceAcceptance && access?.canSubmit && !licenceRequest" type="button" class="btn btn-secondary btn-sm td-start" @click="openAsk('licence')">
            <ShieldAlert :size="14" /> Ask the owner to accept
          </button>
        </section>

        <!-- Health -->
        <section class="cms-card td-card">
          <h2 class="td-h2">Repository health</h2>
          <div class="cms-chips">
            <span class="cms-badge" :class="techMaintenanceBadge(p.maintenanceStatus)">{{ techMaintenanceLabel[p.maintenanceStatus] ?? p.maintenanceStatus }}</span>
            <span class="cms-badge" :class="techSecurityBadge(p.securityStatus)">{{ techSecurityLabel[p.securityStatus] ?? p.securityStatus }}</span>
            <span v-if="p.isArchived" class="cms-badge danger">Archived on GitHub</span>
          </div>
          <dl class="td-facts">
            <div><dt>Last change</dt><dd>{{ shortDate(p.lastPushAtUtc) }}</dd></div>
            <div><dt>Latest release</dt><dd><span class="cms-mono">{{ p.latestRelease ?? '—' }}</span><span v-if="p.latestReleaseAtUtc" class="cms-muted"> · {{ shortDate(p.latestReleaseAtUtc) }}</span></dd></div>
            <div><dt>Stars</dt><dd>{{ p.stars?.toLocaleString() ?? '—' }}</dd></div>
            <div><dt>Inspected</dt><dd>{{ p.inspectedAtUtc ? cmsDate(p.inspectedAtUtc) : 'Never' }}</dd></div>
          </dl>
          <p v-if="!p.inspectedAtUtc && !p.canInspect" class="cms-muted td-small">
            {{ p.repositoryUrl ? 'Only GitHub repositories can be inspected; record the review in the decision notes.' : 'Add a repository address to inspect it.' }}
          </p>
          <div v-if="p.advisories.length" class="td-advisories">
            <strong>{{ p.advisoryCount }} published {{ p.advisoryCount === 1 ? 'advisory' : 'advisories' }}</strong>
            <ul>
              <li v-for="a in p.advisories.slice(0, 8)" :key="a.id">
                <span class="cms-badge" :class="techSeverityBadge(a.severity)">{{ a.severity }}</span>
                <a v-if="a.url" :href="a.url" target="_blank" rel="noopener noreferrer">{{ a.summary }}</a>
                <span v-else>{{ a.summary }}</span>
                <span class="cms-muted"> · {{ shortDate(a.publishedAtUtc) }}</span>
              </li>
            </ul>
            <a v-if="p.advisories.length > 8 && isGitHub" :href="`${p.repositoryUrl}/security/advisories`" target="_blank" rel="noopener noreferrer" class="td-small">
              All advisories on GitHub
            </a>
          </div>
        </section>

        <!-- Details -->
        <section class="cms-card td-card">
          <h2 class="td-h2">Integration details</h2>
          <dl class="td-facts td-facts-1">
            <div><dt>Language</dt><dd>{{ p.language || '—' }}</dd></div>
            <div><dt>Where it is used</dt><dd>{{ p.integrationLocation || '—' }}</dd></div>
            <div><dt>Version in use</dt><dd class="cms-mono">{{ p.version || '—' }}</dd></div>
            <div><dt>Dependencies</dt><dd>{{ p.dependencies || '—' }}</dd></div>
            <div><dt>Upgrade policy</dt><dd>{{ p.upgradePolicy || '—' }}</dd></div>
            <div><dt>Owner</dt><dd>{{ p.owner || '—' }}</dd></div>
          </dl>
          <p v-if="p.decisionNotes" class="td-notes"><strong>Decision notes:</strong> {{ p.decisionNotes }}</p>
        </section>
      </div>

      <!-- History -->
      <section class="cms-card td-card">
        <h2 class="td-h2">History</h2>
        <p v-if="!history.length" class="cms-muted">No decisions yet.</p>
        <ol v-else class="td-history">
          <li v-for="d in history" :key="d.id">
            <div class="td-history-head">
              <strong>{{ techDecisionLabel[d.kind] ?? d.kind }}</strong>
              <span v-if="decisionText(d)" class="cms-muted">{{ decisionText(d) }}</span>
            </div>
            <p v-if="d.note" class="td-history-note">{{ d.note }}</p>
            <span class="cms-muted td-small">
              {{ cmsDate(d.createdAtUtc) }} · {{ d.actorEmail ?? cmsActorLabels[d.actorType] ?? d.actorType }}
              <template v-if="d.approvalId"> · <NuxtLink to="/security/approvals">approval request</NuxtLink></template>
            </span>
          </li>
        </ol>
        <p class="cms-hint">The history is a permanent record: the database refuses to change or delete it.</p>
      </section>

      <div v-if="access?.canDelete" class="td-danger">
        <button type="button" class="btn btn-ghost btn-sm td-delete" @click="deleteOpen = true"><Trash2 :size="14" /> Remove from the registry</button>
      </div>
    </template>

    <!-- Edit -->
    <AppModal :open="editOpen" :title="`Edit ${p?.name ?? ''}`" size="lg" :busy="saving" @close="editOpen = false">
      <form id="td-form" class="cms-form" @submit.prevent="save">
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.name }">
          <label class="cms-label" for="td-name">Name<span class="req">*</span></label>
          <input id="td-name" v-model="form.name" class="form-input" required />
          <span v-if="formErrors.name" class="cms-field-error">{{ formErrors.name }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.repositoryUrl }">
          <label class="cms-label" for="td-repo">Repository</label>
          <input id="td-repo" v-model="form.repositoryUrl" class="form-input cms-mono" placeholder="https://github.com/owner/repo" />
          <span v-if="formErrors.repositoryUrl" class="cms-field-error">{{ formErrors.repositoryUrl }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.stage }">
          <label class="cms-label" for="td-stage">Stage</label>
          <select id="td-stage" v-model="form.stage" class="form-input cms-select" :disabled="p?.stage === 'approval'">
            <option v-for="s in stageChoices" :key="s" :value="s">{{ techStageLabel[s] ?? s }}</option>
          </select>
          <span v-if="p?.stage === 'approval'" class="cms-hint">It waits here until the approval request is decided.</span>
          <span v-if="formErrors.stage" class="cms-field-error">{{ formErrors.stage }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.classification }">
          <label class="cms-label" for="td-class">Classification</label>
          <select id="td-class" v-model="form.classification" class="form-input cms-select">
            <option v-for="c in classificationChoices" :key="c" :value="c">{{ techClassificationLabel[c] ?? c }}</option>
          </select>
          <span v-if="!isApproved" class="cms-hint">Approval for integration comes only from an approval request.</span>
          <span v-if="formErrors.classification" class="cms-field-error">{{ formErrors.classification }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.method }">
          <label class="cms-label" for="td-method">How it is used</label>
          <select id="td-method" v-model="form.method" class="form-input cms-select">
            <option v-for="m in catalog?.methods ?? []" :key="m" :value="m">{{ techMethodLabel[m] ?? m }}</option>
          </select>
          <span v-if="formErrors.method" class="cms-field-error">{{ formErrors.method }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.licenceExpression }">
          <label class="cms-label" for="td-lic">Licence</label>
          <input id="td-lic" v-model="form.licenceExpression" class="form-input cms-mono" maxlength="200" placeholder="MIT" />
          <span v-if="formErrors.licenceExpression" class="cms-field-error">{{ formErrors.licenceExpression }}</span>
        </div>
        <div v-if="resetsApproval" class="cms-warning w-full"><span>Saving this withdraws the approval for integration; it has to be approved again.</span></div>
        <div class="cms-field w-full" :class="{ 'has-error': formErrors.purpose }">
          <label class="cms-label" for="td-purpose">Purpose<span class="req">*</span></label>
          <textarea id="td-purpose" v-model="form.purpose" class="form-input" rows="2" maxlength="1000" />
          <span v-if="formErrors.purpose" class="cms-field-error">{{ formErrors.purpose }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': formErrors.licenceNotes }">
          <label class="cms-label" for="td-licnotes">Licence notes</label>
          <textarea id="td-licnotes" v-model="form.licenceNotes" class="form-input" rows="2" maxlength="1000"
                    placeholder="For licences that need review: what the obligations are and how DIRACO meets them" />
          <span v-if="formErrors.licenceNotes" class="cms-field-error">{{ formErrors.licenceNotes }}</span>
        </div>
        <div class="cms-field w-third" :class="{ 'has-error': formErrors.category }">
          <label class="cms-label" for="td-cat">Category</label>
          <select id="td-cat" v-model="form.category" class="form-input cms-select">
            <option v-for="c in catalog?.categories ?? []" :key="c" :value="c">{{ techCategoryLabel[c] ?? c }}</option>
          </select>
        </div>
        <div class="cms-field w-third" :class="{ 'has-error': formErrors.language }">
          <label class="cms-label" for="td-lang">Language</label>
          <input id="td-lang" v-model="form.language" class="form-input" maxlength="40" />
          <span v-if="formErrors.language" class="cms-field-error">{{ formErrors.language }}</span>
        </div>
        <div class="cms-field w-third" :class="{ 'has-error': formErrors.version }">
          <label class="cms-label" for="td-ver">Version in use</label>
          <input id="td-ver" v-model="form.version" class="form-input cms-mono" maxlength="64" />
          <span v-if="formErrors.version" class="cms-field-error">{{ formErrors.version }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.integrationLocation }">
          <label class="cms-label" for="td-loc">Where it is used</label>
          <input id="td-loc" v-model="form.integrationLocation" class="form-input" maxlength="300" placeholder="apps/web, search service" />
          <span v-if="formErrors.integrationLocation" class="cms-field-error">{{ formErrors.integrationLocation }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.owner }">
          <label class="cms-label" for="td-owner">Owner</label>
          <input id="td-owner" v-model="form.owner" class="form-input" maxlength="120" placeholder="Technology team" />
          <span v-if="formErrors.owner" class="cms-field-error">{{ formErrors.owner }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.dependencies }">
          <label class="cms-label" for="td-deps">Dependencies</label>
          <textarea id="td-deps" v-model="form.dependencies" class="form-input" rows="2" maxlength="1000" />
          <span v-if="formErrors.dependencies" class="cms-field-error">{{ formErrors.dependencies }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.upgradePolicy }">
          <label class="cms-label" for="td-upgrade">Upgrade policy</label>
          <textarea id="td-upgrade" v-model="form.upgradePolicy" class="form-input" rows="2" maxlength="500" placeholder="Pinned; patch releases monthly" />
          <span v-if="formErrors.upgradePolicy" class="cms-field-error">{{ formErrors.upgradePolicy }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': formErrors.decisionNotes }">
          <label class="cms-label" for="td-decision">Decision notes</label>
          <textarea id="td-decision" v-model="form.decisionNotes" class="form-input" rows="3" maxlength="2000"
                    placeholder="Why it fits, alternatives considered, the security review of advisories" />
          <span v-if="formErrors.decisionNotes" class="cms-field-error">{{ formErrors.decisionNotes }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': formErrors.note }">
          <label class="cms-label" for="td-note">Note for the history</label>
          <input id="td-note" v-model="form.note" class="form-input" maxlength="500" placeholder="Why this changes" />
          <span v-if="formErrors.note" class="cms-field-error">{{ formErrors.note }}</span>
        </div>
        <p v-if="formError && !Object.keys(formErrors).length" class="cms-error w-full">{{ formError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="saving" @click="editOpen = false">Cancel</button>
        <button type="submit" form="td-form" class="btn btn-primary" :disabled="saving || !form.name.trim() || !form.purpose.trim()">{{ saving ? 'Saving…' : 'Save' }}</button>
      </template>
    </AppModal>

    <!-- Ask -->
    <AppModal :open="!!askOpen" :title="askOpen === 'approve' ? 'Send for approval' : 'Ask the owner to accept the licence'"
              :description="askOpen === 'approve'
                ? 'Someone other than you approves it for integration. You can follow it under Approvals.'
                : 'This is a critical decision: two people other than you have to approve it.'"
              size="sm" :busy="asking" @close="askOpen = ''">
      <form id="td-ask" class="cms-form" @submit.prevent="ask">
        <div class="cms-field w-full">
          <label class="cms-label" for="td-reason">Reason<span v-if="askOpen === 'licence'" class="req">*</span></label>
          <textarea id="td-reason" v-model="askReason" class="form-input" rows="3" maxlength="1000"
                    :placeholder="askOpen === 'approve' ? 'What it will be used for' : 'Why the obligations of this licence are acceptable for this use'" />
        </div>
        <p v-if="askError" class="cms-error w-full">{{ askError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="asking" @click="askOpen = ''">Cancel</button>
        <button type="submit" form="td-ask" class="btn btn-primary" :disabled="asking || (askOpen === 'licence' && askReason.trim().length < 10)">
          {{ asking ? 'Sending…' : 'Send' }}
        </button>
      </template>
    </AppModal>

    <ConfirmDialog :is-open="deleteOpen" title="Remove from the registry?" danger confirm-label="Remove"
                   :message="`${p?.name ?? ''} is removed from the list. Its history stays as a record, and its identifier can't be used again.`"
                   @confirm="remove" @cancel="deleteOpen = false" />
  </div>
</template>

<style scoped>
.td-title { min-width: 0; display: flex; flex-direction: column; gap: 0.5rem; }
.td-title .cms-desc { overflow-wrap: anywhere; }
.td-repo { text-decoration: none; display: inline-flex; align-items: center; gap: 0.25rem; max-width: 100%; }
.td-actions { flex-wrap: wrap; }
.td-card { display: flex; flex-direction: column; gap: 0.625rem; min-width: 0; }
.td-h2 { font-size: 0.9375rem; font-weight: 600; margin: 0; }
.td-grid { grid-template-columns: repeat(auto-fit, minmax(min(100%, 18rem), 1fr)); align-items: start; }
.td-pending { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.5rem; }
.td-steps { list-style: none; margin: 0; padding: 0; display: flex; flex-wrap: wrap; gap: 0.375rem 1rem; }
.td-steps li { display: flex; align-items: center; gap: 0.375rem; font-size: 0.8125rem; color: var(--muted-foreground); }
.td-dot { width: 1.375rem; height: 1.375rem; border-radius: 999px; display: inline-grid; place-items: center; font-size: 0.6875rem; background: var(--muted); }
.td-steps li.done { color: var(--foreground); }
.td-steps li.done .td-dot { background: color-mix(in srgb, var(--primary) 18%, transparent); color: var(--primary); }
.td-steps li.current { color: var(--foreground); font-weight: 600; }
.td-steps li.current .td-dot { background: var(--primary); color: var(--primary-foreground); }
.td-blockers { font-size: 0.8125rem; display: flex; flex-direction: column; gap: 0.25rem; }
.td-blockers ul { margin: 0; padding-left: 1.125rem; display: flex; flex-direction: column; gap: 0.25rem; }
.td-facts { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 0.375rem 1rem; margin: 0; font-size: 0.8125rem; }
.td-facts-1 { grid-template-columns: minmax(0, 1fr); }
.td-facts dt { color: var(--muted-foreground); font-size: 0.75rem; }
.td-facts dd { margin: 0; overflow-wrap: anywhere; }
.td-reason, .td-notes { margin: 0; font-size: 0.8125rem; overflow-wrap: anywhere; }
.td-small { font-size: 0.75rem; margin: 0; }
.td-start { align-self: flex-start; }
.td-advisories { font-size: 0.8125rem; display: flex; flex-direction: column; gap: 0.375rem; }
.td-advisories ul { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 0.375rem; }
.td-advisories li { overflow-wrap: anywhere; }
.td-advisories .cms-badge { margin-right: 0.375rem; text-transform: capitalize; }
.td-history { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 0.75rem; }
.td-history li { border-left: 2px solid var(--border); padding-left: 0.75rem; display: flex; flex-direction: column; gap: 0.125rem; }
.td-history-head { display: flex; flex-wrap: wrap; gap: 0.25rem 0.5rem; font-size: 0.875rem; }
.td-history-note { margin: 0; font-size: 0.8125rem; overflow-wrap: anywhere; }
.td-danger { display: flex; justify-content: flex-end; }
.td-delete { color: var(--destructive); }
.spin { animation: td-spin 1s linear infinite; }
@keyframes td-spin { to { transform: rotate(360deg); } }
@media (max-width: 640px) {
  .cms-form > .w-half, .cms-form > .w-third { grid-column: span 6; }
  .td-actions .btn { flex: 1 1 auto; }
}
</style>
