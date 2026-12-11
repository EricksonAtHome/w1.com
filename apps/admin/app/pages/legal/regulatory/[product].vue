<script setup lang="ts">
import { AlertTriangle, Pencil, Plus, RotateCcw, Trash2 } from 'lucide-vue-next';
import type { Product, RegulatoryCatalog, RegulatoryDecision, RegulatoryList, RegulatoryRequirement, RegulatoryRequirementInput } from '@arabicdiraco/sdk';

const route = useRoute();
const client = useArabicDiracoClient();
const productKey = computed(() => String(route.params.product));

const list = ref<RegulatoryList | null>(null);
const catalog = ref<RegulatoryCatalog | null>(null);
const product = ref<Product | null>(null);
const loading = ref(true);
const error = ref('');
const notice = ref('');

const productName = computed(() => product.value?.name ?? list.value?.items[0]?.productName ?? productKey.value);
useHead(() => ({ title: `Regulatory register · ${productName.value}` }));

async function load() {
  loading.value = true;
  error.value = '';
  try {
    [list.value, catalog.value] = await Promise.all([client.regulatory.list(productKey.value), client.regulatory.catalog()]);
    try {
      product.value = await client.products.get(productKey.value);
    } catch {
      product.value = null; // The register can be readable without the product page.
    }
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

const filter = ref<'all' | 'blocking' | 'open' | 'decided'>('all');
const items = computed(() => (list.value?.items ?? []).filter((r) => {
  if (filter.value === 'blocking') return r.isRequiredForLaunch && !r.satisfied;
  if (filter.value === 'open') return r.status === 'open' || r.status === 'in_review';
  if (filter.value === 'decided') return ['approved', 'rejected', 'not_applicable'].includes(r.status);
  return true;
}));
const blockingCount = computed(() => (list.value?.items ?? []).filter((r) => r.isRequiredForLaunch && !r.satisfied).length);

// ---- add and edit ----
const editing = ref<RegulatoryRequirement | null>(null);
const formOpen = ref(false);
const busy = ref(false);
const form = reactive({
  jurisdiction: '', category: 'licence', title: '', description: '', regulator: '', reference: '', evidenceReference: '',
  isRequiredForLaunch: true, validUntil: '',
});
const formErrors = ref<Record<string, string>>({});
const formError = ref('');

function openNew() {
  editing.value = null;
  Object.assign(form, {
    jurisdiction: product.value?.legalEntity?.countryCode ?? '', category: 'licence', title: '', description: '', regulator: '',
    reference: '', evidenceReference: '', isRequiredForLaunch: true, validUntil: '',
  });
  formErrors.value = {};
  formError.value = '';
  formOpen.value = true;
}

function openEdit(r: RegulatoryRequirement) {
  editing.value = r;
  Object.assign(form, {
    jurisdiction: r.jurisdiction, category: r.category, title: r.title, description: r.description ?? '', regulator: r.regulator ?? '',
    reference: r.reference ?? '', evidenceReference: r.evidenceReference ?? '', isRequiredForLaunch: r.isRequiredForLaunch,
    validUntil: r.validUntilUtc ? r.validUntilUtc.slice(0, 10) : '',
  });
  formErrors.value = {};
  formError.value = '';
  formOpen.value = true;
}

async function save() {
  busy.value = true;
  formErrors.value = {};
  formError.value = '';
  const body: RegulatoryRequirementInput = {
    jurisdiction: form.jurisdiction.trim(), category: form.category, title: form.title.trim(), description: form.description.trim() || null,
    regulator: form.regulator.trim() || null, reference: form.reference.trim() || null, evidenceReference: form.evidenceReference.trim() || null,
    isRequiredForLaunch: form.isRequiredForLaunch,
  };
  if (form.validUntil) body.validUntilUtc = `${form.validUntil}T00:00:00Z`;
  else if (editing.value?.validUntilUtc) body.clearValidUntil = true;
  try {
    if (editing.value) {
      const saved = await client.regulatory.update(productKey.value, editing.value.id, body);
      notice.value = saved.status === 'in_review' && editing.value.status !== 'in_review'
        ? 'Saved. The item changed after its decision, so it is back in review.'
        : 'Saved.';
    } else {
      await client.regulatory.create(productKey.value, body);
      notice.value = 'Item added.';
    }
    formOpen.value = false;
    await load();
  } catch (err) {
    formErrors.value = cmsFieldErrors(err);
    formError.value = errorMessage(err);
  } finally {
    busy.value = false;
  }
}

// ---- decide ----
const deciding = ref<RegulatoryRequirement | null>(null);
const decision = reactive({ value: 'approved' as RegulatoryDecision, note: '', validUntil: '' });
const decideErrors = ref<Record<string, string>>({});
const decideError = ref('');

function openDecide(r: RegulatoryRequirement) {
  deciding.value = r;
  Object.assign(decision, { value: 'approved', note: '', validUntil: r.validUntilUtc ? r.validUntilUtc.slice(0, 10) : '' });
  decideErrors.value = {};
  decideError.value = '';
}

async function decide() {
  if (!deciding.value) return;
  busy.value = true;
  decideErrors.value = {};
  decideError.value = '';
  try {
    await client.regulatory.decide(productKey.value, deciding.value.id, decision.value, decision.note.trim() || null,
      decision.value === 'approved' && decision.validUntil ? `${decision.validUntil}T00:00:00Z` : null);
    notice.value = `Decision recorded: ${regulatoryStatusLabel[decision.value]?.toLowerCase()}.`;
    deciding.value = null;
    await load();
  } catch (err) {
    decideErrors.value = cmsFieldErrors(err);
    decideError.value = errorMessage(err);
  } finally {
    busy.value = false;
  }
}

// ---- reopen and delete ----
const reopening = ref<RegulatoryRequirement | null>(null);
const reopenReason = ref('');
const reopenError = ref('');
async function reopen() {
  if (!reopening.value) return;
  busy.value = true;
  reopenError.value = '';
  try {
    await client.regulatory.reopen(productKey.value, reopening.value.id, reopenReason.value.trim());
    notice.value = 'Reopened. It needs a new decision.';
    reopening.value = null;
    await load();
  } catch (err) {
    reopenError.value = cmsFieldErrors(err).reason ?? errorMessage(err);
  } finally {
    busy.value = false;
  }
}

const removing = ref<RegulatoryRequirement | null>(null);
async function remove() {
  if (!removing.value) return;
  busy.value = true;
  try {
    await client.regulatory.delete(productKey.value, removing.value.id);
    notice.value = 'Item removed.';
    removing.value = null;
    await load();
  } catch (err) {
    error.value = errorMessage(err);
    removing.value = null;
  } finally {
    busy.value = false;
  }
}

const decided = (r: RegulatoryRequirement) => ['approved', 'rejected', 'not_applicable'].includes(r.status);

onMounted(async () => {
  await load();
  if (route.query.new && list.value?.canCreate) openNew();
});
</script>

<template>
  <div class="cms-page">
    <div class="cms-crumbs"><NuxtLink to="/legal/regulatory">Regulatory register</NuxtLink><span>/</span></div>

    <div class="cms-head">
      <div>
        <h1 class="cms-title">{{ productName }}</h1>
        <p class="cms-desc">
          <span v-if="product" class="cms-badge" :class="productStatusBadge(product.status)">{{ productStatusLabel[product.status] ?? product.status }}</span>
          <template v-if="product?.legalEntity"> Operated by {{ product.legalEntity.name }} ({{ product.legalEntity.countryCode }}).</template>
          A second person decides on each item; changing a decided item sends it back for review.
        </p>
      </div>
      <div class="cms-actions">
        <NuxtLink v-if="product" :to="`/products/${productKey}`" class="btn btn-secondary">Product</NuxtLink>
        <button v-if="list?.canCreate" type="button" class="btn btn-primary" @click="openNew"><Plus :size="16" /> Add item</button>
      </div>
    </div>

    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-if="notice" class="cms-success">{{ notice }}</p>
    <div v-if="blockingCount" class="cms-warning rg-warning">
      <AlertTriangle :size="16" />
      <span>{{ blockingCount }} {{ blockingCount === 1 ? 'item blocks' : 'items block' }} the launch until approved or marked not applicable.</span>
    </div>
    <p v-if="loading" class="cms-muted">Loading…</p>

    <template v-else-if="list">
      <div v-if="list.items.length" class="cms-tabs" role="tablist" aria-label="Filter items">
        <button v-for="f in (['all', 'blocking', 'open', 'decided'] as const)" :key="f" type="button" role="tab" class="cms-tab"
                :class="{ active: filter === f }" :aria-selected="filter === f" @click="filter = f">
          {{ { all: 'All', blocking: 'Blocking launch', open: 'To decide', decided: 'Decided' }[f] }}
        </button>
      </div>

      <div v-if="!list.items.length" class="cms-card cms-empty">
        <strong>Nothing recorded yet</strong>
        <span>Add what this product needs per jurisdiction: licences, registrations, policies and a legal review of regulated services.</span>
        <button v-if="list.canCreate" type="button" class="btn btn-primary" @click="openNew"><Plus :size="16" /> Add item</button>
      </div>
      <p v-else-if="!items.length" class="cms-muted">No items match this filter.</p>

      <div v-for="r in items" :key="r.id" class="cms-card rg-item">
        <div class="rg-head">
          <div class="rg-title">
            <strong>{{ r.title }}</strong>
            <span class="cms-hint">
              <span class="cms-mono">{{ r.jurisdiction }}</span> · {{ regulatoryCategoryLabel[r.category] ?? r.category }}
              <template v-if="r.regulator"> · {{ r.regulator }}</template>
              <template v-if="r.reference"> · <span class="cms-mono">{{ r.reference }}</span></template>
            </span>
          </div>
          <div class="cms-chips">
            <span class="cms-badge" :class="regulatoryStatusBadge(r.status, r.expired)">{{ r.expired ? 'Approval expired' : regulatoryStatusLabel[r.status] ?? r.status }}</span>
            <span v-if="r.isRequiredForLaunch" class="cms-badge" :class="{ danger: !r.satisfied }">Needed for launch</span>
            <span v-else class="cms-badge archived">Optional</span>
          </div>
        </div>
        <p v-if="r.description" class="rg-text">{{ r.description }}</p>
        <p v-if="r.evidenceReference" class="cms-hint">Evidence: <span class="cms-mono">{{ r.evidenceReference }}</span></p>
        <p v-if="r.validUntilUtc" class="cms-hint">Valid until {{ cmsDate(r.validUntilUtc, false) }}</p>
        <p v-if="r.reviewedAtUtc" class="cms-hint">
          Decided by {{ r.reviewedByEmail || 'someone' }} on {{ cmsDate(r.reviewedAtUtc) }}<template v-if="r.reviewNote">: “{{ r.reviewNote }}”</template>
        </p>
        <div class="cms-actions rg-actions">
          <button v-if="r.access.canDecide && !decided(r)" type="button" class="btn btn-primary btn-sm" @click="openDecide(r)">Decide…</button>
          <span v-else-if="!decided(r) && r.access.decideBlockedBecause" class="cms-hint">{{ r.access.decideBlockedBecause }}</span>
          <button v-if="r.access.canDecide && decided(r)" type="button" class="btn btn-ghost btn-sm" @click="reopening = r; reopenReason = ''; reopenError = ''">
            <RotateCcw :size="14" /> Reopen
          </button>
          <button v-if="r.access.canUpdate" type="button" class="btn btn-ghost btn-sm" @click="openEdit(r)"><Pencil :size="14" /> Edit</button>
          <button v-if="r.access.canDelete" type="button" class="cms-icon-btn" :aria-label="`Remove ${r.title}`" @click="removing = r"><Trash2 :size="15" /></button>
        </div>
      </div>
    </template>

    <AppModal :open="formOpen" :title="editing ? 'Edit item' : 'Add item'"
              :description="editing && decided(editing) ? 'This item has a decision. Saving a change sends it back for review.' : undefined"
              :busy="busy" @close="formOpen = false">
      <form id="rg-form" class="cms-form" @submit.prevent="save">
        <div class="cms-field w-full" :class="{ 'has-error': formErrors.title }">
          <label class="cms-label" for="rg-title">What is needed<span class="req">*</span></label>
          <input id="rg-title" v-model="form.title" class="form-input" placeholder="Insurance broker licence" autofocus />
          <span v-if="formErrors.title" class="cms-field-error">{{ formErrors.title }}</span>
        </div>
        <div class="cms-field w-third" :class="{ 'has-error': formErrors.jurisdiction }">
          <label class="cms-label" for="rg-jur">Jurisdiction<span class="req">*</span></label>
          <input id="rg-jur" v-model="form.jurisdiction" class="form-input cms-mono" placeholder="AE or AE-DU" maxlength="6" />
          <span class="cms-hint">A country, a region in it, or EU.</span>
          <span v-if="formErrors.jurisdiction" class="cms-field-error">{{ formErrors.jurisdiction }}</span>
        </div>
        <div class="cms-field w-third" :class="{ 'has-error': formErrors.category }">
          <label class="cms-label" for="rg-cat">Kind</label>
          <select id="rg-cat" v-model="form.category" class="form-input cms-select">
            <option v-for="c in catalog?.categories ?? Object.keys(regulatoryCategoryLabel)" :key="c" :value="c">{{ regulatoryCategoryLabel[c] ?? c }}</option>
          </select>
          <span v-if="formErrors.category" class="cms-field-error">{{ formErrors.category }}</span>
        </div>
        <div class="cms-field w-third" :class="{ 'has-error': formErrors.validUntilUtc }">
          <label class="cms-label" for="rg-until">Valid until</label>
          <input id="rg-until" v-model="form.validUntil" type="date" class="form-input" />
          <span v-if="formErrors.validUntilUtc" class="cms-field-error">{{ formErrors.validUntilUtc }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.regulator }">
          <label class="cms-label" for="rg-reg">Regulator</label>
          <input id="rg-reg" v-model="form.regulator" class="form-input" placeholder="Central Bank of the UAE" />
          <span v-if="formErrors.regulator" class="cms-field-error">{{ formErrors.regulator }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.reference }">
          <label class="cms-label" for="rg-ref">Licence or file number</label>
          <input id="rg-ref" v-model="form.reference" class="form-input cms-mono" />
          <span v-if="formErrors.reference" class="cms-field-error">{{ formErrors.reference }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': formErrors.evidenceReference }">
          <label class="cms-label" for="rg-ev">Evidence</label>
          <input id="rg-ev" v-model="form.evidenceReference" class="form-input" placeholder="Where the licence or opinion is kept, such as a document number" />
          <span v-if="formErrors.evidenceReference" class="cms-field-error">{{ formErrors.evidenceReference }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': formErrors.description }">
          <label class="cms-label" for="rg-desc">Notes</label>
          <textarea id="rg-desc" v-model="form.description" class="form-input" rows="3" maxlength="4000" />
          <span v-if="formErrors.description" class="cms-field-error">{{ formErrors.description }}</span>
        </div>
        <label class="cms-check-row w-full">
          <input v-model="form.isRequiredForLaunch" type="checkbox" />
          Needed for launch: the product can't go live until this is approved or not applicable
        </label>
        <span v-if="formErrors.isRequiredForLaunch" class="cms-field-error w-full">{{ formErrors.isRequiredForLaunch }}</span>
        <p v-if="formError && !Object.keys(formErrors).length" class="cms-error w-full">{{ formError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="busy" @click="formOpen = false">Cancel</button>
        <button type="submit" form="rg-form" class="btn btn-primary" :disabled="busy || !form.title.trim() || !form.jurisdiction.trim()">
          {{ busy ? 'Saving…' : editing ? 'Save' : 'Add item' }}
        </button>
      </template>
    </AppModal>

    <AppModal :open="!!deciding" :title="deciding ? `Decide: ${deciding.title}` : ''" description="Your decision is recorded with your name in the register and the audit trail." size="sm" :busy="busy" @close="deciding = null">
      <form id="rg-decide" class="cms-form" @submit.prevent="decide">
        <fieldset class="cms-field w-full rg-choices">
          <legend class="cms-label">Decision</legend>
          <label v-for="d in (['approved', 'rejected', 'not_applicable'] as const)" :key="d" class="cms-check-row">
            <input v-model="decision.value" type="radio" name="rg-decision" :value="d" /> {{ regulatoryDecisionLabel[d] }}
          </label>
          <span v-if="decideErrors.decision" class="cms-field-error">{{ decideErrors.decision }}</span>
        </fieldset>
        <div class="cms-field w-full" :class="{ 'has-error': decideErrors.note }">
          <label class="cms-label" for="rg-note">Note<span v-if="decision.value !== 'approved'" class="req">*</span></label>
          <textarea id="rg-note" v-model="decision.note" class="form-input" rows="3" maxlength="2000"
                    :placeholder="decision.value === 'approved' ? 'What you checked, such as the licence and its number' : 'Why'" />
          <span v-if="decideErrors.note" class="cms-field-error">{{ decideErrors.note }}</span>
        </div>
        <div v-if="decision.value === 'approved'" class="cms-field w-full" :class="{ 'has-error': decideErrors.validUntilUtc }">
          <label class="cms-label" for="rg-dec-until">Valid until</label>
          <input id="rg-dec-until" v-model="decision.validUntil" type="date" class="form-input" />
          <span class="cms-hint">After this day the approval expires and the product can't go live again until it is renewed.</span>
          <span v-if="decideErrors.validUntilUtc" class="cms-field-error">{{ decideErrors.validUntilUtc }}</span>
        </div>
        <p v-if="decideError && !Object.keys(decideErrors).length" class="cms-error w-full">{{ decideError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="busy" @click="deciding = null">Cancel</button>
        <button type="submit" form="rg-decide" class="btn btn-primary" :disabled="busy">Record decision</button>
      </template>
    </AppModal>

    <AppModal :open="!!reopening" :title="`Reopen ${reopening?.title ?? ''}?`" description="The decision is kept in the history; the item needs a new decision." size="sm" :busy="busy" @close="reopening = null">
      <form id="rg-reopen" class="cms-form" @submit.prevent="reopen">
        <div class="cms-field w-full" :class="{ 'has-error': reopenError }">
          <label class="cms-label" for="rg-reason">Reason<span class="req">*</span></label>
          <textarea id="rg-reason" v-model="reopenReason" class="form-input" rows="3" maxlength="1000" placeholder="The licence was withdrawn" />
          <span v-if="reopenError" class="cms-field-error">{{ reopenError }}</span>
        </div>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="busy" @click="reopening = null">Cancel</button>
        <button type="submit" form="rg-reopen" class="btn btn-primary" :disabled="busy || !reopenReason.trim()">Reopen</button>
      </template>
    </AppModal>

    <AppModal :open="!!removing" :title="`Remove ${removing?.title ?? ''}?`" description="It was never reviewed, so it can be removed. The audit trail keeps a record." size="sm" :busy="busy" @close="removing = null">
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="busy" @click="removing = null">Cancel</button>
        <button type="button" class="btn btn-danger" :disabled="busy" @click="remove">Remove</button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.rg-item { display: flex; flex-direction: column; gap: 0.5rem; }
.rg-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 0.75rem; flex-wrap: wrap; }
.rg-title { display: flex; flex-direction: column; gap: 0.125rem; min-width: 0; overflow-wrap: anywhere; }
.rg-text { font-size: 0.875rem; white-space: pre-line; overflow-wrap: anywhere; margin: 0; }
.rg-actions { flex-wrap: wrap; align-items: center; }
.rg-choices { border: none; padding: 0; margin: 0; display: flex; flex-direction: column; gap: 0.375rem; }
@media (max-width: 640px) {
  .cms-form > .w-half, .cms-form > .w-third { grid-column: span 6; }
}
.rg-warning { justify-content: flex-start; }
</style>
