<script setup lang="ts">
import { RefreshCw } from 'lucide-vue-next';
import type { BrokerageReconciliation, BrokerageReconciliationBreak } from '@arabicdiraco/sdk';

useHead({ title: 'Brokerage reconciliation' });

const client = useArabicDiracoClient();
const { access, loadAccess } = useBrokerageAccess();

const data = ref<BrokerageReconciliation | null>(null);
const loading = ref(true);
const running = ref(false);
const error = ref('');
const notice = ref('');

async function load() {
  error.value = '';
  try {
    data.value = await client.brokerage.reconciliation();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

async function run() {
  running.value = true;
  error.value = '';
  notice.value = '';
  try {
    data.value = await client.brokerage.runReconciliation();
    const found = data.value.lastRun?.breaksFound ?? 0;
    notice.value = found
      ? `${data.value.lastRun?.accountsChecked ?? 0} accounts checked; ${found} ${found === 1 ? 'difference' : 'differences'} found.`
      : `${data.value.lastRun?.accountsChecked ?? 0} accounts checked; the client ledger matches the practice broker.`;
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    running.value = false;
  }
}

/** "Ledger 10 AAPL, broker 9 AAPL" or the cash amounts. */
function difference(b: BrokerageReconciliationBreak) {
  if (b.book === 'securities') return `Ledger ${brokerageQuantity(b.ledgerQuantity)} ${b.symbol ?? ''}, broker ${brokerageQuantity(b.brokerQuantity)} ${b.symbol ?? ''}`;
  return `Ledger ${brokerageMoney(b.ledgerCash)}, broker ${brokerageMoney(b.brokerCash)}`;
}

// ---- resolve a break ----
const resolving = ref<BrokerageReconciliationBreak | null>(null);
const resolution = ref('');
const resolveError = ref('');
const resolveErrors = ref<Record<string, string>>({});
const saving = ref(false);

function openResolve(b: BrokerageReconciliationBreak) {
  resolving.value = b;
  resolution.value = '';
  resolveError.value = '';
  resolveErrors.value = {};
}

async function saveResolve() {
  if (!resolving.value) return;
  saving.value = true;
  resolveError.value = '';
  resolveErrors.value = {};
  try {
    await client.brokerage.resolveBreak(resolving.value.id, resolution.value.trim());
    notice.value = `The difference on ${resolving.value.accountNumber} is marked resolved.`;
    resolving.value = null;
    await load();
  } catch (err) {
    resolveErrors.value = cmsFieldErrors(err);
    resolveError.value = errorMessage(err);
  } finally {
    saving.value = false;
  }
}

// ---- request a cash correction (four eyes) ----
const correcting = ref<BrokerageReconciliationBreak | null>(null);
const correction = reactive({ amount: null as number | null, reason: '', note: '' });
const correctionError = ref('');
const correctionErrors = ref<Record<string, string>>({});

function openCorrection(b: BrokerageReconciliationBreak) {
  correcting.value = b;
  const gap = b.brokerCash.amount - b.ledgerCash.amount;
  correction.amount = Math.round(gap * 100) / 100 || null;
  correction.reason = '';
  correction.note = '';
  correctionError.value = '';
  correctionErrors.value = {};
}

async function saveCorrection() {
  const b = correcting.value;
  if (!b) return;
  saving.value = true;
  correctionError.value = '';
  correctionErrors.value = {};
  try {
    await client.cms.requestApproval({
      operation: 'brokerage.correction',
      input: { account: b.accountId, amount: Number(correction.amount), currency: b.currency, reason: correction.reason.trim(), break: b.id },
      reason: correction.note.trim() || null,
    });
    notice.value = `The correction for ${b.accountNumber} is waiting for a second person on the Approvals page. Nothing is posted until it is approved.`;
    correcting.value = null;
  } catch (err) {
    const fields = cmsFieldErrors(err);
    // the API checks the input under "input.*" when it plans the approval
    correctionErrors.value = Object.fromEntries(Object.entries(fields).map(([k, v]) => [k.replace(/^input\./, ''), v]));
    correctionError.value = errorMessage(err);
  } finally {
    saving.value = false;
  }
}

onMounted(async () => {
  await Promise.all([loadAccess(), load()]);
});
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">Reconciliation</h1>
        <p class="cms-desc">
          Compares every account's cash and shares in the client ledger with what the practice broker reports.
          A difference is never fixed in place: it is explained and resolved, or a correction entry is approved by a second person.
        </p>
      </div>
      <div class="cms-chips">
        <button v-if="access?.runReconciliation" type="button" class="btn btn-primary" :disabled="running" @click="run">
          <RefreshCw :size="15" /> {{ running ? 'Checking…' : 'Run reconciliation' }}
        </button>
      </div>
    </div>

    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-if="notice" class="cms-success">{{ notice }}</p>
    <p v-if="loading" class="cms-muted">Loading…</p>

    <template v-else-if="data">
      <div class="cms-grid bk-stats">
        <StatCard title="Last run" :value="data.lastRun ? cmsDate(data.lastRun.createdAtUtc) : 'Never'" :subtitle="data.lastRun ? `${data.lastRun.accountsChecked} accounts checked` : 'Start one with the button'" />
        <StatCard title="Open differences" :value="String(data.openBreaks.length)" :subtitle="data.openBreaks.length ? 'Need someone to look' : 'Ledger and broker agree'" />
      </div>

      <section class="cms-section">
        <h2 class="cms-section-title">Open differences</h2>
        <div v-if="!data.openBreaks.length" class="cms-card cms-empty"><span>No open differences.</span></div>
        <div v-else class="cms-table-wrap">
          <table class="cms-table">
            <thead><tr><th>Account</th><th>Book</th><th>Difference</th><th>Found</th><th aria-label="Actions"></th></tr></thead>
            <tbody>
              <tr v-for="b in data.openBreaks" :key="b.id">
                <td>
                  <NuxtLink v-if="access?.readAccounts" :to="`/brokerage/accounts/${b.accountId}`" class="cms-mono">{{ b.accountNumber }}</NuxtLink>
                  <span v-else class="cms-mono">{{ b.accountNumber }}</span>
                </td>
                <td>{{ b.book === 'cash' ? `Cash ${b.currency}` : `Shares ${b.symbol ?? ''}` }}</td>
                <td>{{ difference(b) }}</td>
                <td>{{ cmsDate(b.createdAtUtc) }}</td>
                <td>
                  <div class="bk-actions">
                    <button v-if="access?.requestCorrections && b.book === 'cash'" type="button" class="btn btn-secondary btn-sm" @click="openCorrection(b)">Request correction</button>
                    <button v-if="access?.resolveBreaks" type="button" class="btn btn-secondary btn-sm" @click="openResolve(b)">Resolve</button>
                  </div>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>

      <section class="cms-section">
        <h2 class="cms-section-title">Earlier runs</h2>
        <div v-if="!data.runs.length" class="cms-card cms-empty"><span>No runs yet.</span></div>
        <div v-else class="cms-table-wrap">
          <table class="cms-table">
            <thead><tr><th>When</th><th>Broker</th><th class="bk-num">Accounts</th><th class="bk-num">Differences</th></tr></thead>
            <tbody>
              <tr v-for="r in data.runs" :key="r.id">
                <td>{{ cmsDate(r.createdAtUtc) }}</td>
                <td>{{ r.adapter === 'simulated' ? 'Practice broker' : r.adapter }}</td>
                <td class="bk-num">{{ r.accountsChecked }}</td>
                <td class="bk-num" :class="{ 'bk-down': r.breaksFound > 0 }">{{ r.breaksFound }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>
    </template>

    <AppModal :open="!!resolving" title="Resolve the difference" :description="resolving ? `${resolving.accountNumber}: ${difference(resolving)}` : undefined" :busy="saving" size="sm" @close="resolving = null">
      <form id="bk-resolve" class="cms-form" @submit.prevent="saveResolve">
        <div class="cms-field w-full" :class="{ 'has-error': resolveErrors.resolution }">
          <label class="cms-label" for="bk-resolution">What explains it?<span class="req">*</span></label>
          <textarea id="bk-resolution" v-model="resolution" class="form-input" rows="3" maxlength="1000" placeholder="For example: the broker's report was late; the next run matched." />
          <span class="cms-hint">Resolving changes no balance. If money is missing or extra, request a correction instead.</span>
          <span v-if="resolveErrors.resolution" class="cms-field-error">{{ resolveErrors.resolution }}</span>
        </div>
        <p v-if="resolveError && !Object.keys(resolveErrors).length" class="cms-error w-full">{{ resolveError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="saving" @click="resolving = null">Cancel</button>
        <button type="submit" form="bk-resolve" class="btn btn-primary" :disabled="saving || resolution.trim().length < 5">{{ saving ? 'Saving…' : 'Mark resolved' }}</button>
      </template>
    </AppModal>

    <AppModal :open="!!correcting" title="Request a cash correction" :description="correcting ? `${correcting.accountNumber}: ${difference(correcting)}` : undefined" :busy="saving" size="md" @close="correcting = null">
      <form id="bk-correction" class="cms-form" @submit.prevent="saveCorrection">
        <p class="cms-warning w-full">A correction is a new, balanced ledger entry against the practice funding account. It needs a second person to approve it, and you can't approve your own request.</p>
        <div class="cms-field w-half" :class="{ 'has-error': correctionErrors.amount }">
          <label class="cms-label" for="bk-corr-amount">Amount ({{ correcting?.currency }})<span class="req">*</span></label>
          <input id="bk-corr-amount" v-model.number="correction.amount" class="form-input" type="number" step="0.01" />
          <span class="cms-hint">Positive adds cash, negative takes it away. Filled in with the difference.</span>
          <span v-if="correctionErrors.amount" class="cms-field-error">{{ correctionErrors.amount }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': correctionErrors.reason }">
          <label class="cms-label" for="bk-corr-reason">Reason on the entry<span class="req">*</span></label>
          <textarea id="bk-corr-reason" v-model="correction.reason" class="form-input" rows="2" maxlength="300" placeholder="Shown on the customer's activity; 10 to 300 characters" />
          <span v-if="correctionErrors.reason" class="cms-field-error">{{ correctionErrors.reason }}</span>
        </div>
        <div class="cms-field w-full">
          <label class="cms-label" for="bk-corr-note">Note for the approver</label>
          <textarea id="bk-corr-note" v-model="correction.note" class="form-input" rows="2" maxlength="500" placeholder="Optional" />
        </div>
        <p v-if="correctionError && !Object.keys(correctionErrors).length" class="cms-error w-full">{{ correctionError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="saving" @click="correcting = null">Cancel</button>
        <button type="submit" form="bk-correction" class="btn btn-primary" :disabled="saving || !correction.amount || correction.reason.trim().length < 10">{{ saving ? 'Sending…' : 'Send for approval' }}</button>
      </template>
    </AppModal>
  </div>
</template>
