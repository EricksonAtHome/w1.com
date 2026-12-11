<script setup lang="ts">
import { ArrowDown, ArrowUp, Filter, Plus, Settings2, X } from 'lucide-vue-next';
import type { CmsBulkAction, CmsCollection, CmsField, CmsFilter, CmsRecordList } from '@arabicdiraco/sdk';

const client = useArabicDiracoClient();
const route = useRoute();
const router = useRouter();
const slug = computed(() => String(route.params.slug));

const collection = ref<CmsCollection | null>(null);
const list = ref<CmsRecordList | null>(null);
const loading = ref(true);
const error = ref('');
const notice = ref('');

useHead({ title: () => collection.value?.pluralName ?? 'Collection' });

// ---- query state, kept in the address so it survives reloads and the back button ----
const q = ref(String(route.query.q ?? ''));
const status = ref(String(route.query.status ?? 'all'));
const sort = ref(String(route.query.sort ?? ''));
const page = ref(Number(route.query.page ?? 1) || 1);
const conditions = ref<CmsFilter[]>(parseFilter(route.query.filter));
const pageSize = 25;

function parseFilter(raw: unknown): CmsFilter[] {
  if (!raw) return [];
  try {
    const f = JSON.parse(String(raw)) as CmsFilter;
    return f.and ?? (f.field ? [f] : []);
  } catch {
    return [];
  }
}
const filter = computed<CmsFilter | null>(() => (conditions.value.length ? { and: conditions.value } : null));

const tabs = [
  { key: 'all', label: 'All' },
  { key: 'draft', label: 'Drafts' },
  { key: 'published', label: 'Published' },
  { key: 'changed', label: 'Unpublished changes' },
  { key: 'scheduled', label: 'Scheduled' },
  { key: 'archived', label: 'Archived' },
];

const allowed = (action: string) => collection.value?.allowedActions.includes(action) ?? false;

/** Columns: the collection's choice, or the first simple fields after the title. */
const columns = computed<CmsField[]>(() => {
  const c = collection.value;
  if (!c) return [];
  const simple = (f: CmsField) => !['group', 'array', 'json', 'textarea'].includes(f.type);
  const chosen = c.settings.listColumns?.length
    ? c.settings.listColumns.map((n) => c.fields.find((f) => f.name === n)).filter((f): f is CmsField => !!f)
    : c.fields.filter((f) => simple(f) && f.name !== c.settings.titleField).slice(0, 3);
  return chosen;
});
const sortable = (f: CmsField) => !f.hasMany && !['group', 'array', 'json'].includes(f.type);

async function load() {
  error.value = '';
  try {
    if (!collection.value || collection.value.slug !== slug.value) collection.value = await client.cms.collection(slug.value);
    list.value = await client.cms.records(slug.value, {
      q: q.value || undefined,
      status: status.value,
      sort: sort.value || undefined,
      filter: filter.value,
      page: page.value,
      pageSize,
    });
    const known = new Set(list.value.items.map((i) => i.id));
    selected.value = selected.value.filter((id) => known.has(id));
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

function syncUrl() {
  router.replace({
    query: {
      ...(q.value ? { q: q.value } : {}),
      ...(status.value !== 'all' ? { status: status.value } : {}),
      ...(sort.value ? { sort: sort.value } : {}),
      ...(page.value > 1 ? { page: String(page.value) } : {}),
      ...(filter.value ? { filter: JSON.stringify(filter.value) } : {}),
    },
  });
}

watch([status, sort, conditions], () => {
  page.value = 1;
  syncUrl();
  load();
}, { deep: true });
let searchTimer: ReturnType<typeof setTimeout> | undefined;
watch(q, () => {
  clearTimeout(searchTimer);
  searchTimer = setTimeout(() => {
    page.value = 1;
    syncUrl();
    load();
  }, 300);
});
watch(slug, () => {
  collection.value = null;
  loading.value = true;
  load();
});

function toggleSort(name: string) {
  sort.value = sort.value === name ? `-${name}` : sort.value === `-${name}` ? '' : name;
}
const sortIcon = (name: string) => (sort.value === name ? ArrowUp : sort.value === `-${name}` ? ArrowDown : null);
function changePage(p: number) {
  page.value = p;
  syncUrl();
  load();
}

// ---- selection and bulk actions ----
const selected = ref<string[]>([]);
const allSelected = computed(() => !!list.value?.items.length && list.value.items.every((i) => selected.value.includes(i.id)));
function toggleAll() {
  selected.value = allSelected.value ? [] : (list.value?.items.map((i) => i.id) ?? []);
}
const confirmDelete = ref(false);
const bulkBusy = ref(false);
async function bulk(action: CmsBulkAction) {
  bulkBusy.value = true;
  notice.value = '';
  error.value = '';
  try {
    const result = await client.cms.bulk(slug.value, { ids: selected.value, action });
    const failures = result.results.filter((r) => !r.ok);
    notice.value = `${result.succeeded} ${result.succeeded === 1 ? 'record' : 'records'} updated.`;
    if (failures.length) error.value = `${failures.length} could not be changed: ${failures[0]!.error ?? 'unknown reason'}`;
    selected.value = [];
    await load();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    bulkBusy.value = false;
    confirmDelete.value = false;
  }
}

// ---- filter popup ----
const filterOpen = ref(false);
const draft = ref<{ field: string; op: string; value: string }[]>([]);
const filterFields = computed(() => [
  { name: 'title', label: 'Title', type: 'text' } as CmsField,
  ...(collection.value?.fields.filter((f) => !['json', 'array'].includes(f.type) && f.type !== 'group') ?? []),
  { name: 'createdAt', label: 'Created', type: 'datetime' } as CmsField,
  { name: 'updatedAt', label: 'Updated', type: 'datetime' } as CmsField,
  { name: 'publishedAt', label: 'Published', type: 'datetime' } as CmsField,
]);
const opsFor = (type?: string, hasMany?: boolean) => {
  if (type === 'boolean') return [['equals', 'is'], ['exists', 'is set']];
  if (hasMany) return [['equals', 'includes'], ['exists', 'is set']];
  if (['number', 'date', 'datetime'].includes(type ?? '')) return [['equals', '='], ['gt', '>'], ['gte', '≥'], ['lt', '<'], ['lte', '≤'], ['exists', 'is set']];
  if (['select', 'relationship'].includes(type ?? '')) return [['equals', 'is'], ['not_equals', 'is not'], ['exists', 'is set']];
  return [['contains', 'contains'], ['equals', 'is'], ['not_equals', 'is not'], ['exists', 'is set']];
};
const fieldOf = (name: string) => filterFields.value.find((f) => f.name === name);
function openFilter() {
  draft.value = conditions.value.map((c) => ({ field: c.field ?? '', op: c.op ?? 'equals', value: c.value === undefined ? '' : String(c.value) }));
  if (!draft.value.length) addCondition();
  filterOpen.value = true;
}
function addCondition() {
  const first = filterFields.value[0]!;
  draft.value.push({ field: first.name, op: opsFor(first.type)[0]![0]!, value: '' });
}
function applyFilter() {
  conditions.value = draft.value
    .filter((d) => d.field && (d.op === 'exists' || d.value !== ''))
    .map((d) => {
      const f = fieldOf(d.field);
      let value: unknown = d.value;
      if (d.op === 'exists') value = true;
      else if (f?.type === 'number') value = Number(d.value);
      else if (f?.type === 'boolean') value = d.value === 'true';
      else if (f?.type === 'datetime' && d.value) value = new Date(d.value).toISOString();
      return { field: d.field, op: d.op as CmsFilter['op'], value };
    });
  filterOpen.value = false;
}
const describe = (c: CmsFilter) => {
  const f = fieldOf(c.field ?? '');
  const op = opsFor(f?.type, f?.hasMany).find(([k]) => k === c.op)?.[1] ?? c.op;
  return c.op === 'exists' ? `${f?.label ?? c.field} ${op}` : `${f?.label ?? c.field} ${op} ${cmsDisplay(c.value, f)}`;
};

onMounted(load);
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <div class="cms-crumbs"><NuxtLink to="/data">Collections</NuxtLink><span>/</span></div>
        <h1 class="cms-title">
          <component :is="cmsIcon(collection?.icon)" v-if="collection" :size="20" />
          {{ collection?.pluralName ?? 'Collection' }}
        </h1>
        <p v-if="collection?.description" class="cms-desc">{{ collection.description }}</p>
      </div>
      <div class="cms-actions">
        <NuxtLink v-if="collection" :to="`/data/${slug}/schema`" class="btn btn-secondary"><Settings2 :size="16" /> {{ collection.canEditSchema ? 'Fields & settings' : 'Fields' }}</NuxtLink>
        <NuxtLink v-if="allowed('create')" :to="`/data/${slug}/new`" class="btn btn-primary"><Plus :size="16" /> New {{ collection?.name.toLowerCase() }}</NuxtLink>
      </div>
    </div>

    <nav class="cms-tabs" aria-label="Status">
      <button v-for="t in tabs" :key="t.key" type="button" class="cms-tab" :class="{ active: status === t.key }" @click="status = t.key">{{ t.label }}</button>
    </nav>

    <div class="cms-toolbar">
      <input v-model="q" type="search" class="search-input" :placeholder="`Search ${collection?.pluralName.toLowerCase() ?? ''}…`" aria-label="Search" />
      <button type="button" class="btn btn-secondary btn-sm" @click="openFilter"><Filter :size="15" /> Filter</button>
      <span v-for="(c, i) in conditions" :key="i" class="cms-chip">
        {{ describe(c) }}
        <button type="button" class="cms-icon-btn" style="width: 1.25rem; height: 1.25rem" :aria-label="`Remove filter ${describe(c)}`" @click="conditions = conditions.filter((_, j) => j !== i)"><X :size="12" /></button>
      </span>
    </div>

    <div v-if="selected.length" class="cms-bulkbar" role="region" aria-label="Selected records">
      <strong>{{ selected.length }} selected</strong>
      <button v-if="allowed('publish')" type="button" class="btn btn-secondary btn-sm" :disabled="bulkBusy" @click="bulk('publish')">Publish</button>
      <button v-if="allowed('publish')" type="button" class="btn btn-secondary btn-sm" :disabled="bulkBusy" @click="bulk('unpublish')">Unpublish</button>
      <button v-if="allowed('update') && status !== 'archived'" type="button" class="btn btn-secondary btn-sm" :disabled="bulkBusy" @click="bulk('archive')">Archive</button>
      <button v-if="allowed('update') && status === 'archived'" type="button" class="btn btn-secondary btn-sm" :disabled="bulkBusy" @click="bulk('unarchive')">Restore</button>
      <button v-if="allowed('delete')" type="button" class="btn btn-danger btn-sm" :disabled="bulkBusy" @click="confirmDelete = true">Delete</button>
      <button type="button" class="btn btn-ghost btn-sm" @click="selected = []">Clear</button>
    </div>

    <p v-if="notice" class="cms-success" role="status">{{ notice }}</p>
    <p v-if="error" class="cms-error" role="alert">{{ error }}</p>

    <div v-if="loading" class="cms-muted">Loading…</div>
    <div v-else-if="list" class="cms-table-wrap">
      <table class="cms-table">
        <thead>
          <tr>
            <th class="cms-check"><input type="checkbox" :checked="allSelected" aria-label="Select all on this page" @change="toggleAll" /></th>
            <th>
              <button type="button" @click="toggleSort('title')">Title <component :is="sortIcon('title')" v-if="sortIcon('title')" :size="13" /></button>
            </th>
            <th v-for="col in columns" :key="col.name">
              <button v-if="sortable(col)" type="button" @click="toggleSort(col.name)">
                {{ col.label || col.name }} <component :is="sortIcon(col.name)" v-if="sortIcon(col.name)" :size="13" />
              </button>
              <template v-else>{{ col.label || col.name }}</template>
            </th>
            <th>Status</th>
            <th><button type="button" @click="toggleSort('updatedAt')">Updated <component :is="sortIcon('updatedAt')" v-if="sortIcon('updatedAt')" :size="13" /></button></th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="r in list.items" :key="r.id">
            <td class="cms-check"><input v-model="selected" type="checkbox" :value="r.id" :aria-label="`Select ${r.title}`" /></td>
            <td><NuxtLink :to="`/data/${slug}/${r.id}`">{{ r.title }}</NuxtLink></td>
            <td v-for="col in columns" :key="col.name">{{ cmsDisplay(r.data[col.name], col, list.relations) }}</td>
            <td>
              <span class="cms-badge" :class="r.status">{{ cmsStatusLabel[r.status] }}</span>
              <span v-if="r.scheduledPublishAtUtc" class="cms-badge" :title="cmsDate(r.scheduledPublishAtUtc)">Scheduled</span>
              <span v-if="r.isExpired" class="cms-badge danger">Expired</span>
            </td>
            <td class="cms-muted">{{ cmsDate(r.updatedAtUtc ?? r.createdAtUtc) }}</td>
          </tr>
          <tr v-if="!list.items.length">
            <td :colspan="columns.length + 4" class="cms-empty">
              <strong>{{ q || conditions.length ? 'Nothing matches' : 'No records here yet' }}</strong>
              <NuxtLink v-if="allowed('create') && !q && !conditions.length && status === 'all'" :to="`/data/${slug}/new`" class="btn btn-primary btn-sm"><Plus :size="15" /> New {{ collection?.name.toLowerCase() }}</NuxtLink>
            </td>
          </tr>
        </tbody>
      </table>
      <Pagination v-if="list.total > pageSize" :page="page" :page-size="pageSize" :total-count="list.total" @change="changePage" />
    </div>

    <AppModal :open="filterOpen" title="Filter" description="Show records that match every condition." size="lg" @close="filterOpen = false">
      <div class="cms-rows">
        <div v-for="(d, i) in draft" :key="i" class="cms-toolbar">
          <select v-model="d.field" class="form-input cms-select" style="max-width: 12rem" aria-label="Field" @change="d.op = opsFor(fieldOf(d.field)?.type, fieldOf(d.field)?.hasMany)[0]![0]!; d.value = ''">
            <option v-for="f in filterFields" :key="f.name" :value="f.name">{{ f.label || f.name }}</option>
          </select>
          <select v-model="d.op" class="form-input cms-select" style="max-width: 9rem" aria-label="Condition">
            <option v-for="[op, label] in opsFor(fieldOf(d.field)?.type, fieldOf(d.field)?.hasMany)" :key="op" :value="op">{{ label }}</option>
          </select>
          <template v-if="d.op !== 'exists'">
            <select v-if="fieldOf(d.field)?.type === 'select'" v-model="d.value" class="form-input cms-select" style="flex: 1" aria-label="Value">
              <option v-for="o in fieldOf(d.field)?.options ?? []" :key="o.value" :value="o.value">{{ o.label || o.value }}</option>
            </select>
            <select v-else-if="fieldOf(d.field)?.type === 'boolean'" v-model="d.value" class="form-input cms-select" style="flex: 1" aria-label="Value">
              <option value="true">Yes</option>
              <option value="false">No</option>
            </select>
            <input
              v-else
              v-model="d.value"
              class="form-input"
              style="flex: 1; min-width: 8rem"
              aria-label="Value"
              :type="fieldOf(d.field)?.type === 'number' ? 'number' : fieldOf(d.field)?.type === 'date' ? 'date' : fieldOf(d.field)?.type === 'datetime' ? 'datetime-local' : 'text'"
              :placeholder="fieldOf(d.field)?.type === 'relationship' ? 'Record id' : ''"
            />
          </template>
          <button type="button" class="cms-icon-btn" aria-label="Remove condition" @click="draft.splice(i, 1)"><X :size="15" /></button>
        </div>
        <div><button type="button" class="btn btn-secondary btn-sm" @click="addCondition"><Plus :size="15" /> Add condition</button></div>
      </div>
      <template #footer>
        <button type="button" class="btn btn-secondary" @click="draft = []; applyFilter()">Clear all</button>
        <button type="button" class="btn btn-primary" @click="applyFilter">Apply</button>
      </template>
    </AppModal>

    <ConfirmDialog
      :is-open="confirmDelete"
      title="Delete records"
      :message="`Delete ${selected.length} ${selected.length === 1 ? 'record' : 'records'}? They disappear from the admin and from the website.`"
      confirm-label="Delete"
      danger
      @confirm="bulk('delete')"
      @cancel="confirmDelete = false"
    />
  </div>
</template>
