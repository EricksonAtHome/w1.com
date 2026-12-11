<script setup lang="ts">
import { Plus, Search, Shuffle } from 'lucide-vue-next';
import type { BrokerageInstrument, BrokerageInstrumentInput } from '@arabicdiraco/sdk';

useHead({ title: 'Brokerage instruments' });

const client = useArabicDiracoClient();
const { access, loadAccess } = useBrokerageAccess();

const items = ref<BrokerageInstrument[]>([]);
const search = ref('');
const loading = ref(true);
const error = ref('');
const notice = ref('');
const stepping = ref(false);

async function load() {
  error.value = '';
  try {
    items.value = await client.brokerage.adminInstruments(search.value.trim() || undefined);
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

let timer: ReturnType<typeof setTimeout> | undefined;
watch(search, () => {
  clearTimeout(timer);
  timer = setTimeout(load, 250);
});

async function step() {
  stepping.value = true;
  error.value = '';
  try {
    const result = await client.brokerage.stepMarket();
    notice.value = `${result.moved} simulated ${result.moved === 1 ? 'price' : 'prices'} moved one step; working orders were checked against them.`;
    await load();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    stepping.value = false;
  }
}

// ---- add or edit ----
type Form = {
  symbol: string; name: string; kind: string; exchange: string; isin: string; sector: string;
  quantityDecimals: number; priceTick: number; status: string; simulationBehaviour: string; startPrice: number | null;
};
const blank = (): Form => ({
  symbol: '', name: '', kind: 'stock', exchange: 'XNAS', isin: '', sector: '',
  quantityDecimals: 4, priceTick: 0.01, status: 'active', simulationBehaviour: 'fill', startPrice: null,
});
const formOpen = ref(false);
const editing = ref<BrokerageInstrument | null>(null);
const form = reactive<Form>(blank());
const formErrors = ref<Record<string, string>>({});
const formError = ref('');
const saving = ref(false);

function openAdd() {
  editing.value = null;
  Object.assign(form, blank());
  formErrors.value = {};
  formError.value = '';
  formOpen.value = true;
}

function openEdit(i: BrokerageInstrument) {
  editing.value = i;
  Object.assign(form, {
    symbol: i.symbol, name: i.name, kind: i.kind, exchange: i.exchange, isin: i.isin ?? '', sector: i.sector ?? '',
    quantityDecimals: i.quantityDecimals, priceTick: i.priceTick, status: i.status, simulationBehaviour: i.simulationBehaviour, startPrice: null,
  });
  formErrors.value = {};
  formError.value = '';
  formOpen.value = true;
}

async function saveForm() {
  saving.value = true;
  formErrors.value = {};
  formError.value = '';
  const input: BrokerageInstrumentInput = {
    name: form.name, kind: form.kind, isin: form.isin, sector: form.sector,
    quantityDecimals: Number(form.quantityDecimals), priceTick: Number(form.priceTick),
    status: form.status as BrokerageInstrumentInput['status'],
    simulationBehaviour: form.simulationBehaviour as BrokerageInstrumentInput['simulationBehaviour'],
  };
  try {
    if (editing.value) {
      const saved = await client.brokerage.updateInstrument(editing.value.symbol, input);
      notice.value = `${saved.symbol} is saved.`;
    } else {
      const saved = await client.brokerage.createInstrument({
        ...input, symbol: form.symbol, exchange: form.exchange, currency: 'USD',
        startPrice: form.startPrice == null || String(form.startPrice) === '' ? undefined : Number(form.startPrice),
      });
      notice.value = `${saved.symbol} is added with a simulated price history.`;
    }
    formOpen.value = false;
    await load();
  } catch (err) {
    formErrors.value = cmsFieldErrors(err);
    formError.value = errorMessage(err);
  } finally {
    saving.value = false;
  }
}

// ---- set a price by hand ----
const priceFor = ref<BrokerageInstrument | null>(null);
const price = ref<number | null>(null);
const priceError = ref('');
const priceErrors = ref<Record<string, string>>({});

function openPrice(i: BrokerageInstrument) {
  priceFor.value = i;
  price.value = i.quote?.price ?? null;
  priceError.value = '';
  priceErrors.value = {};
}

async function savePrice() {
  if (!priceFor.value) return;
  saving.value = true;
  priceError.value = '';
  priceErrors.value = {};
  try {
    const saved = await client.brokerage.setPrice(priceFor.value.symbol, Number(price.value));
    notice.value = `${saved.symbol} is now ${brokeragePrice(saved.quote?.price, saved.currency)}; working orders were checked against it.`;
    priceFor.value = null;
    await load();
  } catch (err) {
    priceErrors.value = cmsFieldErrors(err);
    priceError.value = errorMessage(err);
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
        <h1 class="cms-title">Instruments</h1>
        <p class="cms-desc">Stocks and ETFs customers can trade with practice money. Prices are simulated: they move by themselves, and you can set one by hand to test limit and stop orders.</p>
      </div>
      <div class="cms-chips">
        <button v-if="access?.updateInstruments" type="button" class="btn btn-secondary" :disabled="stepping" @click="step">
          <Shuffle :size="15" /> {{ stepping ? 'Moving…' : 'Move prices one step' }}
        </button>
        <button v-if="access?.createInstruments" type="button" class="btn btn-primary" @click="openAdd"><Plus :size="15" /> Add instrument</button>
      </div>
    </div>

    <div class="cms-toolbar bk-filters">
      <div class="bk-search">
        <Search :size="15" />
        <input v-model="search" class="form-input" type="search" placeholder="Symbol or name" aria-label="Search instruments" />
      </div>
    </div>

    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-if="notice" class="cms-success">{{ notice }}</p>
    <p v-if="loading" class="cms-muted">Loading…</p>

    <template v-else>
      <div v-if="!items.length" class="cms-card cms-empty">
        <strong>{{ search ? 'No instrument matches' : 'No instruments yet' }}</strong>
        <span>{{ search ? 'Try another symbol or name.' : 'Add the first stock or ETF.' }}</span>
      </div>
      <div v-else class="cms-table-wrap">
        <table class="cms-table">
          <thead>
            <tr><th>Instrument</th><th>Status</th><th class="bk-num">Price</th><th class="bk-num">Today</th><th>Practice broker</th><th>Trading unit</th><th v-if="access?.updateInstruments" aria-label="Actions"></th></tr>
          </thead>
          <tbody>
            <tr v-for="i in items" :key="i.id">
              <td>
                <strong>{{ i.symbol }}</strong> <span class="cms-muted">· {{ i.kind === 'etf' ? 'ETF' : 'Stock' }} · {{ i.exchange }}</span>
                <span class="cms-muted bk-sub">{{ i.name }}<template v-if="i.sector"> · {{ i.sector }}</template></span>
              </td>
              <td><span class="cms-badge" :class="brokerageInstrumentStatusBadge(i.status)">{{ brokerageInstrumentStatusLabel[i.status] ?? i.status }}</span></td>
              <td class="bk-num">{{ brokeragePrice(i.quote?.price, i.currency) }}<span v-if="i.quote" class="cms-muted bk-sub">{{ cmsDate(i.quote.atUtc) }}</span></td>
              <td class="bk-num" :class="brokerageTrend(i.quote?.changePercent)">{{ brokeragePercent(i.quote?.changePercent) }}</td>
              <td>{{ brokerageBehaviourLabel[i.simulationBehaviour] ?? i.simulationBehaviour }}</td>
              <td>{{ i.quantityDecimals ? `${1 / 10 ** i.quantityDecimals} share` : 'Whole shares' }}<span class="cms-muted bk-sub">price step {{ i.priceTick }}</span></td>
              <td v-if="access?.updateInstruments">
                <div class="bk-actions">
                  <button type="button" class="btn btn-secondary btn-sm" @click="openPrice(i)">Set price</button>
                  <button type="button" class="btn btn-secondary btn-sm" @click="openEdit(i)">Edit</button>
                </div>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
    </template>

    <AppModal :open="formOpen" :title="editing ? `Edit ${editing.symbol}` : 'Add an instrument'" :busy="saving" size="md" @close="formOpen = false">
      <form id="bk-instrument" class="cms-form" @submit.prevent="saveForm">
        <template v-if="!editing">
          <div class="cms-field w-half" :class="{ 'has-error': formErrors.symbol }">
            <label class="cms-label" for="bk-symbol">Symbol<span class="req">*</span></label>
            <input id="bk-symbol" v-model="form.symbol" class="form-input cms-mono" maxlength="12" autocapitalize="characters" placeholder="AAPL" />
            <span v-if="formErrors.symbol" class="cms-field-error">{{ formErrors.symbol }}</span>
          </div>
          <div class="cms-field w-half" :class="{ 'has-error': formErrors.exchange }">
            <label class="cms-label" for="bk-exchange">Exchange<span class="req">*</span></label>
            <input id="bk-exchange" v-model="form.exchange" class="form-input cms-mono" maxlength="4" autocapitalize="characters" placeholder="XNAS" />
            <span class="cms-hint">Market identifier code: XNAS, XNYS, ARCX…</span>
            <span v-if="formErrors.exchange" class="cms-field-error">{{ formErrors.exchange }}</span>
          </div>
        </template>
        <div class="cms-field w-full" :class="{ 'has-error': formErrors.name }">
          <label class="cms-label" for="bk-name">Name<span class="req">*</span></label>
          <input id="bk-name" v-model="form.name" class="form-input" maxlength="120" placeholder="Apple Inc." />
          <span v-if="formErrors.name" class="cms-field-error">{{ formErrors.name }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.kind }">
          <label class="cms-label" for="bk-kind">Kind</label>
          <select id="bk-kind" v-model="form.kind" class="form-input cms-select"><option value="stock">Stock</option><option value="etf">ETF</option></select>
          <span v-if="formErrors.kind" class="cms-field-error">{{ formErrors.kind }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.sector }">
          <label class="cms-label" for="bk-sector">Sector</label>
          <input id="bk-sector" v-model="form.sector" class="form-input" maxlength="60" placeholder="Technology" />
          <span v-if="formErrors.sector" class="cms-field-error">{{ formErrors.sector }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.isin }">
          <label class="cms-label" for="bk-isin">ISIN</label>
          <input id="bk-isin" v-model="form.isin" class="form-input cms-mono" maxlength="12" autocapitalize="characters" placeholder="US0378331005" />
          <span v-if="formErrors.isin" class="cms-field-error">{{ formErrors.isin }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.currency }">
          <label class="cms-label" for="bk-currency">Currency</label>
          <input id="bk-currency" class="form-input" value="USD" disabled />
          <span class="cms-hint">The practice brokerage trades in US dollars for now.</span>
          <span v-if="formErrors.currency" class="cms-field-error">{{ formErrors.currency }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.quantityDecimals }">
          <label class="cms-label" for="bk-decimals">Share decimals</label>
          <input id="bk-decimals" v-model.number="form.quantityDecimals" class="form-input" type="number" min="0" max="6" step="1" />
          <span class="cms-hint">0 is whole shares only; 4 allows 0.0001 of a share.</span>
          <span v-if="formErrors.quantityDecimals" class="cms-field-error">{{ formErrors.quantityDecimals }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.priceTick }">
          <label class="cms-label" for="bk-tick">Price step</label>
          <input id="bk-tick" v-model.number="form.priceTick" class="form-input" type="number" min="0.0001" max="1" step="0.0001" />
          <span v-if="formErrors.priceTick" class="cms-field-error">{{ formErrors.priceTick }}</span>
        </div>
        <div v-if="editing" class="cms-field w-half" :class="{ 'has-error': formErrors.status }">
          <label class="cms-label" for="bk-status">Status</label>
          <select id="bk-status" v-model="form.status" class="form-input cms-select">
            <option v-for="(label, key) in brokerageInstrumentStatusLabel" :key="key" :value="key">{{ label }}</option>
          </select>
          <span class="cms-hint">Halted: orders wait and nothing fills. Delisted: no new orders; cancel the working ones on the Orders page.</span>
          <span v-if="formErrors.status" class="cms-field-error">{{ formErrors.status }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.simulationBehaviour }">
          <label class="cms-label" for="bk-behaviour">Practice broker</label>
          <select id="bk-behaviour" v-model="form.simulationBehaviour" class="form-input cms-select">
            <option v-for="(label, key) in brokerageBehaviourLabel" :key="key" :value="key">{{ label }}</option>
          </select>
          <span class="cms-hint">How the simulated broker answers, to test partial fills and rejections.</span>
          <span v-if="formErrors.simulationBehaviour" class="cms-field-error">{{ formErrors.simulationBehaviour }}</span>
        </div>
        <div v-if="!editing" class="cms-field w-half" :class="{ 'has-error': formErrors.startPrice }">
          <label class="cms-label" for="bk-start">Starting price (USD)<span class="req">*</span></label>
          <input id="bk-start" v-model.number="form.startPrice" class="form-input" type="number" min="0.01" step="0.01" placeholder="190.00" />
          <span class="cms-hint">A year of simulated daily prices is made around it.</span>
          <span v-if="formErrors.startPrice" class="cms-field-error">{{ formErrors.startPrice }}</span>
        </div>
        <p v-if="formError && !Object.keys(formErrors).length" class="cms-error w-full">{{ formError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="saving" @click="formOpen = false">Cancel</button>
        <button type="submit" form="bk-instrument" class="btn btn-primary" :disabled="saving">{{ saving ? 'Saving…' : editing ? 'Save' : 'Add instrument' }}</button>
      </template>
    </AppModal>

    <AppModal :open="!!priceFor" :title="priceFor ? `Set the price of ${priceFor.symbol}` : 'Set price'" :busy="saving" size="sm" @close="priceFor = null">
      <form id="bk-price" class="cms-form" @submit.prevent="savePrice">
        <div class="cms-field w-full" :class="{ 'has-error': priceErrors.price }">
          <label class="cms-label" for="bk-price-input">New simulated price (USD)</label>
          <input id="bk-price-input" v-model.number="price" class="form-input" type="number" min="0" :step="priceFor?.priceTick ?? 0.01" />
          <span class="cms-hint">Only for practice: working limit and stop orders are checked against it at once.</span>
          <span v-if="priceErrors.price" class="cms-field-error">{{ priceErrors.price }}</span>
        </div>
        <p v-if="priceError && !Object.keys(priceErrors).length" class="cms-error w-full">{{ priceError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="saving" @click="priceFor = null">Cancel</button>
        <button type="submit" form="bk-price" class="btn btn-primary" :disabled="saving || !price">{{ saving ? 'Saving…' : 'Set price' }}</button>
      </template>
    </AppModal>
  </div>
</template>
