<script setup lang="ts">
import { CheckCircle2, Circle, Copy, Plus, RefreshCw, Star, Trash2 } from 'lucide-vue-next';
import type { CmsActivity, CmsData, LegalEntity, Product, ProductCatalog, ProductDomain, ProductStatus } from '@arabicdiraco/sdk';

const route = useRoute();
const router = useRouter();
const client = useArabicDiracoClient();
const { load: loadRegistry } = useCmsRegistry();
const key = computed(() => String(route.params.key));

const product = ref<Product | null>(null);
const catalog = ref<ProductCatalog | null>(null);
const activity = ref<CmsActivity[]>([]);
const loading = ref(true);
const error = ref('');
const notice = ref('');

useHead(() => ({ title: product.value ? product.value.name : 'Product' }));

type Tab = 'domains' | 'settings' | 'modules' | 'activity';
const tab = ref<Tab>((['domains', 'settings', 'modules', 'activity'] as Tab[]).includes(route.query.tab as Tab) ? (route.query.tab as Tab) : 'domains');
watch(tab, (t) => router.replace({ query: { ...route.query, tab: t } }));

async function load() {
  loading.value = true;
  error.value = '';
  try {
    [product.value, catalog.value] = await Promise.all([client.products.get(key.value), client.products.catalog()]);
    resetForms();
    void loadActivity();
    void loadEntities();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

async function loadActivity() {
  try {
    activity.value = await client.products.activity(key.value);
  } catch {
    activity.value = [];
  }
}

/** Every change answers with the whole product: show it and refresh the trail. */
function applied(p: Product, message?: string) {
  product.value = p;
  resetForms();
  notice.value = message ?? '';
  error.value = '';
  void loadActivity();
}

const canUpdate = computed(() => !!product.value?.access.canUpdate);

// ---------------------------------------------------------------- status

interface StatusAction { to: ProductStatus; label: string; ask: string; action: 'publish' | 'update' | 'delete'; style: string; hint: string }
const statusActions = computed<StatusAction[]>(() => {
  const s = product.value?.status;
  const live: StatusAction = { to: 'active', label: 'Put live', ask: 'Ask to put live', action: 'publish', style: 'btn-primary', hint: 'Visitors see the product on its domains.' };
  const offline: StatusAction = { to: 'draft', label: 'Take offline', ask: 'Ask to take offline', action: 'publish', style: 'btn-secondary', hint: 'Back to draft: its domains stop showing it.' };
  const retire: StatusAction = { to: 'retired', label: 'Retire', ask: 'Ask to retire', action: 'delete', style: 'btn-secondary', hint: 'Ends the product; its data and history stay.' };
  if (s === 'draft') return [live, retire];
  if (s === 'active')
    return [{ to: 'maintenance', label: 'Maintenance', ask: 'Maintenance', action: 'update', style: 'btn-secondary', hint: 'Visitors see the maintenance message.' }, offline, retire];
  if (s === 'maintenance')
    return [{ to: 'active', label: 'End maintenance', ask: 'End maintenance', action: 'update', style: 'btn-primary', hint: 'The product is live again.' }, offline, retire];
  if (s === 'retired') return [{ to: 'draft', label: 'Restore as draft', ask: 'Restore as draft', action: 'update', style: 'btn-secondary', hint: 'Back to draft, to put live again later.' }];
  return [];
});

const allowed = (a: StatusAction) => {
  const acc = product.value?.access;
  if (!acc) return false;
  return a.action === 'publish' ? acc.canPublish : a.action === 'delete' ? acc.canRetire : acc.canUpdate;
};
const askable = (a: StatusAction) => !!product.value?.access.needsApproval.includes(a.action);

const statusBusy = ref(false);
const confirmStatus = ref<StatusAction | null>(null);

async function setStatus(a: StatusAction) {
  if (!product.value) return;
  statusBusy.value = true;
  try {
    const p = await client.products.setStatus(product.value.key, a.to);
    confirmStatus.value = null;
    applied(p, a.to === 'active' ? 'The product is live.' : `The product is now ${productStatusLabel[a.to]?.toLowerCase() ?? a.to}.`);
  } catch (err) {
    confirmStatus.value = null;
    if (cmsErrorCode(err) === 'APPROVAL_REQUIRED') openAsk('products.status', a.to, a.ask);
    else error.value = errorMessage(err);
  } finally {
    statusBusy.value = false;
  }
}

// ---- asking for approval ----
const asking = ref<{ operation: string; status?: string; title: string } | null>(null);
const askReason = ref('');
const askError = ref('');
function openAsk(operation: string, status: string | undefined, title: string) {
  asking.value = { operation, status, title };
  askReason.value = '';
  askError.value = '';
}
async function sendAsk() {
  if (!asking.value || !product.value) return;
  statusBusy.value = true;
  askError.value = '';
  try {
    const input: CmsData = { product: product.value.key };
    if (asking.value.status) input.status = asking.value.status;
    await client.cms.requestApproval({ operation: asking.value.operation, input, reason: askReason.value.trim() || null });
    asking.value = null;
    notice.value = 'Sent for approval. It is carried out as soon as someone approves it.';
  } catch (err) {
    askError.value = errorMessage(err);
  } finally {
    statusBusy.value = false;
  }
}

// ---- deleting a draft ----
const deleting = ref(false);
const deleteConfirm = ref('');
const deleteError = ref('');
async function deleteProduct() {
  if (!product.value) return;
  statusBusy.value = true;
  deleteError.value = '';
  try {
    await client.products.delete(product.value.key, deleteConfirm.value.trim());
    await loadRegistry(true);
    await router.push('/products');
  } catch (err) {
    if (cmsErrorCode(err) === 'APPROVAL_REQUIRED') {
      deleting.value = false;
      openAsk('products.delete', undefined, 'Ask to delete');
    } else deleteError.value = errorMessage(err);
  } finally {
    statusBusy.value = false;
  }
}
const canAskDelete = computed(() => product.value?.status === 'draft' && !product.value.launchedAtUtc && product.value.access.needsApproval.includes('delete'));

// ---------------------------------------------------------------- domains

const newHost = ref('');
const newRedirect = ref(true);
const domainError = ref('');
const domainBusy = ref<string | null>(null);
const confirmRemove = ref<ProductDomain | null>(null);

async function addDomain() {
  if (!product.value || !newHost.value.trim()) return;
  domainBusy.value = 'add';
  domainError.value = '';
  try {
    const p = await client.products.addDomain(product.value.key, { host: newHost.value.trim(), redirectToPrimary: newRedirect.value });
    newHost.value = '';
    applied(p, 'Domain added. Point its DNS at the portal, then check it.');
  } catch (err) {
    domainError.value = cmsFieldErrors(err).host ?? errorMessage(err);
  } finally {
    domainBusy.value = null;
  }
}

async function domainChange(d: ProductDomain, body: { isPrimary?: boolean; redirectToPrimary?: boolean; status?: 'active' | 'disabled' }) {
  if (!product.value) return;
  domainBusy.value = d.id;
  try {
    applied(await client.products.updateDomain(product.value.key, d.id, body));
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    domainBusy.value = null;
  }
}

async function removeDomain(d: ProductDomain) {
  if (!product.value) return;
  domainBusy.value = d.id;
  try {
    applied(await client.products.removeDomain(product.value.key, d.id), `${d.displayHost} removed.`);
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    domainBusy.value = null;
    confirmRemove.value = null;
  }
}

async function checkDomain(d: ProductDomain) {
  if (!product.value) return;
  domainBusy.value = d.id;
  try {
    const checked = await client.products.checkDomain(product.value.key, d.id);
    const i = product.value.domains.findIndex((x) => x.id === d.id);
    if (i >= 0) product.value.domains[i] = checked;
    notice.value = checked.checkStatus === 'connected' ? `${checked.displayHost} reaches the portal.` : '';
    void loadActivity();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    domainBusy.value = null;
  }
}

const dns = (d: ProductDomain) => dnsRecordFor(d.host, catalog.value?.portalTarget, catalog.value?.platformDomains ?? []);
const copied = ref('');
async function copy(text: string) {
  try {
    await navigator.clipboard.writeText(text);
    copied.value = text;
    setTimeout(() => (copied.value = ''), 1500);
  } catch {
    /* the text stays visible to copy by hand */
  }
}

// ---------------------------------------------------------------- operating legal entity

/** null: the user can't read legal entities, so the choice is shown read-only. */
const entities = ref<LegalEntity[] | null>(null);
const entityKey = ref('');
const entityBusy = ref(false);
const entityError = ref('');
async function loadEntities() {
  try {
    entities.value = (await client.legalEntities.list()).items;
  } catch {
    entities.value = null;
  }
}
const entityChoices = computed(() => (entities.value ?? []).filter((e) => e.status === 'active' || e.key === product.value?.legalEntity?.key));
async function saveEntity() {
  if (!product.value) return;
  entityBusy.value = true;
  entityError.value = '';
  try {
    applied(await client.products.update(product.value.key, { legalEntityKey: entityKey.value }), 'Operating entity saved.');
  } catch (err) {
    entityError.value = cmsFieldErrors(err).legalEntityKey ?? errorMessage(err);
  } finally {
    entityBusy.value = false;
  }
}

// ---------------------------------------------------------------- settings

const details = reactive({ name: '', description: '', maintenanceMessage: '' });
const settings = ref<CmsData>({});
const settingsErrors = ref<Record<string, string>>({});
const settingsError = ref('');
const settingsBusy = ref(false);

function resetForms() {
  const p = product.value;
  if (!p) return;
  Object.assign(details, { name: p.name, description: p.description ?? '', maintenanceMessage: p.maintenanceMessage ?? '' });
  entityKey.value = p.legalEntity?.key ?? '';
  entityError.value = '';
  settings.value = cmsClone(p.settings ?? {});
  for (const f of catalog.value?.settingsFields ?? []) if (!(f.name in settings.value)) settings.value[f.name] = cmsEmptyValue(f);
  moduleForm.value = Object.fromEntries((catalog.value?.modules ?? []).map((m) => {
    const current = p.modules.find((x) => x.key === m.key);
    const values: CmsData = cmsClone(current?.settings ?? {});
    for (const f of m.settingsFields) if (!(f.name in values)) values[f.name] = cmsEmptyValue(f);
    return [m.key, { on: !!current, settings: values }];
  }));
  settingsErrors.value = {};
  settingsError.value = '';
  moduleErrors.value = {};
  moduleError.value = '';
}

const settingsDirty = computed(() => {
  const p = product.value;
  if (!p) return false;
  return details.name !== p.name || details.description !== (p.description ?? '') ||
    details.maintenanceMessage !== (p.maintenanceMessage ?? '') ||
    JSON.stringify(settings.value) !== JSON.stringify({ ...Object.fromEntries((catalog.value?.settingsFields ?? []).map((f) => [f.name, cmsEmptyValue(f)])), ...p.settings });
});

async function saveSettings() {
  if (!product.value) return;
  settingsBusy.value = true;
  settingsErrors.value = {};
  settingsError.value = '';
  try {
    const p = await client.products.update(product.value.key, {
      name: details.name,
      description: details.description,
      maintenanceMessage: details.maintenanceMessage,
      settings: settings.value,
    });
    applied(p, 'Settings saved.');
  } catch (err) {
    const errs = cmsFieldErrors(err);
    // "settings.seoTitle" → "seoTitle" for the field inputs
    settingsErrors.value = Object.fromEntries(Object.entries(errs).map(([k, v]) => [k.replace(/^settings\./, ''), v]));
    settingsError.value = errorMessage(err);
  } finally {
    settingsBusy.value = false;
  }
}

// ---------------------------------------------------------------- modules

const moduleForm = ref<Record<string, { on: boolean; settings: CmsData }>>({});
const moduleErrors = ref<Record<string, string>>({});
const moduleError = ref('');
const moduleBusy = ref(false);

async function saveModules() {
  if (!product.value || !catalog.value) return;
  moduleBusy.value = true;
  moduleErrors.value = {};
  moduleError.value = '';
  const enabled = catalog.value.modules.filter((m) => moduleForm.value[m.key]?.on);
  try {
    const p = await client.products.update(product.value.key, {
      modules: enabled.map((m) => ({ key: m.key, settings: moduleForm.value[m.key]!.settings })),
    });
    applied(p, 'Modules saved.');
  } catch (err) {
    // "modules.0.settings.siteKey" → "<module>.siteKey"
    const errs = cmsFieldErrors(err);
    moduleErrors.value = Object.fromEntries(Object.entries(errs).map(([k, v]) => {
      const m = /^modules\.(\d+)\.settings\.(.+)$/.exec(k);
      return m ? [`${enabled[Number(m[1])]?.key}.${m[2]}`, v] : [k, v];
    }));
    moduleError.value = errorMessage(err);
  } finally {
    moduleBusy.value = false;
  }
}

// ---------------------------------------------------------------- activity

const activityLabels: Record<string, string> = {
  'products.product.create': 'Created the product',
  'products.product.update': 'Changed the product',
  'products.product.status': 'Changed the status',
  'products.product.delete': 'Deleted the product',
  'products.domain.add': 'Added a domain',
  'products.domain.update': 'Changed a domain',
  'products.domain.remove': 'Removed a domain',
  'products.domain.check': 'Checked a domain',
};
function activityText(a: CmsActivity) {
  const d = (a.details ?? {}) as Record<string, unknown>;
  const what = activityLabels[a.action] ?? a.action;
  if (a.action === 'products.product.status') return `${what}: ${productStatusLabel[String(d.from)] ?? d.from} → ${productStatusLabel[String(d.to)] ?? d.to}`;
  if (a.action === 'products.domain.check') return `${what}: ${d.host} — ${domainCheckLabel[String(d.result)] ?? d.result}${d.automatic ? ' (automatic)' : ''}`;
  if (d.host) return `${what}: ${d.host}`;
  return what;
}

onMounted(load);
</script>

<template>
  <div class="cms-page">
    <div class="cms-crumbs"><NuxtLink to="/products">Products</NuxtLink><span>/</span></div>

    <p v-if="loading" class="cms-muted">Loading…</p>
    <p v-else-if="!product" class="cms-error">{{ error || 'This product was not found.' }}</p>

    <template v-else>
      <div class="cms-head">
        <div>
          <h1 class="cms-title">{{ product.name }}</h1>
          <p class="cms-desc">
            <span class="cms-badge" :class="productStatusBadge(product.status)">{{ productStatusLabel[product.status] ?? product.status }}</span>
            <span class="cms-mono">{{ product.key }}</span>
            <template v-if="product.description"> · {{ product.description }}</template>
          </p>
        </div>
        <div class="cms-actions">
          <NuxtLink :to="`/legal/regulatory/${product.key}`" class="btn btn-ghost">Regulatory register</NuxtLink>
          <template v-for="a in statusActions" :key="a.to">
            <button v-if="allowed(a)" type="button" class="btn" :class="a.style" :disabled="statusBusy" :title="a.hint" @click="confirmStatus = a">{{ a.label }}</button>
            <button v-else-if="askable(a)" type="button" class="btn btn-secondary" :disabled="statusBusy" :title="a.hint" @click="openAsk('products.status', a.to, a.ask)">{{ a.ask }}</button>
          </template>
        </div>
      </div>

      <p v-if="error" class="cms-error">{{ error }}</p>
      <p v-if="notice" class="cms-success">{{ notice }}</p>
      <div v-if="product.status === 'maintenance'" class="cms-warning">
        <span>Visitors see the maintenance message{{ product.maintenanceMessage ? `: “${product.maintenanceMessage}”` : ' (none set: a standard text is shown)' }}.</span>
      </div>
      <section v-if="!product.readiness.ready && product.status !== 'retired'" class="cms-card pd-ready" aria-label="Launch checklist">
        <div>
          <strong>{{ product.status === 'draft' ? 'Before it can go live' : 'Needed to stay live after maintenance' }}</strong>
          <p class="cms-hint">Checked by the server each time the product goes live.</p>
        </div>
        <ul class="pd-ready-list">
          <li v-for="item in product.readiness.items" :key="item.key" :class="{ ok: item.ok }">
            <CheckCircle2 v-if="item.ok" :size="16" /><Circle v-else :size="16" />
            <span><strong>{{ item.label }}</strong><span v-if="item.detail" class="cms-hint pd-block">{{ item.detail }}</span></span>
            <button v-if="!item.ok && item.key === 'domain'" type="button" class="btn btn-ghost btn-sm" @click="tab = 'domains'">Domains</button>
            <button v-else-if="!item.ok && item.key === 'legalEntity'" type="button" class="btn btn-ghost btn-sm" @click="tab = 'settings'">Choose</button>
            <NuxtLink v-else-if="!item.ok" :to="`/legal/regulatory/${product.key}`" class="btn btn-ghost btn-sm">Register</NuxtLink>
          </li>
        </ul>
      </section>

      <div class="cms-tabs" role="tablist" aria-label="Product sections">
        <button v-for="t in (['domains', 'settings', 'modules', 'activity'] as const)" :key="t" type="button" role="tab" class="cms-tab"
                :class="{ active: tab === t }" :aria-selected="tab === t" @click="tab = t">
          {{ { domains: 'Domains', settings: 'Settings', modules: 'Modules', activity: 'Activity' }[t] }}
          <span v-if="t === 'domains'" class="cms-count">{{ product.domains.length }}</span>
        </button>
      </div>

      <!-- Domains -->
      <section v-if="tab === 'domains'" class="cms-page" style="gap: 1rem">
        <div v-if="!product.domains.length" class="cms-card cms-empty">
          <strong>No domains yet</strong>
          <span>Add the address visitors will use, such as {{ product.key }}.{{ catalog?.platformDomains[0] ?? 'diraco.com' }}.</span>
        </div>

        <div v-for="d in product.domains" :key="d.id" class="cms-card pd-domain" :class="{ off: d.status !== 'active' }">
          <div class="pd-domain-head">
            <div class="pd-host">
              <strong class="cms-mono">{{ d.displayHost }}</strong>
              <span v-if="d.displayHost !== d.host" class="cms-hint cms-mono">{{ d.host }}</span>
            </div>
            <div class="cms-chips">
              <span v-if="d.isPrimary" class="cms-badge published"><Star :size="12" /> Primary</span>
              <span v-else-if="d.redirectToPrimary" class="cms-badge">Redirects to primary</span>
              <span class="cms-badge">{{ d.kind === 'platform' ? 'DIRACO domain' : 'Own domain' }}</span>
              <span v-if="d.status !== 'active'" class="cms-badge archived">Disabled</span>
              <span class="cms-badge" :class="domainCheckBadge(d.checkStatus)">{{ domainCheckLabel[d.checkStatus] ?? d.checkStatus }}</span>
              <span v-if="d.checkStatus !== 'pending'" class="cms-badge" :class="sslBadge(d.sslStatus)">
                {{ sslLabel[d.sslStatus] ?? d.sslStatus }}<template v-if="d.sslExpiresAtUtc"> · until {{ cmsDate(d.sslExpiresAtUtc, false) }}</template>
              </span>
            </div>
          </div>

          <p v-if="d.checkError" class="cms-hint pd-error">{{ d.checkError }}</p>
          <p v-if="d.checkedAtUtc" class="cms-hint">Last checked {{ cmsDate(d.checkedAtUtc) }}<template v-if="d.sslIssuer"> · certificate by {{ d.sslIssuer }}</template></p>

          <div v-if="d.checkStatus !== 'connected' && d.status === 'active'" class="pd-dns">
            <span class="cms-hint">At your DNS provider, add:</span>
            <table class="pd-dns-table">
              <thead><tr><th>Type</th><th>Name</th><th>Value</th></tr></thead>
              <tbody>
                <tr>
                  <td class="cms-mono pd-dns-type">{{ dns(d).type }}</td>
                  <td class="cms-mono"><WrapText :text="dns(d).name" /></td>
                  <td class="cms-mono">
                    <WrapText :text="dns(d).value" after=".:" />
                    <button type="button" class="cms-icon-btn" :aria-label="`Copy ${dns(d).value}`" @click="copy(dns(d).value)">
                      <CheckCircle2 v-if="copied === dns(d).value" :size="14" /><Copy v-else :size="14" />
                    </button>
                  </td>
                </tr>
              </tbody>
            </table>
            <span class="cms-hint">HTTPS is set up by the host once the record points to the portal. Then press “Check now”.</span>
          </div>

          <div class="cms-actions pd-domain-actions">
            <button type="button" class="btn btn-secondary btn-sm" :disabled="domainBusy === d.id" @click="checkDomain(d)">
              <RefreshCw :size="14" /> {{ domainBusy === d.id ? 'Checking…' : 'Check now' }}
            </button>
            <template v-if="canUpdate">
              <button v-if="!d.isPrimary && d.status === 'active'" type="button" class="btn btn-ghost btn-sm" :disabled="!!domainBusy" @click="domainChange(d, { isPrimary: true })">Make primary</button>
              <label v-if="!d.isPrimary" class="cms-check-row pd-small">
                <input type="checkbox" :checked="d.redirectToPrimary" :disabled="!!domainBusy" @change="domainChange(d, { redirectToPrimary: ($event.target as HTMLInputElement).checked })" />
                Send visitors to the primary domain
              </label>
              <button v-if="d.status === 'active' && !(d.isPrimary && ['active', 'maintenance'].includes(product.status))" type="button" class="btn btn-ghost btn-sm" :disabled="!!domainBusy" @click="domainChange(d, { status: 'disabled' })">Disable</button>
              <button v-if="d.status !== 'active'" type="button" class="btn btn-ghost btn-sm" :disabled="!!domainBusy" @click="domainChange(d, { status: 'active' })">Enable</button>
              <button type="button" class="cms-icon-btn" :aria-label="`Remove ${d.displayHost}`" :disabled="!!domainBusy" @click="confirmRemove = d"><Trash2 :size="15" /></button>
            </template>
          </div>
        </div>

        <form v-if="canUpdate" class="cms-card pd-add" @submit.prevent="addDomain">
          <div class="cms-field" :class="{ 'has-error': domainError }">
            <label class="cms-label" for="pd-new-host">Add a domain</label>
            <div class="pd-add-row">
              <input id="pd-new-host" v-model="newHost" class="form-input cms-mono" :placeholder="`${product.key}.${catalog?.platformDomains[1] ?? 'diraco.ae'}`" />
              <button type="submit" class="btn btn-primary" :disabled="domainBusy === 'add' || !newHost.trim()"><Plus :size="16" /> Add</button>
            </div>
            <label v-if="product.domains.length" class="cms-check-row pd-small"><input v-model="newRedirect" type="checkbox" /> Send its visitors to the primary domain</label>
            <span v-if="domainError" class="cms-field-error">{{ domainError }}</span>
          </div>
        </form>
      </section>

      <!-- Settings -->
      <section v-else-if="tab === 'settings'" class="cms-page" style="gap: 1rem">
        <form class="cms-card pd-entity" @submit.prevent="saveEntity">
          <div class="cms-field" :class="{ 'has-error': entityError }">
            <label class="cms-label" for="ps-entity">Operated by</label>
            <template v-if="entities && canUpdate">
              <div class="pd-add-row">
                <select id="ps-entity" v-model="entityKey" class="form-input cms-select">
                  <option value="" :disabled="['active', 'maintenance'].includes(product.status)">Not chosen</option>
                  <option v-for="e in entityChoices" :key="e.key" :value="e.key">{{ e.name }} ({{ e.countryCode }}){{ e.status !== 'active' ? ' · inactive' : '' }}</option>
                </select>
                <button type="submit" class="btn btn-primary" :disabled="entityBusy || entityKey === (product.legalEntity?.key ?? '')">{{ entityBusy ? 'Saving…' : 'Save' }}</button>
              </div>
              <span class="cms-hint">
                The legal entity that offers this product and keeps its books.
                <NuxtLink v-if="!entityChoices.length" to="/legal/entities?new=1">Create one first.</NuxtLink>
              </span>
            </template>
            <span v-else id="ps-entity">{{ product.legalEntity ? `${product.legalEntity.name} (${product.legalEntity.countryCode})` : 'Not chosen yet' }}</span>
            <span v-if="entityError" class="cms-field-error">{{ entityError }}</span>
          </div>
        </form>
        <form class="cms-card" @submit.prevent="saveSettings">
          <div class="cms-form">
            <div class="cms-field w-half" :class="{ 'has-error': settingsErrors.name }">
              <label class="cms-label" for="ps-name">Name<span class="req">*</span></label>
              <input id="ps-name" v-model="details.name" class="form-input" :disabled="!canUpdate" />
              <span v-if="settingsErrors.name" class="cms-field-error">{{ settingsErrors.name }}</span>
            </div>
            <div class="cms-field w-half">
              <span class="cms-label">Identifier</span>
              <input class="form-input cms-mono" :value="product.key" disabled />
            </div>
            <div class="cms-field w-full" :class="{ 'has-error': settingsErrors.description }">
              <label class="cms-label" for="ps-desc">Description</label>
              <input id="ps-desc" v-model="details.description" class="form-input" :disabled="!canUpdate" />
              <span v-if="settingsErrors.description" class="cms-field-error">{{ settingsErrors.description }}</span>
            </div>
            <CmsFieldInput
              v-for="f in (catalog?.settingsFields ?? []).filter((x) => cmsFieldVisible(x, settings))"
              :key="f.name"
              v-model="settings[f.name]"
              :class="`w-${f.width || 'full'}`"
              :field="f"
              :path="f.name"
              :errors="settingsErrors"
              :disabled="!canUpdate"
            />
            <div class="cms-field w-full" :class="{ 'has-error': settingsErrors.maintenanceMessage }">
              <label class="cms-label" for="ps-maint">Maintenance message</label>
              <textarea id="ps-maint" v-model="details.maintenanceMessage" class="form-input" rows="2" maxlength="500" :disabled="!canUpdate"
                        placeholder="We are improving the service and are back shortly." />
              <span class="cms-hint">Shown on every page while the product is in maintenance.</span>
            </div>
          </div>
        </form>
        <div v-if="canUpdate" class="cms-savebar">
          <span class="cms-muted">{{ settingsError && !Object.keys(settingsErrors).length ? settingsError : settingsDirty ? 'Unsaved changes' : 'Saved' }}</span>
          <div class="cms-actions">
            <button type="button" class="btn btn-secondary" :disabled="settingsBusy || !settingsDirty" @click="resetForms">Discard</button>
            <button type="button" class="btn btn-primary" :disabled="settingsBusy || !settingsDirty" @click="saveSettings">{{ settingsBusy ? 'Saving…' : 'Save settings' }}</button>
          </div>
        </div>
      </section>

      <!-- Modules -->
      <section v-else-if="tab === 'modules'" class="cms-page" style="gap: 1rem">
        <p class="cms-muted">What this product's website offers. Each module adds its own pages and settings.</p>
        <div v-for="m in catalog?.modules ?? []" :key="m.key" class="cms-card">
          <div class="pd-module-head">
            <div>
              <strong>{{ m.name }}</strong>
              <span v-if="m.regulated" class="cms-badge changed pd-reg">Regulated</span>
              <p class="cms-hint">{{ m.description }}</p>
              <p v-if="m.regulated" class="cms-hint">Going live with this module needs an approved legal review in the regulatory register.</p>
            </div>
            <label v-if="moduleForm[m.key]" class="cms-switch" :title="moduleForm[m.key]!.on ? 'Turn off' : 'Turn on'">
              <input v-model="moduleForm[m.key]!.on" type="checkbox" :disabled="!canUpdate" :aria-label="`${m.name} on`" />
              <span />
            </label>
          </div>
          <div v-if="moduleForm[m.key]?.on && m.settingsFields.length" class="cms-form" style="margin-top: 1rem">
            <CmsFieldInput
              v-for="f in m.settingsFields.filter((x) => cmsFieldVisible(x, moduleForm[m.key]!.settings))"
              :key="f.name"
              v-model="moduleForm[m.key]!.settings[f.name]"
              :class="`w-${f.width || 'full'}`"
              :field="f"
              :path="`${m.key}.${f.name}`"
              :errors="moduleErrors"
              :disabled="!canUpdate"
            />
          </div>
        </div>
        <div v-if="canUpdate" class="cms-savebar">
          <span class="cms-muted">{{ moduleError && !Object.keys(moduleErrors).length ? moduleError : 'Modules are saved together.' }}</span>
          <button type="button" class="btn btn-primary" :disabled="moduleBusy" @click="saveModules">{{ moduleBusy ? 'Saving…' : 'Save modules' }}</button>
        </div>
      </section>

      <!-- Activity -->
      <section v-else class="cms-card">
        <p v-if="!activity.length" class="cms-muted">Nothing recorded yet.</p>
        <ul class="cms-list">
          <li v-for="(a, i) in activity" :key="i" class="cms-list-item">
            <span class="grow">{{ activityText(a) }}</span>
            <span class="cms-muted">{{ a.userEmail || 'System' }}</span>
            <span class="cms-muted">{{ cmsDate(a.timestampUtc) }}</span>
          </li>
        </ul>
      </section>

      <!-- Danger zone: only drafts that never went live can be deleted -->
      <section v-if="product.status === 'draft' && !product.launchedAtUtc && (product.access.canDelete || canAskDelete)" class="cms-card pd-danger">
        <div>
          <strong>Delete this draft</strong>
          <p class="cms-hint">It never went live, so it can be removed with its domains. Products that went live are retired instead.</p>
        </div>
        <button v-if="product.access.canDelete" type="button" class="btn btn-secondary" @click="deleting = true; deleteConfirm = ''; deleteError = ''">Delete…</button>
        <button v-else type="button" class="btn btn-secondary" @click="openAsk('products.delete', undefined, 'Ask to delete')">Ask to delete</button>
      </section>
    </template>

    <AppModal :open="!!confirmStatus" :title="confirmStatus ? `${confirmStatus.label}?` : ''" :description="confirmStatus?.hint" size="sm" :busy="statusBusy" @close="confirmStatus = null">
      <p v-if="confirmStatus?.to === 'active' && product && !product.domains.some((d) => d.checkStatus === 'connected')" class="cms-warning">
        <span>No domain has reached the portal yet. Visitors only see the product once its DNS points to the portal.</span>
      </p>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="statusBusy" @click="confirmStatus = null">Cancel</button>
        <button type="button" class="btn btn-primary" :disabled="statusBusy" @click="confirmStatus && setStatus(confirmStatus)">{{ confirmStatus?.label }}</button>
      </template>
    </AppModal>

    <AppModal :open="!!confirmRemove" :title="`Remove ${confirmRemove?.displayHost ?? ''}?`" description="Visitors of this address no longer reach the product." size="sm" :busy="!!domainBusy" @close="confirmRemove = null">
      <template #footer>
        <button type="button" class="btn btn-secondary" @click="confirmRemove = null">Cancel</button>
        <button type="button" class="btn btn-danger" :disabled="!!domainBusy" @click="confirmRemove && removeDomain(confirmRemove)">Remove</button>
      </template>
    </AppModal>

    <AppModal :open="!!asking" :title="asking?.title ?? ''" description="Someone allowed to do this approves it; then it is carried out." size="sm" :busy="statusBusy" @close="asking = null">
      <form id="pd-ask" class="cms-form" @submit.prevent="sendAsk">
        <div class="cms-field w-full">
          <label class="cms-label" for="pd-ask-reason">Reason</label>
          <textarea id="pd-ask-reason" v-model="askReason" class="form-input" rows="3" maxlength="1000" placeholder="Why now?" />
        </div>
        <p v-if="askError" class="cms-error w-full">{{ askError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" @click="asking = null">Cancel</button>
        <button type="submit" form="pd-ask" class="btn btn-primary" :disabled="statusBusy">Send for approval</button>
      </template>
    </AppModal>

    <AppModal :open="deleting" title="Delete this draft?" description="This removes the product and its domains. It can't be undone." size="sm" :busy="statusBusy" @close="deleting = false">
      <form id="pd-delete" class="cms-form" @submit.prevent="deleteProduct">
        <div class="cms-field w-full">
          <label class="cms-label" for="pd-del-confirm">Type <span class="cms-mono">{{ product?.key }}</span> to confirm</label>
          <input id="pd-del-confirm" v-model="deleteConfirm" class="form-input cms-mono" autocomplete="off" />
        </div>
        <p v-if="deleteError" class="cms-error w-full">{{ deleteError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" @click="deleting = false">Cancel</button>
        <button type="submit" form="pd-delete" class="btn btn-danger" :disabled="statusBusy || deleteConfirm.trim() !== product?.key">Delete</button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.pd-domain { display: flex; flex-direction: column; gap: 0.625rem; }
.pd-domain.off { opacity: 0.7; }
.pd-domain-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 0.75rem; flex-wrap: wrap; }
.pd-host { display: flex; flex-direction: column; gap: 0.125rem; min-width: 0; overflow-wrap: anywhere; }
.pd-error { color: var(--destructive); }
.pd-dns { display: flex; flex-direction: column; gap: 0.375rem; padding: 0.75rem; border-radius: var(--radius-md); background: var(--muted); }
.pd-dns-table { font-size: 0.8125rem; border-collapse: collapse; width: 100%; }
.pd-dns-table th { text-align: left; font-weight: 500; color: var(--muted-foreground); font-size: 0.75rem; padding: 0.25rem 0.5rem 0.25rem 0; }
.pd-dns-table td { padding: 0.25rem 0.5rem 0.25rem 0; vertical-align: middle; overflow-wrap: anywhere; }
.pd-dns-table .pd-dns-type { white-space: nowrap; }
.pd-dns-table td .cms-icon-btn { width: 1.75rem; height: 1.75rem; vertical-align: middle; }
.pd-domain-actions { flex-wrap: wrap; align-items: center; }
.pd-small { font-size: 0.8125rem; }
.pd-add-row { display: flex; gap: 0.5rem; }
.pd-add-row .form-input { flex: 1; min-width: 0; }
.pd-module-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 1rem; }
.pd-danger { display: flex; justify-content: space-between; align-items: center; gap: 1rem; flex-wrap: wrap; }
.pd-ready { display: flex; flex-direction: column; gap: 0.75rem; }
.pd-ready-list { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 0.5rem; }
.pd-ready-list li { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: 0.625rem; align-items: start; font-size: 0.875rem; }
.pd-ready-list li > svg { margin-top: 0.125rem; color: var(--muted-foreground); }
.pd-ready-list li.ok > svg { color: var(--success); }
.pd-ready-list .pd-block { display: block; overflow-wrap: anywhere; }
.pd-entity .cms-field { max-width: 36rem; }
.pd-reg { margin-left: 0.5rem; }
@media (max-width: 640px) {
  .cms-form > .w-half, .cms-form > .w-third { grid-column: span 6; }
}
</style>
