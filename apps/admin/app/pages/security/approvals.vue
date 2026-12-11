<script setup lang="ts">
import { Bot, Check, Clock, KeyRound, Plus, X } from 'lucide-vue-next';
import type { CmsApproval, CmsDiffEntry } from '@arabicdiraco/sdk';

/**
 * Approval requests. Some actions (deleting or publishing, where a role says so) and temporary access need someone
 * else's yes. An approved request is carried out at once by the API, and every step is in the audit trail.
 */
useHead({ title: 'Approvals' });

const client = useArabicDiracoClient();
const route = useRoute();
const router = useRouter();
const { can, load: loadRegistry } = useCmsRegistry();
const { loadCounts } = useAdminUi();

type Scope = 'inbox' | 'mine' | 'all';
const scope = ref<Scope>((['inbox', 'mine', 'all'] as const).find((s) => s === route.query.scope) ?? 'inbox');
watch(scope, (s) => router.replace({ query: { ...route.query, scope: s === 'inbox' ? undefined : s } }));
const status = ref<string>('');
const canSeeAll = computed(() => can('security.approvals', 'read') || can('security.approvals', 'manage'));

const items = ref<CmsApproval[]>([]);
const counts = ref({ inbox: 0, mine: 0 });
const loading = ref(true);
const error = ref('');

async function load() {
  loading.value = true;
  error.value = '';
  try {
    const [list, count] = await Promise.all([client.cms.approvals(scope.value, status.value || undefined), client.cms.approvalCount()]);
    items.value = list;
    counts.value = count;
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}
watch([scope, status], load);

const statusLabel: Record<string, string> = {
  pending: 'Waiting', approved: 'Approved', executed: 'Done', rejected: 'Rejected', cancelled: 'Cancelled', expired: 'Expired', failed: 'Failed',
};
const statusClass = (s: string) => (s === 'executed' || s === 'approved' ? 'published' : s === 'pending' ? 'changed' : s === 'failed' || s === 'rejected' ? 'danger' : 'archived');
const kindLabel: Record<string, string> = { policy: 'Needs approval by rule', access: 'Access request', proposal: 'Proposal' };

/** Before and after of a request as a list of changes. */
function changes(a: CmsApproval): CmsDiffEntry[] {
  const isObject = (v: unknown): v is Record<string, unknown> => !!v && typeof v === 'object' && !Array.isArray(v);
  if (a.before == null && a.after == null) return [];
  // A side that is missing counts as an empty object, so new values show field by field.
  const before = a.before == null && isObject(a.after) ? {} : a.before;
  const after = a.after == null && isObject(a.before) ? {} : a.after;
  if (!isObject(before) || !isObject(after)) return [{ path: '', change: 'changed', before: a.before, after: a.after }];
  const keys = [...new Set([...Object.keys(before), ...Object.keys(after)])];
  return keys
    .filter((k) => JSON.stringify(before[k]) !== JSON.stringify(after[k]))
    .map((k) => ({ path: k, change: !(k in before) ? 'added' : !(k in after) ? 'removed' : 'changed', before: before[k], after: after[k] }));
}

// ---- decide ----
const deciding = ref<{ item: CmsApproval; approve: boolean } | null>(null);
const note = ref('');
const busy = ref(false);
const decideError = ref('');
const done = ref('');
function openDecision(item: CmsApproval, approve: boolean) {
  deciding.value = { item, approve };
  note.value = '';
  decideError.value = '';
}
async function decide() {
  if (!deciding.value) return;
  busy.value = true;
  decideError.value = '';
  try {
    const { item, approve } = deciding.value;
    const result = approve ? await client.cms.approve(item.id, note.value.trim() || undefined) : await client.cms.reject(item.id, note.value.trim() || undefined);
    done.value = result.status === 'executed' ? `Approved and done: ${result.title}`
      : result.status === 'failed' ? `Approved, but it failed: ${result.error}`
      : result.status === 'pending' ? `Approved (${result.approvalCount} of ${result.requiredApprovals}). It now waits for ${cmsPeople(result.requiredApprovals - result.approvalCount)} more: ${result.title}`
      : `Rejected: ${result.title}`;
    deciding.value = null;
    await Promise.all([load(), loadCounts()]);
  } catch (err) {
    decideError.value = errorMessage(err);
  } finally {
    busy.value = false;
  }
}

const cancelling = ref<CmsApproval | null>(null);
async function cancel() {
  const item = cancelling.value;
  cancelling.value = null;
  if (!item) return;
  try {
    await client.cms.cancelApproval(item.id);
    await Promise.all([load(), loadCounts()]);
  } catch (err) {
    error.value = errorMessage(err);
  }
}

// ---- ask for temporary access ----
const asking = ref(false);
const askForm = reactive({ role: 'viewer', days: 7, reason: '' });
const askError = ref('');
async function ask() {
  busy.value = true;
  askError.value = '';
  try {
    await client.cms.requestApproval({ operation: 'security.role.request', input: { role: askForm.role, days: Number(askForm.days) }, reason: askForm.reason.trim() });
    asking.value = false;
    scope.value = 'mine';
    done.value = 'Your request was sent. You will have the role as soon as it is approved.';
    await load();
  } catch (err) {
    askError.value = errorMessage(err);
  } finally {
    busy.value = false;
  }
}

const timeLeft = (iso: string) => {
  const days = Math.ceil((new Date(iso).getTime() - Date.now()) / 86_400_000);
  return days <= 0 ? 'expires today' : days === 1 ? 'expires tomorrow' : `expires in ${days} days`;
};

onMounted(async () => {
  await loadRegistry();
  if (scope.value === 'all' && !canSeeAll.value) scope.value = 'inbox';
  await load();
  if (route.query.ask) asking.value = true;
});
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">Approvals</h1>
        <p class="cms-desc">
          Requests that need someone else's yes: deleting or publishing where a role asks for approval, and temporary
          access. Approved requests are carried out straight away and recorded in the audit trail.
        </p>
      </div>
      <button type="button" class="btn btn-primary" @click="asking = true"><KeyRound :size="16" /> Ask for access</button>
    </div>

    <div class="cms-tabs" role="tablist">
      <button type="button" role="tab" class="cms-tab" :class="{ active: scope === 'inbox' }" :aria-selected="scope === 'inbox'" @click="scope = 'inbox'">
        Waiting for me <span class="cms-count">{{ counts.inbox }}</span>
      </button>
      <button type="button" role="tab" class="cms-tab" :class="{ active: scope === 'mine' }" :aria-selected="scope === 'mine'" @click="scope = 'mine'">
        My requests <span class="cms-count">{{ counts.mine }}</span>
      </button>
      <button v-if="canSeeAll" type="button" role="tab" class="cms-tab" :class="{ active: scope === 'all' }" :aria-selected="scope === 'all'" @click="scope = 'all'">All</button>
    </div>

    <div class="cms-toolbar">
      <select v-model="status" class="form-input cms-select" style="width: auto" aria-label="Status">
        <option value="">{{ scope === 'inbox' ? 'Waiting' : 'Any status' }}</option>
        <option v-for="(label, key) in statusLabel" :key="key" :value="key">{{ label }}</option>
      </select>
    </div>

    <p v-if="done" class="cms-success" role="status">{{ done }}</p>
    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-else-if="loading && !items.length" class="cms-muted">Loading…</p>
    <div v-else-if="!items.length" class="cms-empty">
      <Check :size="22" />
      <p>{{ scope === 'inbox' ? 'Nothing is waiting for you.' : scope === 'mine' ? 'You have not asked for anything.' : 'No requests.' }}</p>
    </div>
    <div v-else class="ap-list">
      <article v-for="a in items" :key="a.id" class="cms-card ap-item">
        <div class="ap-top">
          <div class="ap-title">
            <component :is="a.requestedByActorType === 'ai' ? Bot : a.kind === 'access' ? KeyRound : Clock" :size="18" class="cms-muted" />
            <strong>{{ a.title }}</strong>
            <span class="cms-badge" :class="statusClass(a.status)">{{ statusLabel[a.status] ?? a.status }}</span>
            <span class="cms-badge">{{ kindLabel[a.kind] ?? a.kind }}</span>
            <span class="cms-badge" :class="cmsImpactClass(a.impact)" :title="`Impact class of this operation`">{{ cmsImpactLabels[a.impact] ?? a.impact }}</span>
          </div>
          <div class="cms-actions">
            <template v-if="a.status === 'pending' && a.canDecide">
              <button type="button" class="btn btn-secondary btn-sm" @click="openDecision(a, false)"><X :size="15" /> Reject</button>
              <button type="button" class="btn btn-primary btn-sm" @click="openDecision(a, true)"><Check :size="15" /> Approve</button>
            </template>
            <button v-if="a.status === 'pending' && a.canCancel" type="button" class="btn btn-ghost btn-sm" @click="cancelling = a">Cancel request</button>
          </div>
        </div>
        <p v-if="a.summary" class="ap-summary">{{ a.summary }}</p>
        <p class="cms-muted ap-meta">
          Asked by {{ a.isMine ? 'you' : a.requestedByEmail ?? 'someone' }}<template v-if="a.requestedByActorType !== 'user'"> ({{ cmsActorLabels[a.requestedByActorType] ?? a.requestedByActorType }})</template>
          · {{ cmsDate(a.createdAtUtc) }}
          <template v-if="a.status === 'pending'"> · {{ timeLeft(a.expiresAtUtc) }}</template>
          <template v-if="a.decidedAtUtc"> · {{ statusLabel[a.status] === 'Rejected' ? 'rejected' : 'decided' }} by {{ a.decidedByEmail ?? '—' }} {{ cmsDate(a.decidedAtUtc) }}</template>
        </p>
        <p v-if="a.requiredApprovals > 1 || a.votes.length" class="ap-progress">
          <span class="ap-count" :class="{ full: a.approvalCount >= a.requiredApprovals }">{{ a.approvalCount }} of {{ a.requiredApprovals }} approvals</span>
          <template v-if="a.requiredApprovals > 1"> · needs {{ cmsPeople(a.requiredApprovals) }} other than the one who asked</template>
          <template v-if="a.status === 'pending' && a.hasMyVote"> · you approved; it waits for {{ cmsPeople(Math.max(1, a.requiredApprovals - a.approvalCount)) }} more</template>
        </p>
        <ul v-if="a.votes.length" class="ap-votes">
          <li v-for="v in a.votes" :key="v.userId">
            <component :is="v.decision === 'approve' ? Check : X" :size="14" :class="v.decision === 'approve' ? 'ap-yes' : 'ap-no'" />
            <span>{{ v.decision === 'approve' ? 'Approved' : 'Rejected' }} by {{ v.userEmail ?? 'someone' }} · {{ cmsDate(v.createdAtUtc) }}</span>
            <span v-if="v.note" class="cms-muted">“{{ v.note }}”</span>
          </li>
        </ul>
        <p v-if="a.reason" class="ap-reason"><span class="cms-muted">Why:</span> {{ a.reason }}</p>
        <p v-if="a.decisionNote && a.votes.length <= 1" class="ap-reason"><span class="cms-muted">Note:</span> {{ a.decisionNote }}</p>
        <p v-if="a.error" class="cms-error">{{ a.error }}</p>
        <details v-if="changes(a).length" class="ap-changes">
          <summary>What would change</summary>
          <CmsDiffList :changes="changes(a)" />
        </details>
        <NuxtLink :to="`/system/audit?approvalId=${a.id}`" class="ap-audit">Audit trail of this request</NuxtLink>
      </article>
    </div>

    <!-- approve / reject -->
    <AppModal
      :open="!!deciding"
      :title="deciding?.approve ? 'Approve request?' : 'Reject request?'"
      :description="deciding?.item.title"
      :busy="busy"
      @close="deciding = null"
    >
      <div class="cms-form">
        <p v-if="deciding?.approve && deciding.item.approvalCount + 1 < deciding.item.requiredApprovals" class="cms-field w-full">
          Your approval is {{ deciding.item.approvalCount + 1 }} of {{ deciding.item.requiredApprovals }}. It is carried out once
          {{ cmsPeople(deciding.item.requiredApprovals - deciding.item.approvalCount - 1) }} more approve{{ deciding.item.requiredApprovals - deciding.item.approvalCount - 1 === 1 ? 's' : '' }}.
        </p>
        <p v-else-if="deciding?.approve" class="cms-field w-full">
          It is carried out straight away, as {{ deciding.item.requestedByEmail ?? 'the person who asked' }}, and recorded with your approval.
        </p>
        <p v-else-if="deciding && deciding.item.requiredApprovals > 1" class="cms-field w-full">One rejection ends the request, whatever others decided.</p>
        <div class="cms-field w-full">
          <label class="cms-label" for="ap-note">Note <span class="cms-muted">(optional)</span></label>
          <textarea id="ap-note" v-model="note" class="form-input" rows="3" maxlength="1000" />
        </div>
        <p v-if="decideError" class="cms-error w-full">{{ decideError }}</p>
      </div>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="busy" @click="deciding = null">Cancel</button>
        <button type="button" class="btn" :class="deciding?.approve ? 'btn-primary' : 'btn-danger'" :disabled="busy" @click="decide">
          {{ busy ? 'Saving…' : deciding?.approve ? 'Approve' : 'Reject' }}
        </button>
      </template>
    </AppModal>

    <!-- ask for temporary access -->
    <AppModal :open="asking" title="Ask for access" description="Someone who manages roles decides. The role ends by itself." :busy="busy" @close="asking = false">
      <form id="ask-form" class="cms-form" @submit.prevent="ask">
        <div class="cms-field w-full">
          <label class="cms-label" for="ask-role">Role</label>
          <select id="ask-role" v-model="askForm.role" class="form-input cms-select">
            <option v-for="r in cmsBuiltInRoles" :key="r.key" :value="r.key">{{ r.name }} — {{ r.description }}</option>
          </select>
        </div>
        <div class="cms-field w-half">
          <label class="cms-label" for="ask-days">For how many days</label>
          <input id="ask-days" v-model.number="askForm.days" type="number" min="1" max="90" class="form-input" />
          <span class="cms-hint">1 to 90 days.</span>
        </div>
        <div class="cms-field w-full">
          <label class="cms-label" for="ask-reason">Why<span class="req">*</span></label>
          <textarea id="ask-reason" v-model="askForm.reason" class="form-input" rows="3" maxlength="1000" placeholder="Covering the news desk this week" />
        </div>
        <p v-if="askError" class="cms-error w-full">{{ askError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="busy" @click="asking = false">Cancel</button>
        <button type="submit" form="ask-form" class="btn btn-primary" :disabled="busy || !askForm.reason.trim()"><Plus :size="15" /> {{ busy ? 'Sending…' : 'Send request' }}</button>
      </template>
    </AppModal>

    <ConfirmDialog
      :is-open="!!cancelling"
      title="Cancel this request?"
      :message="`${cancelling?.title ?? ''} will not be carried out.`"
      confirm-label="Cancel request"
      @confirm="cancel"
      @cancel="cancelling = null"
    />
  </div>
</template>

<style scoped>
.ap-list { display: flex; flex-direction: column; gap: 0.75rem; }
.ap-item { display: flex; flex-direction: column; gap: 0.5rem; font-size: 0.875rem; }
.ap-top { display: flex; justify-content: space-between; align-items: flex-start; gap: 0.75rem; flex-wrap: wrap; }
.ap-title { display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap; min-width: 0; }
.ap-title strong { font-weight: 600; overflow-wrap: anywhere; }
.ap-summary, .ap-reason, .ap-meta { margin: 0; overflow-wrap: anywhere; }
.ap-meta { font-size: 0.8125rem; }
.ap-changes summary { cursor: pointer; font-size: 0.8125rem; color: var(--muted-foreground); margin-bottom: 0.5rem; }
.ap-audit { font-size: 0.8125rem; color: var(--muted-foreground); align-self: flex-start; }
.ap-progress { margin: 0; font-size: 0.8125rem; color: var(--muted-foreground); }
.ap-count { font-weight: 600; color: var(--foreground); }
.ap-votes { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.8125rem; }
.ap-votes li { display: flex; align-items: center; gap: 0.375rem; flex-wrap: wrap; overflow-wrap: anywhere; }
.ap-yes { color: var(--success); }
.ap-no { color: var(--destructive); }
.ap-audit:hover { color: var(--foreground); }
</style>
