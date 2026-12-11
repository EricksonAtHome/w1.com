<script setup lang="ts">
import { Landmark, Plus } from 'lucide-vue-next';
import type { LedgerCurrency, LedgerCurrencyList, LedgerEntitySummary } from '@arabicdiraco/sdk';

useHead({ title: 'General ledger' });

const client = useArabicDiracoClient();
const entities = ref<LedgerEntitySummary[]>([]);
const currencies = ref<LedgerCurrencyList | null>(null);
const loading = ref(true);
const error = ref('');
const notice = ref('');

async function load() {
  loading.value = true;
  error.value = '';
  try {
    entities.value = await client.ledger.entities();
    try {
      currencies.value = await client.ledger.currencies();
    } catch {
      currencies.value = null;
    }
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

// ---- currencies ----
const currencyOpen = ref(false);
const editingCurrency = ref<LedgerCurrency | null>(null);
const busy = ref(false);
const cform = reactive({ code: '', name: '', minorUnits: 2, isActive: true });
const cErrors = ref<Record<string, string>>({});
const cError = ref('');

function openCurrency(c?: LedgerCurrency) {
  editingCurrency.value = c ?? null;
  Object.assign(cform, c ? { code: c.code, name: c.name, minorUnits: c.minorUnits, isActive: c.isActive } : { code: '', name: '', minorUnits: 2, isActive: true });
  cErrors.value = {};
  cError.value = '';
  currencyOpen.value = true;
}

async function saveCurrency() {
  busy.value = true;
  cErrors.value = {};
  cError.value = '';
  try {
    if (editingCurrency.value) {
      await client.ledger.updateCurrency(editingCurrency.value.code, { name: cform.name.trim(), minorUnits: Number(cform.minorUnits), isActive: cform.isActive });
    } else {
      await client.ledger.createCurrency({ code: cform.code.trim(), name: cform.name.trim(), minorUnits: Number(cform.minorUnits) });
    }
    notice.value = 'Currency saved.';
    currencyOpen.value = false;
    await load();
  } catch (err) {
    cErrors.value = cmsFieldErrors(err);
    cError.value = errorMessage(err);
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
        <h1 class="cms-title">General ledger</h1>
        <p class="cms-desc">
          Double-entry bookkeeping per legal entity. Posted entries can't be changed or deleted; mistakes are corrected
          with a reversing entry. Balances and reports are calculated by the server from posted entries only.
        </p>
      </div>
    </div>

    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-if="notice" class="cms-success">{{ notice }}</p>
    <p v-if="loading" class="cms-muted">Loading…</p>

    <template v-else>
      <div v-if="!entities.length" class="cms-card cms-empty">
        <strong>No ledgers to show</strong>
        <span>Each legal entity has its own ledger. Create an entity first, or ask for access to its ledger.</span>
        <NuxtLink to="/legal/entities" class="btn btn-secondary">Legal entities</NuxtLink>
      </div>

      <div class="cms-grid">
        <NuxtLink v-for="e in entities" :key="e.key" :to="`/finance/ledger/${e.key}`" class="cms-tile">
          <div class="cms-tile-head">
            <span class="cms-tile-icon"><Landmark :size="16" /></span>
            <strong>{{ e.name }}</strong>
          </div>
          <span class="cms-muted">{{ e.countryCode }} · books in <span class="cms-mono">{{ e.functionalCurrency }}</span></span>
          <div class="cms-chips">
            <span v-if="e.status !== 'active'" class="cms-badge archived">Inactive entity</span>
            <span class="cms-badge">{{ e.accountCount }} accounts</span>
            <span class="cms-badge published">{{ e.postedCount }} posted</span>
            <span v-if="e.draftCount" class="cms-badge changed">{{ e.draftCount }} {{ e.draftCount === 1 ? 'draft' : 'drafts' }}</span>
          </div>
        </NuxtLink>
      </div>

      <section v-if="currencies" class="cms-card">
        <div class="lg-section-head">
          <div>
            <h2 class="cms-card-title">Currencies</h2>
            <p class="cms-card-desc">Amounts are stored as whole units of each currency's smallest unit, so nothing is lost to rounding.</p>
          </div>
          <button v-if="currencies.canCreate" type="button" class="btn btn-secondary btn-sm" @click="openCurrency()"><Plus :size="14" /> Add currency</button>
        </div>
        <div class="cms-table-wrap">
          <table class="cms-table">
            <thead><tr><th>Code</th><th>Name</th><th>Decimals</th><th>Status</th><th /></tr></thead>
            <tbody>
              <tr v-for="c in currencies.items" :key="c.code">
                <td class="cms-mono">{{ c.code }}</td>
                <td>{{ c.name }}</td>
                <td>{{ c.minorUnits }}</td>
                <td>
                  <span class="cms-badge" :class="c.isActive ? 'published' : 'archived'">{{ c.isActive ? 'Active' : 'Inactive' }}</span>
                  <span v-if="c.inUse" class="cms-badge">In use</span>
                </td>
                <td class="lg-right">
                  <button v-if="currencies.canUpdate" type="button" class="btn btn-ghost btn-sm" @click="openCurrency(c)">Edit</button>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>
    </template>

    <AppModal :open="currencyOpen" :title="editingCurrency ? `Edit ${editingCurrency.code}` : 'Add currency'" size="sm" :busy="busy" @close="currencyOpen = false">
      <form id="lg-currency" class="cms-form" @submit.prevent="saveCurrency">
        <div class="cms-field w-half" :class="{ 'has-error': cErrors.code }">
          <label class="cms-label" for="lg-c-code">ISO code<span class="req">*</span></label>
          <input id="lg-c-code" v-model="cform.code" class="form-input cms-mono" maxlength="3" placeholder="CHF" :disabled="!!editingCurrency" />
          <span v-if="cErrors.code" class="cms-field-error">{{ cErrors.code }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': cErrors.minorUnits }">
          <label class="cms-label" for="lg-c-units">Decimals</label>
          <select id="lg-c-units" v-model.number="cform.minorUnits" class="form-input cms-select" :disabled="editingCurrency?.inUse">
            <option v-for="n in [0, 1, 2, 3, 4]" :key="n" :value="n">{{ n }}</option>
          </select>
          <span v-if="editingCurrency?.inUse" class="cms-hint">Fixed: amounts use this currency.</span>
          <span v-if="cErrors.minorUnits" class="cms-field-error">{{ cErrors.minorUnits }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': cErrors.name }">
          <label class="cms-label" for="lg-c-name">Name<span class="req">*</span></label>
          <input id="lg-c-name" v-model="cform.name" class="form-input" placeholder="Swiss franc" />
          <span v-if="cErrors.name" class="cms-field-error">{{ cErrors.name }}</span>
        </div>
        <label v-if="editingCurrency" class="cms-check-row w-full"><input v-model="cform.isActive" type="checkbox" /> Active</label>
        <span v-if="cErrors.isActive" class="cms-field-error w-full">{{ cErrors.isActive }}</span>
        <p v-if="cError && !Object.keys(cErrors).length" class="cms-error w-full">{{ cError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="busy" @click="currencyOpen = false">Cancel</button>
        <button type="submit" form="lg-currency" class="btn btn-primary" :disabled="busy || !cform.name.trim() || (!editingCurrency && cform.code.trim().length !== 3)">Save</button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.lg-section-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 1rem; flex-wrap: wrap; margin-bottom: 0.75rem; }
.lg-right { text-align: right; }
</style>
