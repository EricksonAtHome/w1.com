<script setup lang="ts">
import { Clock, Pencil, Plus, Search, Trash2, X } from 'lucide-vue-next';
import type { CmsDelegation, CmsFilter, CmsPermissionRule, CmsRole, CmsUserAccess } from '@arabicdiraco/sdk';

/** Roles, what each may do, and who has which role. The API checks every rule; this page only edits them. */
useHead({ title: 'Roles & permissions' });

const client = useArabicDiracoClient();
const { registry, load: loadRegistry, can } = useCmsRegistry();
const route = useRoute();
const router = useRouter();

type Tab = 'roles' | 'people' | 'delegations';
const tab = ref<Tab>((['people', 'delegations'] as const).find((t) => t === route.query.tab) ?? 'roles');
watch(tab, (t) => router.replace({ query: { ...route.query, tab: t === 'roles' ? undefined : t } }));

const roles = ref<CmsRole[]>([]);
const loading = ref(true);
const error = ref('');
const canManage = computed(() => can('security.roles', 'manage'));
const canReadRoles = computed(() => can('security.roles', 'read') || canManage.value);

async function loadRoles() {
  loading.value = true;
  error.value = '';
  try {
    roles.value = await client.cms.roles();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

const allActions = ['read', 'create', 'update', 'delete', 'publish', 'manage'];
const environments = ['Development', 'Staging', 'Production'];
const ops: { value: NonNullable<CmsFilter['op']>; label: string }[] = [
  { value: 'equals', label: 'is' },
  { value: 'not_equals', label: 'is not' },
  { value: 'in', label: 'is one of' },
  { value: 'contains', label: 'contains' },
  { value: 'gt', label: '>' },
  { value: 'lt', label: '<' },
  { value: 'exists', label: 'has a value' },
];

/** resources the editor offers: wildcards, the registry's resources and the user's collections */
const resourceOptions = computed(() => {
  const list = [
    { key: '*', label: 'Everything', actions: allActions },
    ...(registry.value?.resources ?? []).map((r) => ({ key: r.key, label: `${r.group} · ${r.label}`, actions: r.actions })),
  ];
  return list.filter((r, i) => list.findIndex((x) => x.key === r.key) === i);
});
const actionsFor = (resource: string) =>
  resourceOptions.value.find((r) => r.key === resource)?.actions ?? (resource.startsWith('collection:') ? ['read', 'create', 'update', 'delete', 'publish'] : allActions);
const resourceLabel = (key: string) => resourceOptions.value.find((r) => r.key === key)?.label ?? key;

function summary(role: CmsRole): string {
  if (role.permissions.all) return 'Everything';
  if (!role.permissions.rules.length) return 'Nothing yet';
  return role.permissions.rules
    .slice(0, 3)
    .map((r) => `${resourceLabel(r.resource)}: ${r.actions.join(', ')}${r.scope === 'own' ? ' (own)' : ''}${r.requireApproval?.length ? ` (${r.requireApproval.join(', ')} after approval)` : ''}`)
    .join(' · ') + (role.permissions.rules.length > 3 ? ` · +${role.permissions.rules.length - 3}` : '');
}

// ---- role editor ----
interface RuleForm {
  resource: string;
  actions: string[];
  scope: 'all' | 'own';
  environments: string[];
  conditions: { field: string; op: NonNullable<CmsFilter['op']>; value: string }[];
  denyRead: string;
  denyUpdate: string;
  requireApproval: string[];
}
const editorOpen = ref(false);
const editing = ref<CmsRole | null>(null);
const roleForm = reactive({ name: '', key: '', description: '', all: false, rules: [] as RuleForm[] });
const keyTouched = ref(false);
const roleErrors = ref<Record<string, string>>({});
const roleError = ref('');
const savingRole = ref(false);
const readonlyRole = computed(() => !!editing.value && !editing.value.editable);

watch(
  () => roleForm.name,
  (name) => {
    if (!editing.value && !keyTouched.value) roleForm.key = slugify(name);
  },
);

const valueText = (v: unknown) => (v === undefined || v === null ? '' : Array.isArray(v) ? v.join(', ') : String(v));
const parseValue = (op: string, raw: string): unknown => {
  if (op === 'exists') return raw.trim() !== 'false';
  if (op === 'in' || op === 'not_in') return raw.split(',').map((s) => s.trim()).filter(Boolean).map(scalar);
  return scalar(raw.trim());
};
const scalar = (s: string): unknown => (s === 'true' ? true : s === 'false' ? false : s !== '' && !Number.isNaN(Number(s)) && /^-?\d/.test(s) ? Number(s) : s);
const names = (s: string) => s.split(',').map((x) => x.trim()).filter(Boolean);

function toForm(rule: CmsPermissionRule): RuleForm {
  return {
    resource: rule.resource,
    actions: [...rule.actions],
    scope: rule.scope === 'own' ? 'own' : 'all',
    environments: [...(rule.environments ?? [])],
    conditions: (rule.conditions ?? []).map((c) => ({ field: c.field ?? '', op: c.op ?? 'equals', value: valueText(c.value) })),
    denyRead: (rule.denyRead ?? []).join(', '),
    denyUpdate: (rule.denyUpdate ?? []).join(', '),
    requireApproval: [...(rule.requireApproval ?? [])],
  };
}
/** Actions a rule can put behind approval: those it allows, of delete and publish. */
const approvable = (r: RuleForm) => ['delete', 'publish'].filter((a) => r.actions.includes(a) || r.actions.includes('*'));
function fromForm(r: RuleForm): CmsPermissionRule {
  const isRecords = r.resource.startsWith('collection:');
  return {
    resource: r.resource.trim(),
    actions: r.actions,
    scope: isRecords ? r.scope : 'all',
    environments: r.environments.length ? r.environments : null,
    conditions: isRecords && r.conditions.length
      ? r.conditions.filter((c) => c.field.trim()).map((c) => ({ field: c.field.trim(), op: c.op, value: parseValue(c.op, c.value) }))
      : null,
    denyRead: isRecords && names(r.denyRead).length ? names(r.denyRead) : null,
    denyUpdate: isRecords && names(r.denyUpdate).length ? names(r.denyUpdate) : null,
    requireApproval: r.requireApproval.filter((a) => approvable(r).includes(a)).length
      ? r.requireApproval.filter((a) => approvable(r).includes(a))
      : null,
  };
}

function openRole(role: CmsRole | null) {
  editing.value = role;
  keyTouched.value = !!role;
  roleErrors.value = {};
  roleError.value = '';
  Object.assign(roleForm, {
    name: role?.name ?? '',
    key: role?.key ?? '',
    description: role?.description ?? '',
    all: !!role?.permissions.all,
    rules: (role?.permissions.rules ?? []).map(toForm),
  });
  if (!role) roleForm.rules = [{ resource: 'collection:*', actions: ['read'], scope: 'all', environments: [], conditions: [], denyRead: '', denyUpdate: '', requireApproval: [] }];
  editorOpen.value = true;
}
function addRule() {
  roleForm.rules.push({ resource: '', actions: ['read'], scope: 'all', environments: [], conditions: [], denyRead: '', denyUpdate: '', requireApproval: [] });
}
function toggle(list: string[], value: string) {
  const i = list.indexOf(value);
  if (i >= 0) list.splice(i, 1);
  else list.push(value);
}

async function saveRole() {
  savingRole.value = true;
  roleErrors.value = {};
  roleError.value = '';
  try {
    const body = {
      key: editing.value ? undefined : roleForm.key.trim() || undefined,
      name: roleForm.name.trim(),
      description: roleForm.description.trim() || null,
      permissions: { all: editing.value?.permissions.all ?? false, rules: roleForm.rules.map(fromForm) },
    };
    if (editing.value) await client.cms.updateRole(editing.value.id, body);
    else await client.cms.createRole(body);
    editorOpen.value = false;
    await Promise.all([loadRoles(), loadRegistry(true)]);
  } catch (err) {
    roleErrors.value = cmsFieldErrors(err);
    roleError.value = errorMessage(err);
  } finally {
    savingRole.value = false;
  }
}

const deletingRole = ref<CmsRole | null>(null);
async function deleteRole() {
  const role = deletingRole.value;
  deletingRole.value = null;
  if (!role) return;
  try {
    await client.cms.deleteRole(role.id);
    await loadRoles();
  } catch (err) {
    error.value = errorMessage(err);
  }
}

const otherRoleErrors = computed(() =>
  Object.entries(roleErrors.value).filter(([k]) => !['name', 'key'].includes(k) && !/^(permissions\.)?rules\.\d/.test(k)).map(([, v]) => v),
);
const ruleErrors = (i: number) =>
  Object.entries(roleErrors.value).filter(([k]) => k.startsWith(`rules.${i}`) || k.startsWith(`permissions.rules.${i}`)).map(([, v]) => v);

// ---- people ----
const users = ref<CmsUserAccess[]>([]);
const usersLoading = ref(false);
const usersError = ref('');
const q = ref('');
let searchTimer: ReturnType<typeof setTimeout> | undefined;

async function loadUsers() {
  usersLoading.value = true;
  usersError.value = '';
  try {
    users.value = await client.cms.accessUsers(q.value.trim() || undefined);
  } catch (err) {
    usersError.value = errorMessage(err);
  } finally {
    usersLoading.value = false;
  }
}
watch(q, () => {
  clearTimeout(searchTimer);
  searchTimer = setTimeout(loadUsers, 250);
});
watch(tab, (t) => {
  if (t === 'people' && !users.value.length) loadUsers();
});

const roleName = (key: string) => roles.value.find((r) => r.key === key)?.name ?? key;
const assigning = ref<CmsUserAccess | null>(null);
const assignRoles = ref<string[]>([]);
/** role key → last day (yyyy-mm-dd) for temporary roles; empty means permanent */
const assignUntil = reactive<Record<string, string>>({});
const assignReason = ref('');
const assignError = ref('');
const assignSaving = ref(false);
const today = cmsDateInput(0);
const latestDay = cmsDateInput(365);

const toDateInput = (iso: string) => {
  const d = new Date(iso);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
};
const assignment = (u: CmsUserAccess, key: string) => u.assignments?.find((a) => a.role === key);

function openAssign(u: CmsUserAccess) {
  assigning.value = u;
  const explicit = u.assignments?.length ? u.assignments.map((a) => a.role) : u.explicit ? [...u.roles] : [];
  assignRoles.value = [...new Set(explicit)];
  for (const k of Object.keys(assignUntil)) delete assignUntil[k];
  for (const a of u.assignments ?? []) if (a.expiresAtUtc) assignUntil[a.role] = toDateInput(a.expiresAtUtc);
  assignReason.value = '';
  assignError.value = '';
}
async function saveAssign(useDefault = false) {
  if (!assigning.value) return;
  assignSaving.value = true;
  assignError.value = '';
  try {
    const roles = useDefault ? [] : assignRoles.value;
    const expiresAt: Record<string, string | null> = {};
    for (const k of roles) if (assignUntil[k]) expiresAt[k] = cmsEndOfDay(assignUntil[k]!);
    const updated = await client.cms.setUserRoles(assigning.value.userId, roles, {
      expiresAt: Object.keys(expiresAt).length ? expiresAt : undefined,
      reason: assignReason.value.trim() || null,
    });
    users.value = users.value.map((u) => (u.userId === updated.userId ? updated : u));
    assigning.value = null;
    await loadRoles();
  } catch (err) {
    assignError.value = errorMessage(err);
  } finally {
    assignSaving.value = false;
  }
}

// ---- delegations ----
const canDelegate = computed(() => can('security.delegations', 'create'));
const canSeeAllDelegations = computed(() => can('security.delegations', 'read'));
const delegations = ref<CmsDelegation[]>([]);
const delegationsLoading = ref(false);
const delegationsError = ref('');
const delegationScope = ref<'mine' | 'all'>('mine');

async function loadDelegations() {
  delegationsLoading.value = true;
  delegationsError.value = '';
  try {
    delegations.value = await client.cms.delegations(delegationScope.value);
  } catch (err) {
    delegationsError.value = errorMessage(err);
  } finally {
    delegationsLoading.value = false;
  }
}
watch(delegationScope, loadDelegations);
watch(tab, (t) => {
  if (t === 'delegations' && !delegations.value.length) loadDelegations();
});

const lendOpen = ref(false);
const lendQuery = ref('');
const lendCandidates = ref<CmsUserAccess[]>([]);
const lendPerson = ref<CmsUserAccess | null>(null);
const lendForm = reactive({ resource: '', actions: ['read'] as string[], until: cmsDateInput(7), reason: '' });
const lendErrors = ref<Record<string, string>>({});
const lendError = ref('');
const lendSaving = ref(false);
let lendTimer: ReturnType<typeof setTimeout> | undefined;

/** What the signed-in person may lend: their collections, with the actions they hold. */
const lendable = computed(() => [
  { key: 'collection:*', label: 'All collections', actions: ['read', 'create', 'update', 'delete', 'publish'] },
  ...(registry.value?.collections ?? []).map((c) => ({ key: `collection:${c.slug}`, label: c.pluralName, actions: c.allowedActions.filter((a) => a !== 'manage') })),
]);
const lendActions = computed(() => lendable.value.find((l) => l.key === lendForm.resource)?.actions ?? []);

function openLend() {
  lendPerson.value = null;
  lendQuery.value = '';
  lendCandidates.value = [];
  Object.assign(lendForm, { resource: lendable.value[1]?.key ?? 'collection:*', actions: ['read'], until: cmsDateInput(7), reason: '' });
  lendErrors.value = {};
  lendError.value = '';
  lendOpen.value = true;
}
watch(lendQuery, (value) => {
  clearTimeout(lendTimer);
  if (!value.trim() || lendPerson.value) return;
  lendTimer = setTimeout(async () => {
    try {
      lendCandidates.value = (await client.cms.accessUsers(value.trim())).slice(0, 6);
    } catch {
      lendCandidates.value = [];
    }
  }, 250);
});
async function lend() {
  if (!lendPerson.value) return;
  lendSaving.value = true;
  lendErrors.value = {};
  lendError.value = '';
  try {
    await client.cms.delegate({
      userId: lendPerson.value.userId,
      rules: [{ resource: lendForm.resource, actions: lendForm.actions }],
      expiresAt: cmsEndOfDay(lendForm.until),
      reason: lendForm.reason.trim(),
    });
    lendOpen.value = false;
    await loadDelegations();
  } catch (err) {
    lendErrors.value = cmsFieldErrors(err);
    lendError.value = errorMessage(err);
  } finally {
    lendSaving.value = false;
  }
}

const revoking = ref<CmsDelegation | null>(null);
async function revoke() {
  const d = revoking.value;
  revoking.value = null;
  if (!d) return;
  try {
    await client.cms.revokeDelegation(d.id);
    await loadDelegations();
  } catch (err) {
    delegationsError.value = errorMessage(err);
  }
}
const lentSummary = (d: CmsDelegation) => d.rules.map((r) => `${resourceLabel(r.resource)}: ${r.actions.join(', ')}`).join(' · ');
const delegationClass = (s: string) => (s === 'active' ? 'published' : s === 'scheduled' ? 'changed' : 'archived');

onMounted(async () => {
  await loadRegistry();
  // People who may only lend access see just the delegations tab.
  if (!canReadRoles.value) tab.value = 'delegations';
  else await loadRoles();
  if (tab.value === 'people') loadUsers();
  if (tab.value === 'delegations') loadDelegations();
  if (route.query.new && canManage.value) openRole(null);
});
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">{{ canReadRoles ? 'Roles &amp; permissions' : 'Delegations' }}</h1>
        <p class="cms-desc">
          A role is a set of rules: what someone may read, create, change, delete or publish. People can have several
          roles; they get everything their roles allow. The API checks these rules on every request.
        </p>
      </div>
      <button v-if="canManage && tab === 'roles'" type="button" class="btn btn-primary" @click="openRole(null)"><Plus :size="16" /> New role</button>
      <button v-if="canDelegate && tab === 'delegations'" type="button" class="btn btn-primary" @click="openLend"><Plus :size="16" /> Lend access</button>
    </div>

    <div class="cms-tabs" role="tablist">
      <button v-if="canReadRoles" type="button" role="tab" class="cms-tab" :class="{ active: tab === 'roles' }" :aria-selected="tab === 'roles'" @click="tab = 'roles'">
        Roles <span class="cms-count">{{ roles.length }}</span>
      </button>
      <button v-if="canReadRoles" type="button" role="tab" class="cms-tab" :class="{ active: tab === 'people' }" :aria-selected="tab === 'people'" @click="tab = 'people'">People</button>
      <button type="button" role="tab" class="cms-tab" :class="{ active: tab === 'delegations' }" :aria-selected="tab === 'delegations'" @click="tab = 'delegations'">Delegations</button>
    </div>

    <!-- roles -->
    <template v-if="tab === 'roles'">
      <p v-if="error" class="cms-error">{{ error }}</p>
      <p v-else-if="loading" class="cms-muted">Loading…</p>
      <div v-else class="cms-table-wrap">
        <table class="cms-table">
          <thead>
            <tr><th>Role</th><th>Allows</th><th>People</th><th /></tr>
          </thead>
          <tbody>
            <tr v-for="r in roles" :key="r.id">
              <td>
                <a href="#" @click.prevent="openRole(r)">{{ r.name }}</a>
                <span v-if="r.isSystem" class="cms-badge" style="margin-left: 0.375rem">built-in</span>
                <span class="cms-muted cms-mono" style="display: block">{{ r.key }}</span>
              </td>
              <td style="white-space: normal; max-width: 32rem; min-width: 14rem">
                <span class="cms-muted">{{ r.description }}</span>
                <span style="display: block">{{ summary(r) }}</span>
              </td>
              <td>{{ r.assignedUsers }}</td>
              <td style="text-align: right">
                <div class="cms-actions" style="justify-content: flex-end; flex-wrap: nowrap">
                  <button type="button" class="cms-icon-btn" :aria-label="`${r.editable ? 'Edit' : 'View'} ${r.name}`" @click="openRole(r)"><Pencil :size="15" /></button>
                  <button v-if="canManage && !r.isSystem && r.editable" type="button" class="cms-icon-btn" :aria-label="`Delete ${r.name}`" @click="deletingRole = r"><Trash2 :size="15" /></button>
                </div>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
    </template>

    <!-- people -->
    <template v-else-if="tab === 'people'">
      <div class="cms-toolbar">
        <div class="search-wrap" style="position: relative; flex: 1; max-width: 22rem">
          <Search :size="15" style="position: absolute; left: 0.75rem; top: 50%; transform: translateY(-50%); color: var(--muted-foreground)" />
          <input v-model="q" class="form-input search-input" style="padding-left: 2.25rem" placeholder="Find anyone by name or e-mail" aria-label="Find people" />
        </div>
        <span class="cms-muted">{{ q ? 'Search results' : 'Staff and people with a role' }}</span>
      </div>
      <p v-if="usersError" class="cms-error">{{ usersError }}</p>
      <p v-else-if="usersLoading && !users.length" class="cms-muted">Loading…</p>
      <div v-else class="cms-table-wrap">
        <table class="cms-table">
          <thead>
            <tr><th>Person</th><th>Account</th><th>Roles</th><th /></tr>
          </thead>
          <tbody>
            <tr v-for="u in users" :key="u.userId">
              <td>
                <strong style="font-weight: 500">{{ u.displayName }}</strong>
                <span class="cms-muted" style="display: block">{{ u.email }}</span>
              </td>
              <td>{{ u.accountRole }}</td>
              <td style="white-space: normal">
                <div class="cms-chips">
                  <span v-for="k in u.roles" :key="k" class="cms-badge">
                    {{ roleName(k) }}<template v-if="assignment(u, k)?.expiresAtUtc"><Clock :size="12" aria-hidden="true" /> until {{ cmsDate(assignment(u, k)!.expiresAtUtc, false) }}</template>
                  </span>
                  <span v-if="!u.roles.length" class="cms-muted">No access</span>
                  <span v-if="!u.explicit && u.roles.some((k) => !assignment(u, k))" class="cms-muted">(from account role)</span>
                </div>
              </td>
              <td style="text-align: right">
                <button v-if="canManage" type="button" class="btn btn-secondary btn-sm" @click="openAssign(u)">Change</button>
              </td>
            </tr>
            <tr v-if="!users.length"><td colspan="4" class="cms-muted">Nobody found.</td></tr>
          </tbody>
        </table>
      </div>
    </template>

    <!-- delegations -->
    <template v-else>
      <p class="cms-muted">
        Lend some of your own access to someone for a while, for example during a holiday. It ends by itself, and stops
        at once if you lose that access yourself.
      </p>
      <div v-if="canSeeAllDelegations" class="cms-toolbar">
        <select v-model="delegationScope" class="form-input cms-select" style="width: auto" aria-label="Which delegations">
          <option value="mine">Given or received by me</option>
          <option value="all">Everyone's</option>
        </select>
      </div>
      <p v-if="delegationsError" class="cms-error">{{ delegationsError }}</p>
      <p v-else-if="delegationsLoading && !delegations.length" class="cms-muted">Loading…</p>
      <div v-else class="cms-table-wrap">
        <table class="cms-table">
          <thead>
            <tr><th>From</th><th>To</th><th>Access</th><th>Until</th><th>Status</th><th /></tr>
          </thead>
          <tbody>
            <tr v-for="d in delegations" :key="d.id">
              <td>{{ d.grantedByEmail }}</td>
              <td>{{ d.userEmail }}</td>
              <td style="white-space: normal; min-width: 12rem">
                {{ lentSummary(d) }}
                <span class="cms-muted" style="display: block">{{ d.reason }}</span>
              </td>
              <td>{{ cmsDate(d.expiresAtUtc) }}</td>
              <td>
                <span class="cms-badge" :class="delegationClass(d.status)">{{ d.status }}</span>
                <span v-if="d.status === 'active' && !d.backedByDelegator" class="cms-badge danger" title="The person who lent it no longer has this access, so it counts for nothing">not backed</span>
              </td>
              <td style="text-align: right">
                <button v-if="d.canRevoke" type="button" class="btn btn-secondary btn-sm" @click="revoking = d">Revoke</button>
              </td>
            </tr>
            <tr v-if="!delegations.length"><td colspan="6" class="cms-muted">No delegations.</td></tr>
          </tbody>
        </table>
      </div>
    </template>

    <!-- role editor -->
    <AppModal
      :open="editorOpen"
      :title="editing ? (readonlyRole ? editing.name : `Edit ${editing.name}`) : 'New role'"
      :description="readonlyRole ? 'Your role cannot change this role.' : undefined"
      size="lg"
      :busy="savingRole"
      @close="editorOpen = false"
    >
      <form id="role-editor" class="cms-form" @submit.prevent="saveRole">
        <div class="cms-field w-half" :class="{ 'has-error': roleErrors.name }">
          <label class="cms-label" for="re-name">Name<span class="req">*</span></label>
          <input id="re-name" v-model="roleForm.name" class="form-input" :disabled="readonlyRole" placeholder="Product editor" />
          <span v-if="roleErrors.name" class="cms-field-error">{{ roleErrors.name }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': roleErrors.key }">
          <label class="cms-label" for="re-key">Key</label>
          <input id="re-key" v-model="roleForm.key" class="form-input cms-mono" :disabled="!!editing" @input="keyTouched = true" />
          <span v-if="roleErrors.key" class="cms-field-error">{{ roleErrors.key }}</span>
        </div>
        <div class="cms-field w-full">
          <label class="cms-label" for="re-desc">Description</label>
          <input id="re-desc" v-model="roleForm.description" class="form-input" :disabled="readonlyRole" />
        </div>

        <p v-if="roleForm.all" class="cms-success w-full">This role may do everything. Its rules can't be limited.</p>
        <div v-else class="cms-field w-full">
          <span class="cms-label">Rules</span>
          <div class="cms-rows">
            <div v-for="(rule, i) in roleForm.rules" :key="i" class="cms-row">
              <div class="cms-row-head">
                <span>{{ rule.resource ? resourceLabel(rule.resource) : 'New rule' }}</span>
                <button v-if="!readonlyRole" type="button" class="cms-icon-btn" aria-label="Remove rule" @click="roleForm.rules.splice(i, 1)"><X :size="15" /></button>
              </div>
              <div class="cms-row-body cms-form">
                <div class="cms-field w-half">
                  <label class="cms-label" :for="`rr-${i}`">Applies to</label>
                  <input :id="`rr-${i}`" v-model="rule.resource" class="form-input cms-mono" list="cms-resources" :disabled="readonlyRole" placeholder="collection:products" />
                </div>
                <div v-if="rule.resource.startsWith('collection:')" class="cms-field w-half">
                  <label class="cms-label" :for="`rs-${i}`">Records</label>
                  <select :id="`rs-${i}`" v-model="rule.scope" class="form-input cms-select" :disabled="readonlyRole">
                    <option value="all">All records</option>
                    <option value="own">Only records they own</option>
                  </select>
                </div>
                <div class="cms-field w-full">
                  <span class="cms-label">May</span>
                  <div class="cms-chips">
                    <button
                      v-for="a in actionsFor(rule.resource)"
                      :key="a"
                      type="button"
                      class="cms-chip"
                      :class="{ on: rule.actions.includes(a) }"
                      :aria-pressed="rule.actions.includes(a)"
                      :disabled="readonlyRole"
                      @click="toggle(rule.actions, a)"
                    >{{ a }}</button>
                  </div>
                </div>
                <div v-if="approvable(rule).length" class="cms-field w-full">
                  <span class="cms-label">Needs someone's approval for</span>
                  <div class="cms-chips">
                    <button
                      v-for="a in approvable(rule)"
                      :key="a"
                      type="button"
                      class="cms-chip"
                      :class="{ on: rule.requireApproval.includes(a) }"
                      :aria-pressed="rule.requireApproval.includes(a)"
                      :disabled="readonlyRole"
                      @click="toggle(rule.requireApproval, a)"
                    >{{ a }}</button>
                  </div>
                  <span class="cms-hint">People with only this rule ask first; someone else approves in Approvals.</span>
                </div>
                <template v-if="rule.resource.startsWith('collection:')">
                  <div class="cms-field w-full">
                    <span class="cms-label">Only records where</span>
                    <div v-for="(c, k) in rule.conditions" :key="k" class="cms-toolbar">
                      <input v-model="c.field" class="form-input cms-mono" style="flex: 1" placeholder="field" :disabled="readonlyRole" aria-label="Field" />
                      <select v-model="c.op" class="form-input cms-select" style="width: auto" :disabled="readonlyRole" aria-label="Comparison">
                        <option v-for="o in ops" :key="o.value" :value="o.value">{{ o.label }}</option>
                      </select>
                      <input v-if="c.op !== 'exists'" v-model="c.value" class="form-input" style="flex: 1" :placeholder="c.op === 'in' ? 'a, b, c' : 'value'" :disabled="readonlyRole" aria-label="Value" />
                      <button v-if="!readonlyRole" type="button" class="cms-icon-btn" aria-label="Remove condition" @click="rule.conditions.splice(k, 1)"><X :size="15" /></button>
                    </div>
                    <div v-if="!readonlyRole"><button type="button" class="btn btn-ghost btn-sm" @click="rule.conditions.push({ field: '', op: 'equals', value: '' })"><Plus :size="14" /> Add condition</button></div>
                    <span v-if="!rule.conditions.length" class="cms-hint">No conditions: every record.</span>
                  </div>
                  <div class="cms-field w-half">
                    <label class="cms-label" :for="`rh-${i}`">Hidden fields</label>
                    <input :id="`rh-${i}`" v-model="rule.denyRead" class="form-input cms-mono" placeholder="cost, notes" :disabled="readonlyRole" />
                  </div>
                  <div class="cms-field w-half">
                    <label class="cms-label" :for="`rl-${i}`">Read-only fields</label>
                    <input :id="`rl-${i}`" v-model="rule.denyUpdate" class="form-input cms-mono" placeholder="price" :disabled="readonlyRole" />
                  </div>
                </template>
                <div class="cms-field w-full">
                  <span class="cms-label">Only in</span>
                  <div class="cms-chips">
                    <button
                      v-for="env in environments"
                      :key="env"
                      type="button"
                      class="cms-chip"
                      :class="{ on: rule.environments.includes(env) }"
                      :aria-pressed="rule.environments.includes(env)"
                      :disabled="readonlyRole"
                      @click="toggle(rule.environments, env)"
                    >{{ env }}</button>
                  </div>
                  <span class="cms-hint">None chosen: every environment. This server is {{ registry?.environment ?? '…' }}.</span>
                </div>
                <p v-for="(e, k) in ruleErrors(i)" :key="k" class="cms-field-error w-full">{{ e }}</p>
              </div>
            </div>
            <div v-if="!readonlyRole"><button type="button" class="btn btn-secondary btn-sm" @click="addRule"><Plus :size="15" /> Add rule</button></div>
          </div>
        </div>
        <datalist id="cms-resources">
          <option v-for="r in resourceOptions" :key="r.key" :value="r.key">{{ r.label }}</option>
        </datalist>
        <p v-for="(e, k) in otherRoleErrors" :key="k" class="cms-field-error w-full">{{ e }}</p>
        <p v-if="roleError" class="cms-error w-full">{{ roleError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="savingRole" @click="editorOpen = false">{{ readonlyRole ? 'Close' : 'Cancel' }}</button>
        <button v-if="!readonlyRole" type="submit" form="role-editor" class="btn btn-primary" :disabled="savingRole || !roleForm.name.trim()">
          {{ savingRole ? 'Saving…' : editing ? 'Save role' : 'Create role' }}
        </button>
      </template>
    </AppModal>

    <!-- assign roles -->
    <AppModal :open="!!assigning" :title="`Roles of ${assigning?.displayName}`" :description="assigning?.email" :busy="assignSaving" @close="assigning = null">
      <div class="cms-rows">
        <div v-for="r in roles" :key="r.key" class="assign-row">
          <label class="cms-check-row" style="align-items: flex-start; flex: 1">
            <input v-model="assignRoles" type="checkbox" :value="r.key" style="margin-top: 0.2rem" />
            <span>
              <strong style="font-weight: 500">{{ r.name }}</strong>
              <span class="cms-muted" style="display: block">{{ r.description || summary(r) }}</span>
            </span>
          </label>
          <div v-if="assignRoles.includes(r.key) && r.key !== 'super-admin'" class="assign-until">
            <label class="cms-label" :for="`until-${r.key}`">Until</label>
            <input :id="`until-${r.key}`" v-model="assignUntil[r.key]" type="date" class="form-input" :min="today" :max="latestDay" />
            <button v-if="assignUntil[r.key]" type="button" class="btn btn-ghost btn-sm" @click="assignUntil[r.key] = ''">Always</button>
          </div>
        </div>
        <span class="cms-hint">Leave "Until" empty for a role that stays. A role with an end date stops by itself.</span>
        <div class="cms-field">
          <label class="cms-label" for="assign-reason">Reason <span class="cms-muted">(kept in the audit trail)</span></label>
          <input id="assign-reason" v-model="assignReason" class="form-input" maxlength="500" placeholder="Covering for a colleague" />
        </div>
        <p v-if="assigning?.defaultRole" class="cms-muted">
          Without chosen roles, this {{ assigning.accountRole }} account gets {{ roleName(assigning.defaultRole) }}.
        </p>
        <p v-if="assignError" class="cms-error">{{ assignError }}</p>
      </div>
      <template #footer>
        <button v-if="assigning?.explicit" type="button" class="btn btn-ghost" :disabled="assignSaving" @click="saveAssign(true)">Use account default</button>
        <button type="button" class="btn btn-secondary" :disabled="assignSaving" @click="assigning = null">Cancel</button>
        <button type="button" class="btn btn-primary" :disabled="assignSaving" @click="saveAssign()">{{ assignSaving ? 'Saving…' : 'Save roles' }}</button>
      </template>
    </AppModal>

    <!-- lend access -->
    <AppModal :open="lendOpen" title="Lend access" description="Only access you have yourself, for at most 90 days." :busy="lendSaving" @close="lendOpen = false">
      <form id="lend-form" class="cms-form" @submit.prevent="lend">
        <div class="cms-field w-full" :class="{ 'has-error': lendErrors.userId }">
          <label class="cms-label" for="lend-person">To</label>
          <div v-if="lendPerson" class="cms-toolbar">
            <span class="cms-badge">{{ lendPerson.displayName }} · {{ lendPerson.email }}</span>
            <button type="button" class="btn btn-ghost btn-sm" @click="lendPerson = null; lendQuery = ''">Change</button>
          </div>
          <template v-else>
            <input id="lend-person" v-model="lendQuery" class="form-input" placeholder="Name or e-mail" autocomplete="off" />
            <div v-if="lendCandidates.length" class="lend-results">
              <button v-for="u in lendCandidates" :key="u.userId" type="button" class="lend-result" @click="lendPerson = u; lendCandidates = []">
                <strong>{{ u.displayName }}</strong> <span class="cms-muted">{{ u.email }}</span>
              </button>
            </div>
          </template>
          <span v-if="lendErrors.userId" class="cms-field-error">{{ lendErrors.userId }}</span>
        </div>
        <div class="cms-field w-full">
          <label class="cms-label" for="lend-resource">Access to</label>
          <select id="lend-resource" v-model="lendForm.resource" class="form-input cms-select">
            <option v-for="l in lendable" :key="l.key" :value="l.key">{{ l.label }}</option>
          </select>
        </div>
        <div class="cms-field w-full">
          <span class="cms-label">May</span>
          <div class="cms-chips">
            <button v-for="a in lendActions" :key="a" type="button" class="cms-chip" :class="{ on: lendForm.actions.includes(a) }" :aria-pressed="lendForm.actions.includes(a)" @click="toggle(lendForm.actions, a)">{{ a }}</button>
          </div>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': lendErrors.expiresAt }">
          <label class="cms-label" for="lend-until">Until</label>
          <input id="lend-until" v-model="lendForm.until" type="date" class="form-input" :min="today" :max="cmsDateInput(90)" />
          <span v-if="lendErrors.expiresAt" class="cms-field-error">{{ lendErrors.expiresAt }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': lendErrors.reason }">
          <label class="cms-label" for="lend-reason">Why<span class="req">*</span></label>
          <input id="lend-reason" v-model="lendForm.reason" class="form-input" maxlength="500" placeholder="Holiday cover" />
        </div>
        <p v-if="lendError" class="cms-error w-full">{{ lendError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="lendSaving" @click="lendOpen = false">Cancel</button>
        <button type="submit" form="lend-form" class="btn btn-primary" :disabled="lendSaving || !lendPerson || !lendForm.actions.length || !lendForm.reason.trim()">
          {{ lendSaving ? 'Saving…' : 'Lend access' }}
        </button>
      </template>
    </AppModal>

    <ConfirmDialog
      :is-open="!!revoking"
      title="Revoke this delegation?"
      :message="`${revoking?.userEmail ?? ''} loses the lent access at once.`"
      confirm-label="Revoke"
      danger
      @confirm="revoke"
      @cancel="revoking = null"
    />

    <ConfirmDialog
      :is-open="!!deletingRole"
      title="Delete role?"
      :message="`${deletingRole?.name} will be removed from ${deletingRole?.assignedUsers ?? 0} person(s). They keep their other roles.`"
      confirm-label="Delete role"
      danger
      @confirm="deleteRole"
      @cancel="deletingRole = null"
    />
  </div>
</template>

<style scoped>
.assign-row { display: flex; gap: 0.75rem; align-items: flex-start; flex-wrap: wrap; }
.assign-until { display: flex; align-items: center; gap: 0.375rem; }
.assign-until .form-input { width: auto; }
.lend-results { display: flex; flex-direction: column; border: 1px solid var(--border); border-radius: var(--radius-md); overflow: hidden; margin-top: 0.25rem; }
.lend-result { text-align: left; padding: 0.5rem 0.75rem; font-size: 0.875rem; }
.lend-result + .lend-result { border-top: 1px solid var(--border); }
.lend-result:hover, .lend-result:focus-visible { background: var(--muted); }
</style>
