<script setup lang="ts">
import { AlertTriangle, Globe, Plus } from 'lucide-vue-next';
import type { ProductCatalog, ProductList } from '@arabicdiraco/sdk';

useHead({ title: 'Products' });

const client = useArabicDiracoClient();
const { load: loadRegistry } = useCmsRegistry();
const route = useRoute();
const router = useRouter();

const list = ref<ProductList | null>(null);
const catalog = ref<ProductCatalog | null>(null);
const loading = ref(true);
const error = ref('');

async function load() {
  loading.value = true;
  error.value = '';
  try {
    [list.value, catalog.value] = await Promise.all([client.products.list(), client.products.catalog()]);
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

const statusFilter = ref<'all' | 'draft' | 'active' | 'maintenance' | 'retired'>('all');
const items = computed(() =>
  (list.value?.items ?? []).filter((p) => statusFilter.value === 'all' || p.status === statusFilter.value),
);
const countOf = (status: string) => (list.value?.items ?? []).filter((p) => p.status === status).length;

// ---- new product popup ----
const creating = ref(false);
const saving = ref(false);
const form = reactive({ name: '', key: '', host: '', description: '' });
const keyTouched = ref(false);
const formErrors = ref<Record<string, string>>({});
const formError = ref('');

/** "DIRACO Car Finance" → "car-finance"; the identifier can be typed by hand */
const suggestedKey = computed(() =>
  slugify(form.name.replace(/^diraco\s+/i, '')).slice(0, 32).replace(/-+$/, ''),
);
watch(suggestedKey, (k) => {
  if (!keyTouched.value) form.key = k;
});
const platformDomain = computed(() => catalog.value?.platformDomains[0] ?? 'diraco.com');
const suggestedHost = computed(() => (form.key ? `${form.key}.${platformDomain.value}` : ''));

function openNew() {
  Object.assign(form, { name: '', key: '', host: '', description: '' });
  keyTouched.value = false;
  formErrors.value = {};
  formError.value = '';
  creating.value = true;
}

async function create() {
  saving.value = true;
  formErrors.value = {};
  formError.value = '';
  try {
    const created = await client.products.create({
      key: form.key.trim(),
      name: form.name.trim(),
      description: form.description.trim() || null,
      host: (form.host.trim() || suggestedHost.value) || null,
    });
    creating.value = false;
    await loadRegistry(true);
    await router.push(`/products/${created.key}`);
  } catch (err) {
    formErrors.value = cmsFieldErrors(err);
    formError.value = errorMessage(err);
  } finally {
    saving.value = false;
  }
}

onMounted(async () => {
  await load();
  if (route.query.new && list.value?.canCreate) openNew();
});
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">Products</h1>
        <p class="cms-desc">
          Each DIRACO product has its own domains, settings and modules. The portal finds the product for every
          address here, so a new product needs no code change.
        </p>
      </div>
      <button v-if="list?.canCreate" type="button" class="btn btn-primary" @click="openNew"><Plus :size="16" /> New product</button>
    </div>

    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-else-if="loading" class="cms-muted">Loading…</p>
    <template v-else-if="list">
      <div v-if="list.items.length" class="cms-tabs" role="tablist" aria-label="Filter by status">
        <button
          v-for="s in ['all', 'active', 'maintenance', 'draft', 'retired'] as const"
          :key="s"
          type="button"
          role="tab"
          class="cms-tab"
          :class="{ active: statusFilter === s }"
          :aria-selected="statusFilter === s"
          @click="statusFilter = s"
        >
          {{ s === 'all' ? 'All' : productStatusLabel[s] }}
          <span class="cms-count">{{ s === 'all' ? list.items.length : countOf(s) }}</span>
        </button>
      </div>

      <div v-if="!list.items.length" class="cms-card cms-empty">
        <strong>No products yet</strong>
        <span>Create one for each DIRACO service, such as Insurance or Car Finance, and give it its domain.</span>
        <button v-if="list.canCreate" type="button" class="btn btn-primary" @click="openNew"><Plus :size="16" /> New product</button>
      </div>
      <p v-else-if="!items.length" class="cms-muted">No products with this status.</p>

      <div class="cms-grid">
        <NuxtLink v-for="p in items" :key="p.id" :to="`/products/${p.key}`" class="cms-tile">
          <div class="cms-tile-head">
            <span class="cms-tile-icon"><Globe :size="16" /></span>
            <strong>{{ p.name }}</strong>
          </div>
          <span class="cms-muted cms-mono">{{ p.primaryHost || 'No domain yet' }}</span>
          <span v-if="p.description" class="cms-muted">{{ p.description }}</span>
          <div class="cms-chips">
            <span class="cms-badge" :class="productStatusBadge(p.status)">{{ productStatusLabel[p.status] ?? p.status }}</span>
            <span class="cms-badge">{{ p.domainCount }} {{ p.domainCount === 1 ? 'domain' : 'domains' }}</span>
            <span v-if="p.connectedCount" class="cms-badge published">{{ p.connectedCount }} connected</span>
            <span v-if="p.problemCount" class="cms-badge danger"><AlertTriangle :size="12" /> {{ p.problemCount }} to check</span>
          </div>
        </NuxtLink>
      </div>
    </template>

    <AppModal :open="creating" title="New product" description="It starts as a draft: nothing is public until you put it live." :busy="saving" @close="creating = false">
      <form id="new-product" class="cms-form" @submit.prevent="create">
        <div class="cms-field w-full" :class="{ 'has-error': formErrors.name }">
          <label class="cms-label" for="np-name">Name<span class="req">*</span></label>
          <input id="np-name" v-model="form.name" class="form-input" placeholder="DIRACO Insurance" required autofocus />
          <span v-if="formErrors.name" class="cms-field-error">{{ formErrors.name }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.key }">
          <label class="cms-label" for="np-key">Identifier<span class="req">*</span></label>
          <input id="np-key" v-model="form.key" class="form-input cms-mono" placeholder="insure" maxlength="32" @input="keyTouched = true" />
          <span class="cms-hint">Used in permissions and the API. It can't be changed later.</span>
          <span v-if="formErrors.key" class="cms-field-error">{{ formErrors.key }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.host }">
          <label class="cms-label" for="np-host">Domain</label>
          <input id="np-host" v-model="form.host" class="form-input cms-mono" :placeholder="suggestedHost || `insure.${platformDomain}`" />
          <span class="cms-hint">Empty: {{ suggestedHost || 'add one later' }}. You can add more domains later.</span>
          <span v-if="formErrors.host" class="cms-field-error">{{ formErrors.host }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': formErrors.description }">
          <label class="cms-label" for="np-desc">Description</label>
          <input id="np-desc" v-model="form.description" class="form-input" placeholder="Policies, claims and renewals for our customers" />
          <span v-if="formErrors.description" class="cms-field-error">{{ formErrors.description }}</span>
        </div>
        <p v-if="formError && !Object.keys(formErrors).length" class="cms-error w-full">{{ formError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="saving" @click="creating = false">Cancel</button>
        <button type="submit" form="new-product" class="btn btn-primary" :disabled="saving || !form.name.trim() || !form.key.trim()">
          {{ saving ? 'Creating…' : 'Create product' }}
        </button>
      </template>
    </AppModal>
  </div>
</template>
