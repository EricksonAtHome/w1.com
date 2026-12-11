<script setup lang="ts">
import { Building2, Landmark, Pencil, Plus } from 'lucide-vue-next';
import type { LedgerCurrency, LegalEntity, LegalEntityInput, LegalEntityList } from '@arabicdiraco/sdk';

useHead({ title: 'Legal entities' });

const client = useArabicDiracoClient();
const { load: loadRegistry } = useCmsRegistry();
const route = useRoute();

const list = ref<LegalEntityList | null>(null);
const currencies = ref<LedgerCurrency[]>([]);
const loading = ref(true);
const error = ref('');
const notice = ref('');
const countries = countryOptions();

async function load() {
  loading.value = true;
  error.value = '';
  try {
    list.value = await client.legalEntities.list();
    try {
      currencies.value = (await client.ledger.currencies()).items.filter((c) => c.isActive);
    } catch {
      currencies.value = [];
    }
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

// ---- create and edit popup ----
const editing = ref<LegalEntity | null>(null);
const open = ref(false);
const saving = ref(false);
const form = reactive({
  key: '', name: '', legalName: '', countryCode: 'AE', registrationNumber: '', taxNumber: '', address: '',
  functionalCurrency: 'AED', fiscalYearStartMonth: 1, timeZone: 'Asia/Dubai', status: 'active' as 'active' | 'inactive',
});
const keyTouched = ref(false);
const formErrors = ref<Record<string, string>>({});
const formError = ref('');

watch(() => form.name, (name) => {
  if (!editing.value && !keyTouched.value) form.key = slugify(name.replace(/^diraco\s+/i, 'diraco ')).slice(0, 32).replace(/-+$/, '');
});

function openNew() {
  editing.value = null;
  Object.assign(form, {
    key: '', name: '', legalName: '', countryCode: 'AE', registrationNumber: '', taxNumber: '', address: '',
    functionalCurrency: 'AED', fiscalYearStartMonth: 1, timeZone: 'Asia/Dubai', status: 'active',
  });
  keyTouched.value = false;
  formErrors.value = {};
  formError.value = '';
  open.value = true;
}

function openEdit(e: LegalEntity) {
  editing.value = e;
  Object.assign(form, {
    key: e.key, name: e.name, legalName: e.legalName, countryCode: e.countryCode, registrationNumber: e.registrationNumber ?? '',
    taxNumber: e.taxNumber ?? '', address: e.address ?? '', functionalCurrency: e.functionalCurrency,
    fiscalYearStartMonth: e.fiscalYearStartMonth, timeZone: e.timeZone, status: e.status === 'inactive' ? 'inactive' : 'active',
  });
  formErrors.value = {};
  formError.value = '';
  open.value = true;
}

async function save() {
  saving.value = true;
  formErrors.value = {};
  formError.value = '';
  const body: LegalEntityInput = {
    name: form.name.trim(), legalName: form.legalName.trim(), countryCode: form.countryCode.trim(),
    registrationNumber: form.registrationNumber.trim() || null, taxNumber: form.taxNumber.trim() || null, address: form.address.trim() || null,
    functionalCurrency: form.functionalCurrency, fiscalYearStartMonth: Number(form.fiscalYearStartMonth), timeZone: form.timeZone.trim(),
  };
  try {
    if (editing.value) {
      await client.legalEntities.update(editing.value.key, { ...body, status: form.status });
      notice.value = `${body.name} saved.`;
    } else {
      const created = await client.legalEntities.create({ ...body, key: form.key.trim() });
      notice.value = `${created.name} created. Link it to its products on each product's Settings tab.`;
      await loadRegistry(true);
    }
    open.value = false;
    await load();
  } catch (err) {
    formErrors.value = cmsFieldErrors(err);
    formError.value = errorMessage(err);
  } finally {
    saving.value = false;
  }
}

const liveProducts = (e: LegalEntity) => e.products.filter((p) => p.status === 'active' || p.status === 'maintenance');

onMounted(async () => {
  await load();
  if (route.query.new && list.value?.canCreate) openNew();
});
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">Legal entities</h1>
        <p class="cms-desc">
          The companies of the group. Each product is operated by one entity, and each entity keeps its own ledger,
          currency and fiscal year. A product can only go live once its entity is set.
        </p>
      </div>
      <button v-if="list?.canCreate" type="button" class="btn btn-primary" @click="openNew"><Plus :size="16" /> New entity</button>
    </div>

    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-if="notice" class="cms-success">{{ notice }}</p>
    <p v-if="loading" class="cms-muted">Loading…</p>

    <template v-else-if="list">
      <div v-if="!list.items.length" class="cms-card cms-empty">
        <strong>No legal entities yet</strong>
        <span>Add the company that operates your products, such as DIRACO UAE, with its country and currency.</span>
        <button v-if="list.canCreate" type="button" class="btn btn-primary" @click="openNew"><Plus :size="16" /> New entity</button>
      </div>

      <div class="cms-grid">
        <div v-for="e in list.items" :key="e.id" class="cms-card le-card" :class="{ off: e.status !== 'active' }">
          <div class="cms-tile-head">
            <span class="cms-tile-icon"><Building2 :size="16" /></span>
            <strong>{{ e.name }}</strong>
            <button v-if="e.access.canUpdate" type="button" class="cms-icon-btn le-edit" :aria-label="`Edit ${e.name}`" @click="openEdit(e)"><Pencil :size="15" /></button>
          </div>
          <span class="cms-muted">{{ e.legalName }}</span>
          <dl class="le-facts">
            <div><dt>Country</dt><dd>{{ countries.find((c) => c.code === e.countryCode)?.name ?? e.countryCode }}</dd></div>
            <div><dt>Currency</dt><dd class="cms-mono">{{ e.functionalCurrency }}</dd></div>
            <div><dt>Fiscal year starts</dt><dd>{{ monthNames[e.fiscalYearStartMonth - 1] }}</dd></div>
            <div><dt>Time zone</dt><dd><WrapText :text="e.timeZone" after="/" /></dd></div>
            <div v-if="e.registrationNumber"><dt>Registration</dt><dd class="cms-mono">{{ e.registrationNumber }}</dd></div>
            <div v-if="e.taxNumber"><dt>Tax number</dt><dd class="cms-mono">{{ e.taxNumber }}</dd></div>
          </dl>
          <div class="cms-chips">
            <span v-if="e.status !== 'active'" class="cms-badge archived">Inactive</span>
            <span v-if="!e.products.length" class="cms-badge">No products</span>
            <NuxtLink v-for="p in e.products" :key="p.key" :to="`/products/${p.key}`" class="cms-badge" :class="productStatusBadge(p.status)">
              {{ p.name }}
            </NuxtLink>
          </div>
          <NuxtLink v-if="e.access.canReadLedger" :to="`/finance/ledger/${e.key}`" class="btn btn-secondary btn-sm le-ledger"><Landmark :size="14" /> General ledger</NuxtLink>
        </div>
      </div>
    </template>

    <AppModal :open="open" :title="editing ? `Edit ${editing.name}` : 'New legal entity'"
              :description="editing ? undefined : 'The identifier and, once the ledger has entries, the currency and fiscal year are fixed.'"
              :busy="saving" @close="open = false">
      <form id="le-form" class="cms-form" @submit.prevent="save">
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.name }">
          <label class="cms-label" for="le-name">Name<span class="req">*</span></label>
          <input id="le-name" v-model="form.name" class="form-input" placeholder="DIRACO UAE" required autofocus />
          <span v-if="formErrors.name" class="cms-field-error">{{ formErrors.name }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.key }">
          <label class="cms-label" for="le-key">Identifier<span v-if="!editing" class="req">*</span></label>
          <input id="le-key" v-model="form.key" class="form-input cms-mono" placeholder="diraco-uae" maxlength="32" :disabled="!!editing" @input="keyTouched = true" />
          <span v-if="!editing" class="cms-hint">Used in permissions and the API. It can't be changed later.</span>
          <span v-if="formErrors.key" class="cms-field-error">{{ formErrors.key }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': formErrors.legalName }">
          <label class="cms-label" for="le-legal">Registered name<span class="req">*</span></label>
          <input id="le-legal" v-model="form.legalName" class="form-input" placeholder="DIRACO Holding FZ-LLC" />
          <span v-if="formErrors.legalName" class="cms-field-error">{{ formErrors.legalName }}</span>
        </div>
        <div class="cms-field w-third" :class="{ 'has-error': formErrors.countryCode }">
          <label class="cms-label" for="le-country">Country<span class="req">*</span></label>
          <input id="le-country" v-model="form.countryCode" class="form-input cms-mono" list="le-countries" maxlength="2" placeholder="AE" />
          <datalist id="le-countries"><option v-for="c in countries" :key="c.code" :value="c.code">{{ c.name }}</option></datalist>
          <span v-if="formErrors.countryCode" class="cms-field-error">{{ formErrors.countryCode }}</span>
        </div>
        <div class="cms-field w-third" :class="{ 'has-error': formErrors.functionalCurrency }">
          <label class="cms-label" for="le-currency">Currency<span class="req">*</span></label>
          <select id="le-currency" v-model="form.functionalCurrency" class="form-input cms-select" :disabled="editing?.currencyLocked">
            <option v-if="!currencies.some((c) => c.code === form.functionalCurrency)" :value="form.functionalCurrency">{{ form.functionalCurrency }}</option>
            <option v-for="c in currencies" :key="c.code" :value="c.code">{{ c.code }} · {{ c.name }}</option>
          </select>
          <span v-if="editing?.currencyLocked" class="cms-hint">Fixed: the ledger has entries.</span>
          <span v-if="formErrors.functionalCurrency" class="cms-field-error">{{ formErrors.functionalCurrency }}</span>
        </div>
        <div class="cms-field w-third" :class="{ 'has-error': formErrors.fiscalYearStartMonth }">
          <label class="cms-label" for="le-fy">Fiscal year starts</label>
          <select id="le-fy" v-model.number="form.fiscalYearStartMonth" class="form-input cms-select" :disabled="editing?.currencyLocked">
            <option v-for="(m, i) in monthNames" :key="m" :value="i + 1">{{ m }}</option>
          </select>
          <span v-if="formErrors.fiscalYearStartMonth" class="cms-field-error">{{ formErrors.fiscalYearStartMonth }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.timeZone }">
          <label class="cms-label" for="le-tz">Time zone<span class="req">*</span></label>
          <input id="le-tz" v-model="form.timeZone" class="form-input" list="le-zones" placeholder="Asia/Dubai" />
          <datalist id="le-zones"><option v-for="z in commonTimeZones" :key="z" :value="z" /></datalist>
          <span v-if="formErrors.timeZone" class="cms-field-error">{{ formErrors.timeZone }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.registrationNumber }">
          <label class="cms-label" for="le-reg">Registration number</label>
          <input id="le-reg" v-model="form.registrationNumber" class="form-input cms-mono" />
          <span v-if="formErrors.registrationNumber" class="cms-field-error">{{ formErrors.registrationNumber }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.taxNumber }">
          <label class="cms-label" for="le-tax">Tax number</label>
          <input id="le-tax" v-model="form.taxNumber" class="form-input cms-mono" />
          <span v-if="formErrors.taxNumber" class="cms-field-error">{{ formErrors.taxNumber }}</span>
        </div>
        <div v-if="editing" class="cms-field w-half" :class="{ 'has-error': formErrors.status }">
          <label class="cms-label" for="le-status">Status</label>
          <select id="le-status" v-model="form.status" class="form-input cms-select">
            <option value="active">Active</option>
            <option value="inactive">Inactive</option>
          </select>
          <span v-if="editing && liveProducts(editing).length" class="cms-hint">It operates live products, so it stays active.</span>
          <span v-if="formErrors.status" class="cms-field-error">{{ formErrors.status }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': formErrors.address }">
          <label class="cms-label" for="le-address">Registered address</label>
          <textarea id="le-address" v-model="form.address" class="form-input" rows="2" maxlength="500" />
          <span v-if="formErrors.address" class="cms-field-error">{{ formErrors.address }}</span>
        </div>
        <p v-if="formError && !Object.keys(formErrors).length" class="cms-error w-full">{{ formError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="saving" @click="open = false">Cancel</button>
        <button type="submit" form="le-form" class="btn btn-primary" :disabled="saving || !form.name.trim() || (!editing && !form.key.trim())">
          {{ saving ? 'Saving…' : editing ? 'Save' : 'Create entity' }}
        </button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.le-card { display: flex; flex-direction: column; gap: 0.5rem; }
.le-card.off { opacity: 0.7; }
.le-edit { margin-left: auto; }
.le-facts { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 0.375rem 1rem; margin: 0.25rem 0; font-size: 0.8125rem; }
.le-facts dt { color: var(--muted-foreground); font-size: 0.75rem; }
.le-facts dd { margin: 0; overflow-wrap: anywhere; }
.le-ledger { align-self: flex-start; margin-top: 0.25rem; }
.cms-chips a { text-decoration: none; }
@media (max-width: 640px) {
  .cms-form > .w-half, .cms-form > .w-third { grid-column: span 6; }
}
</style>
