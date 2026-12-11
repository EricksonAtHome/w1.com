<script setup lang="ts">
import { Check, Scale } from 'lucide-vue-next';
import type { CmsGovernancePolicy, CmsGovernanceRule, CmsImpact } from '@arabicdiraco/sdk';

/**
 * Execution governance (DIRACO 3.0 §20). Every operation that can need approval has an impact class; each class says
 * how many different people must approve. Asking for more approvers applies at once; asking for fewer is itself a
 * critical request that other people must approve. The API enforces all of it; this page only shows and asks.
 */
useHead({ title: 'Governance' });

const client = useArabicDiracoClient();
const { loadCounts } = useAdminUi();

const policy = ref<CmsGovernancePolicy | null>(null);
const loading = ref(true);
const error = ref('');
const done = ref('');

async function load() {
  loading.value = true;
  error.value = '';
  try {
    policy.value = await client.cms.governance();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

const order: CmsImpact[] = ['low', 'medium', 'high', 'critical'];
const rules = computed(() => [...(policy.value?.rules ?? [])].sort((a, b) => order.indexOf(a.impact) - order.indexOf(b.impact)));
const operations = computed(() =>
  [...(policy.value?.operations ?? [])].sort((a, b) => order.indexOf(b.impact) - order.indexOf(a.impact) || a.label.localeCompare(b.label)),
);
const actionsByImpact = computed(() => {
  const map = new Map<CmsImpact, string[]>();
  for (const a of policy.value?.actions ?? []) map.set(a.impact, [...(map.get(a.impact) ?? []), a.action]);
  return order.filter((i) => map.has(i)).map((impact) => ({ impact, actions: map.get(impact)! }));
});
const actionLabels: Record<string, string> = { read: 'Read', create: 'Create', update: 'Edit', publish: 'Publish', delete: 'Delete', manage: 'Manage' };
const kindLabels: Record<string, string> = { policy: 'By rule', access: 'Access', proposal: 'Proposal' };

// ---- change the number of approvers for one class ----
const editing = ref<CmsGovernanceRule | null>(null);
const form = reactive({ requiredApprovers: 1, reason: '' });
const busy = ref(false);
const formError = ref('');
const lowering = computed(() => !!editing.value && form.requiredApprovers < editing.value.requiredApprovers);
const unchanged = computed(() => !!editing.value && form.requiredApprovers === editing.value.requiredApprovers);
function choices(rule: CmsGovernanceRule) {
  return Array.from({ length: rule.max - rule.floor + 1 }, (_, i) => rule.floor + i);
}
watch(() => form.reason, () => {
  if (form.reason.trim()) formError.value = '';
});
function openEdit(rule: CmsGovernanceRule) {
  editing.value = rule;
  form.requiredApprovers = rule.requiredApprovers;
  form.reason = '';
  formError.value = '';
}
async function save() {
  const rule = editing.value;
  if (!rule || unchanged.value) return;
  if (lowering.value && !form.reason.trim()) {
    formError.value = 'Say why fewer people should approve. The people who decide will read it.';
    return;
  }
  busy.value = true;
  formError.value = '';
  try {
    const result = await client.cms.updateGovernance({ impact: rule.impact, requiredApprovers: form.requiredApprovers, reason: form.reason.trim() || undefined });
    policy.value = result.policy;
    done.value = result.applied
      ? `${cmsImpactLabels[rule.impact]} operations now need ${cmsPeople(form.requiredApprovers)} to approve.`
      : `Fewer approvers is a critical change, so it was sent for approval: "${result.approval?.title}". It applies once ${cmsPeople(result.approval?.requiredApprovals ?? 2)} other than you approve.`;
    editing.value = null;
    await loadCounts();
  } catch (err) {
    formError.value = errorMessage(err);
  } finally {
    busy.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">Governance</h1>
        <p class="cms-desc">
          Every operation that can need approval has an impact class. The class decides how many different people must
          approve before it runs. More approvers apply at once; fewer approvers need the approval of others first.
        </p>
      </div>
      <NuxtLink to="/security/approvals" class="btn btn-secondary">Approvals</NuxtLink>
    </div>

    <p v-if="done" class="cms-success" role="status">{{ done }}</p>
    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-else-if="loading && !policy" class="cms-muted">Loading…</p>

    <template v-else-if="policy">
      <section class="gv-section" aria-labelledby="gv-classes">
        <h2 id="gv-classes" class="gv-h2">Approvers per impact class</h2>
        <div class="gv-rules">
          <article v-for="r in rules" :key="r.impact" class="cms-card gv-rule">
            <div class="gv-rule-top">
              <span class="cms-badge" :class="cmsImpactClass(r.impact)">{{ cmsImpactLabels[r.impact] }}</span>
              <button v-if="policy.canManage" type="button" class="btn btn-ghost btn-sm" @click="openEdit(r)">Change</button>
            </div>
            <p class="gv-number"><strong>{{ r.requiredApprovers }}</strong> {{ r.requiredApprovers === 1 ? 'approver' : 'approvers' }}</p>
            <p class="gv-text">{{ r.description }}</p>
            <p class="cms-muted gv-small">
              Allowed: {{ r.floor }}–{{ r.max }}<template v-if="r.floor > 1"> · never fewer than {{ r.floor }}</template>
              <template v-if="r.updatedAtUtc"> · changed {{ cmsDate(r.updatedAtUtc) }}</template>
            </p>
          </article>
        </div>
        <p v-if="!policy.canManage" class="cms-muted gv-small">You can see the policy. Changing it needs the Governance manage permission.</p>
      </section>

      <section class="gv-section" aria-labelledby="gv-ops">
        <h2 id="gv-ops" class="gv-h2">Operations and their impact</h2>
        <p class="cms-muted gv-small">The impact class of each operation is fixed in the platform, so nobody can lower it by changing data.</p>
        <div class="cms-table-wrap">
          <table class="cms-table gv-table">
            <thead>
              <tr><th>Operation</th><th class="gv-wide">Impact</th><th class="gv-wide">Approvers</th><th class="gv-wide">Type</th></tr>
            </thead>
            <tbody>
              <tr v-for="o in operations" :key="o.key">
                <td>
                  <span class="gv-op">{{ o.label }}</span>
                  <span class="cms-mono cms-muted gv-key">{{ o.key }}</span>
                  <span class="gv-inline">
                    <span class="cms-badge" :class="cmsImpactClass(o.impact)">{{ cmsImpactShort[o.impact] }}</span>
                    <span class="cms-muted">{{ o.requiredApprovers }} {{ o.requiredApprovers === 1 ? 'approver' : 'approvers' }} · {{ kindLabels[o.kind] ?? o.kind }}</span>
                  </span>
                </td>
                <td class="gv-wide"><span class="cms-badge" :class="cmsImpactClass(o.impact)">{{ cmsImpactShort[o.impact] }}</span></td>
                <td class="gv-wide">{{ o.requiredApprovers }}</td>
                <td class="gv-wide cms-muted">{{ kindLabels[o.kind] ?? o.kind }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>

      <section class="gv-section" aria-labelledby="gv-actions">
        <h2 id="gv-actions" class="gv-h2">Ordinary actions</h2>
        <p class="cms-muted gv-small">
          Actions on content and settings get a class too. Whether one needs approval is set per role on the roles page;
          when it does, it uses the number of approvers of its class.
        </p>
        <ul class="gv-actions">
          <li v-for="g in actionsByImpact" :key="g.impact">
            <span class="cms-badge" :class="cmsImpactClass(g.impact)">{{ cmsImpactShort[g.impact] }}</span>
            <span>{{ g.actions.map((a) => actionLabels[a] ?? a).join(', ') }}</span>
          </li>
        </ul>
      </section>
    </template>

    <AppModal
      :open="!!editing"
      :title="editing ? `Approvers for ${cmsImpactLabels[editing.impact].toLowerCase()} operations` : ''"
      :description="editing?.description"
      :busy="busy"
      @close="editing = null"
    >
      <form v-if="editing" class="cms-form" @submit.prevent="save">
        <div class="cms-field w-full">
          <label class="cms-label" for="gv-count">Different people who must approve</label>
          <select id="gv-count" v-model.number="form.requiredApprovers" class="form-input cms-select">
            <option v-for="n in choices(editing)" :key="n" :value="n">{{ n }}{{ n === editing.requiredApprovers ? ' (now)' : '' }}</option>
          </select>
          <p class="cms-hint">The person who asks never counts. Two or more means dual authorization.</p>
        </div>
        <template v-if="lowering">
          <p class="cms-warning w-full">
            Fewer approvers is a critical change. It is not applied now: it becomes a request that other people must approve.
          </p>
          <div class="cms-field w-full">
            <label class="cms-label" for="gv-reason">Why</label>
            <textarea id="gv-reason" v-model="form.reason" class="form-input" rows="3" maxlength="1000" required />
          </div>
        </template>
        <p v-else-if="!unchanged" class="cms-hint w-full">More approvers applies straight away and is recorded in the audit trail.</p>
        <p v-if="formError" class="cms-error w-full">{{ formError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="busy" @click="editing = null">Cancel</button>
        <button type="button" class="btn btn-primary" :disabled="busy || unchanged" @click="save">
          <component :is="lowering ? Scale : Check" :size="16" /> {{ lowering ? 'Ask for approval' : 'Save' }}
        </button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.gv-section { display: flex; flex-direction: column; gap: 0.625rem; }
.gv-h2 { font-size: 1rem; font-weight: 600; margin: 0.5rem 0 0; }
.gv-rules { display: grid; grid-template-columns: repeat(auto-fill, minmax(min(100%, 15rem), 1fr)); gap: 0.75rem; }
.gv-rule { display: flex; flex-direction: column; gap: 0.375rem; min-width: 0; }
.gv-rule-top { display: flex; justify-content: space-between; align-items: center; gap: 0.5rem; }
.gv-number { margin: 0; font-size: 0.875rem; color: var(--muted-foreground); }
.gv-number strong { font-size: 1.5rem; font-weight: 600; color: var(--foreground); margin-right: 0.25rem; }
.gv-text { margin: 0; font-size: 0.8125rem; overflow-wrap: anywhere; }
.gv-small { margin: 0; font-size: 0.8125rem; }
.gv-op { display: block; overflow-wrap: anywhere; }
.gv-key { display: block; font-size: 0.75rem; overflow-wrap: anywhere; }
.gv-table td { vertical-align: top; }
.gv-actions { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 0.375rem; font-size: 0.875rem; }
.gv-inline { display: none; }
/* Phones: impact, approvers and type go under the operation, so nothing hides off to the side. */
@media (max-width: 640px) {
  .gv-wide { display: none; }
  .gv-inline { display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap; margin-top: 0.375rem; font-size: 0.8125rem; }
}
.gv-actions li { display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap; }
</style>
