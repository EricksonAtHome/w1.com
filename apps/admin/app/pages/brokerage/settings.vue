<script setup lang="ts">
import type { BrokerageSettings } from '@arabicdiraco/sdk';

useHead({ title: 'Brokerage settings' });

const client = useArabicDiracoClient();
const { access, loadAccess } = useBrokerageAccess();

const settings = ref<BrokerageSettings | null>(null);
const loading = ref(true);
const saving = ref(false);
const error = ref('');
const notice = ref('');
const fieldErrors = ref<Record<string, string>>({});
const form = reactive({
  tradingEnabled: true,
  maxOrderValue: 0,
  maxOpenOrders: 0,
  maxSimulatedDeposits: 0,
  feeBasisPoints: 0,
  feeMinimum: 0,
});

function fill(s: BrokerageSettings) {
  settings.value = s;
  Object.assign(form, {
    tradingEnabled: s.tradingEnabled,
    maxOrderValue: s.maxOrderValue.amount,
    maxOpenOrders: s.maxOpenOrders,
    maxSimulatedDeposits: s.maxSimulatedDeposits.amount,
    feeBasisPoints: s.feeBasisPoints,
    feeMinimum: s.feeMinimum.amount,
  });
}

async function load() {
  error.value = '';
  try {
    fill(await client.brokerage.settings());
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

const canEdit = computed(() => !!access.value?.manageSettings);
const changed = computed(() => {
  const s = settings.value;
  if (!s) return false;
  return form.tradingEnabled !== s.tradingEnabled
    || Number(form.maxOrderValue) !== s.maxOrderValue.amount
    || Number(form.maxOpenOrders) !== s.maxOpenOrders
    || Number(form.maxSimulatedDeposits) !== s.maxSimulatedDeposits.amount
    || Number(form.feeBasisPoints) !== s.feeBasisPoints
    || Number(form.feeMinimum) !== s.feeMinimum.amount;
});

/** What the fee would be on a few order sizes, worked out by the same rule as the API: the larger of the rate and the minimum. */
const feeExamples = computed(() => [500, 5_000, 50_000].map((value) => {
  const byRateCents = Math.round((value * 100 * Number(form.feeBasisPoints || 0)) / 10_000);
  const minimumCents = Math.round(Number(form.feeMinimum || 0) * 100);
  return { value, fee: Math.max(byRateCents, minimumCents) / 100 };
}));

async function save() {
  if (!settings.value) return;
  saving.value = true;
  error.value = '';
  notice.value = '';
  fieldErrors.value = {};
  try {
    fill(await client.brokerage.updateSettings({
      tradingEnabled: form.tradingEnabled,
      maxOrderValue: Number(form.maxOrderValue),
      maxOpenOrders: Number(form.maxOpenOrders),
      maxSimulatedDeposits: Number(form.maxSimulatedDeposits),
      feeBasisPoints: Number(form.feeBasisPoints),
      feeMinimum: Number(form.feeMinimum),
      version: settings.value.version,
    }));
    notice.value = 'The settings are saved. They apply to the next order.';
  } catch (err) {
    fieldErrors.value = cmsFieldErrors(err);
    error.value = errorMessage(err);
  } finally {
    saving.value = false;
  }
}

const usd = (n: number) => n.toLocaleString('en-US', { style: 'currency', currency: settings.value?.currency ?? 'USD' });

onMounted(async () => {
  await Promise.all([loadAccess(), load()]);
});
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">Brokerage settings</h1>
        <p class="cms-desc">Limits and fees for the practice brokerage. Every change is kept in the audit trail.</p>
      </div>
    </div>

    <p class="bk-sim">Practice mode. All accounts hold simulated money, and orders go to a simulated broker. Real trading can only be switched on after the owner's approval, a licensed broker and custodian, and legal review; there is no switch for it here.</p>

    <p v-if="error && !Object.keys(fieldErrors).length" class="cms-error">{{ error }}</p>
    <p v-if="notice" class="cms-success">{{ notice }}</p>
    <p v-if="loading" class="cms-muted">Loading…</p>

    <form v-else-if="settings" class="cms-card" @submit.prevent="save">
      <div class="bk-row">
        <div>
          <strong>Trading</strong>
          <p class="cms-muted bk-note">When off, new orders are refused. Orders already working stay at the broker and can still fill; customers and staff can cancel them. To stop one instrument from filling, halt it on the Instruments page.</p>
        </div>
        <label class="cms-switch" :aria-label="form.tradingEnabled ? 'Trading is on' : 'Trading is off'">
          <input v-model="form.tradingEnabled" type="checkbox" :disabled="!canEdit" />
          <span />
        </label>
      </div>

      <div class="cms-form">
        <div class="cms-field w-half" :class="{ 'has-error': fieldErrors.maxOrderValue }">
          <label class="cms-label" for="bk-max-order">Largest order ({{ settings.currency }})</label>
          <input id="bk-max-order" v-model.number="form.maxOrderValue" class="form-input" type="number" min="1" max="10000000" step="1" :disabled="!canEdit" />
          <span class="cms-hint">An order worth more is refused before it reaches the broker.</span>
          <span v-if="fieldErrors.maxOrderValue" class="cms-field-error">{{ fieldErrors.maxOrderValue }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': fieldErrors.maxOpenOrders }">
          <label class="cms-label" for="bk-max-open">Working orders per account</label>
          <input id="bk-max-open" v-model.number="form.maxOpenOrders" class="form-input" type="number" min="1" max="1000" step="1" :disabled="!canEdit" />
          <span v-if="fieldErrors.maxOpenOrders" class="cms-field-error">{{ fieldErrors.maxOpenOrders }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': fieldErrors.maxSimulatedDeposits }">
          <label class="cms-label" for="bk-max-deposits">Practice money per account ({{ settings.currency }})</label>
          <input id="bk-max-deposits" v-model.number="form.maxSimulatedDeposits" class="form-input" type="number" min="0" max="100000000" step="1" :disabled="!canEdit" />
          <span class="cms-hint">The most simulated cash one account can add in total.</span>
          <span v-if="fieldErrors.maxSimulatedDeposits" class="cms-field-error">{{ fieldErrors.maxSimulatedDeposits }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': fieldErrors.feeBasisPoints }">
          <label class="cms-label" for="bk-fee-bps">Fee rate (basis points)</label>
          <input id="bk-fee-bps" v-model.number="form.feeBasisPoints" class="form-input" type="number" min="0" max="500" step="1" :disabled="!canEdit" />
          <span class="cms-hint">100 basis points is 1% of the order's value.</span>
          <span v-if="fieldErrors.feeBasisPoints" class="cms-field-error">{{ fieldErrors.feeBasisPoints }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': fieldErrors.feeMinimum }">
          <label class="cms-label" for="bk-fee-min">Lowest fee per order ({{ settings.currency }})</label>
          <input id="bk-fee-min" v-model.number="form.feeMinimum" class="form-input" type="number" min="0" max="1000" step="0.01" :disabled="!canEdit" />
          <span class="cms-hint">Charged once per order, even if it fills in parts.</span>
          <span v-if="fieldErrors.feeMinimum" class="cms-field-error">{{ fieldErrors.feeMinimum }}</span>
        </div>
        <div class="cms-field w-half">
          <span class="cms-label">Fee examples</span>
          <ul class="bk-examples">
            <li v-for="x in feeExamples" :key="x.value">Order of {{ usd(x.value) }}: fee {{ usd(x.fee) }}</li>
          </ul>
          <span class="cms-hint">An estimate; the broker's fill decides the exact value.</span>
        </div>
      </div>

      <div class="bk-row bk-foot">
        <span class="cms-muted bk-note">{{ settings.updatedAtUtc ? `Last changed ${cmsDate(settings.updatedAtUtc)}` : 'Not changed yet' }}</span>
        <div v-if="canEdit" class="cms-chips">
          <button type="button" class="btn btn-secondary" :disabled="saving || !changed" @click="fill(settings)">Undo changes</button>
          <button type="submit" class="btn btn-primary" :disabled="saving || !changed">{{ saving ? 'Saving…' : 'Save settings' }}</button>
        </div>
        <span v-else class="cms-muted bk-note">You can read these settings; changing them needs the brokerage settings permission.</span>
      </div>
    </form>
  </div>
</template>

<style scoped>
.bk-row { display: flex; align-items: center; justify-content: space-between; gap: 1rem; flex-wrap: wrap; }
.bk-row > div:first-child { display: flex; flex-direction: column; gap: 0.25rem; min-width: 0; flex: 1 1 18rem; }
.bk-foot { border-top: 1px solid var(--border); padding-top: 1rem; }
.bk-examples { margin: 0; padding-left: 1.1rem; font-size: 0.875rem; display: flex; flex-direction: column; gap: 0.125rem; }
</style>
