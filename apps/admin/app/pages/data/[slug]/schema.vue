<script setup lang="ts">
import { History, Save, Trash2 } from 'lucide-vue-next';
import type { CmsCollection, CmsCollectionSummary, CmsCollectionVersion, CmsField, CmsSchemaChanges } from '@arabicdiraco/sdk';

/** Design a collection: its fields, settings and history. Saving changes the schema for every record. */
const route = useRoute();
const router = useRouter();
const client = useArabicDiracoClient();
const { load: loadRegistry } = useCmsRegistry();
const slug = computed(() => String(route.params.slug));

const collection = ref<CmsCollection | null>(null);
const collections = ref<CmsCollectionSummary[]>([]);
const versions = ref<CmsCollectionVersion[]>([]);
const historyAllowed = ref(true);
const loading = ref(true);
const error = ref('');
const saving = ref(false);
const saveError = ref('');
const conflict = ref(false);
const errors = ref<Record<string, string>>({});
const lastChanges = ref<CmsSchemaChanges | null>(null);
const note = ref('');

const form = reactive({ name: '', pluralName: '', description: '', group: '', icon: 'database' });
const fields = ref<CmsField[]>([]);
const settings = reactive({ titleField: '', drafts: true, publicRead: false, listColumns: [] as string[], defaultSort: '', maxVersions: 50 });

/** the name each top-level field had when loaded, so a rename moves stored values */
const originalNames = new WeakMap<object, string>();
let snapshot = '';
const state = () => JSON.stringify({ form, fields: fields.value, settings });
const dirty = computed(() => !!collection.value && state() !== snapshot);

useHead({ title: computed(() => (collection.value ? `${collection.value.pluralName} · Fields` : 'Fields')) });

function fill(c: CmsCollection) {
  collection.value = c;
  Object.assign(form, { name: c.name, pluralName: c.pluralName, description: c.description ?? '', group: c.group ?? '', icon: c.icon ?? 'database' });
  fields.value = cmsClone(c.fields);
  for (const f of fields.value) originalNames.set(f, f.name);
  Object.assign(settings, {
    titleField: c.settings.titleField ?? '',
    drafts: c.settings.drafts ?? true,
    publicRead: c.settings.publicRead ?? false,
    listColumns: [...(c.settings.listColumns ?? [])],
    defaultSort: c.settings.defaultSort ?? '',
    maxVersions: c.settings.maxVersions ?? 50,
  });
  snapshot = state();
}

async function load() {
  loading.value = true;
  error.value = '';
  try {
    // the schema history needs the "collection design" permission; people who may only look at the fields don't get it
    const [c, all, v] = await Promise.all([
      client.cms.collection(slug.value),
      client.cms.collections(),
      client.cms.collectionVersions(slug.value).catch(() => null),
    ]);
    fill(c);
    collections.value = all;
    versions.value = v ?? [];
    historyAllowed.value = v !== null;
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

const viewOnly = computed(() => !collection.value?.canEditSchema);
const textFields = computed(() => fields.value.filter((f) => ['text', 'textarea', 'slug', 'email'].includes(f.type) && !f.hasMany));
const columnFields = computed(() => fields.value.filter((f) => !['group', 'array', 'json'].includes(f.type)));
const sortFields = computed(() => fields.value.filter((f) => ['text', 'number', 'date', 'datetime', 'boolean', 'select', 'slug', 'email'].includes(f.type) && !f.hasMany));
const relationTargets = computed(() =>
  collections.value.map((c) => ({ slug: c.slug, pluralName: c.pluralName })),
);

const renames = computed(() => {
  const out: Record<string, string> = {};
  for (const f of fields.value) {
    const was = originalNames.get(toRaw(f)) ?? originalNames.get(f);
    if (was && was !== f.name) out[was] = f.name;
  }
  return out;
});
const removedNames = computed(() => {
  const now = new Set(fields.value.map((f) => originalNames.get(toRaw(f)) ?? originalNames.get(f)).filter(Boolean));
  return (collection.value?.fields ?? []).map((f) => f.name).filter((n) => !now.has(n));
});

function toggleColumn(name: string) {
  settings.listColumns = settings.listColumns.includes(name) ? settings.listColumns.filter((c) => c !== name) : [...settings.listColumns, name];
}

const confirmingRemove = ref(false);
async function save(force = false) {
  if (!collection.value || viewOnly.value) return;
  if (!force && removedNames.value.length && collection.value.recordCount > 0) {
    confirmingRemove.value = true;
    return;
  }
  confirmingRemove.value = false;
  saving.value = true;
  saveError.value = '';
  conflict.value = false;
  errors.value = {};
  try {
    const res = await client.cms.updateCollection(slug.value, {
      name: form.name.trim(),
      pluralName: form.pluralName.trim() || undefined,
      description: form.description.trim() || null,
      group: form.group.trim() || null,
      icon: form.icon,
      fields: fields.value,
      settings: {
        titleField: settings.titleField || null,
        drafts: settings.drafts,
        publicRead: settings.publicRead,
        listColumns: settings.listColumns.filter((c) => fields.value.some((f) => f.name === c)),
        defaultSort: settings.defaultSort || null,
        maxVersions: Number(settings.maxVersions) || 50,
      },
      renames: renames.value,
      note: note.value.trim() || undefined,
      expectedSchemaVersion: collection.value.schemaVersion,
    });
    lastChanges.value = res.changes;
    note.value = '';
    fill(res.collection);
    versions.value = await client.cms.collectionVersions(slug.value);
    await loadRegistry(true);
  } catch (err) {
    errors.value = cmsFieldErrors(err);
    conflict.value = cmsErrorCode(err) === 'SCHEMA_CHANGED';
    saveError.value = errorMessage(err);
  } finally {
    saving.value = false;
  }
}

const changeSummary = computed(() => {
  const c = lastChanges.value;
  if (!c) return '';
  const parts = [
    c.added.length ? `added ${c.added.join(', ')}` : '',
    c.removed.length ? `removed ${c.removed.join(', ')}` : '',
    c.renamed.length ? `renamed ${c.renamed.map((r) => `${r.from} → ${r.to}`).join(', ')}` : '',
    c.typeChanged.length ? `changed type of ${c.typeChanged.map((t) => t.field).join(', ')}` : '',
    c.nowRequired.length ? `now required: ${c.nowRequired.join(', ')}` : '',
  ].filter(Boolean);
  const records = c.recordsUpdated ? ` ${c.recordsUpdated} record${c.recordsUpdated === 1 ? '' : 's'} updated.` : '';
  return parts.length ? `Saved: ${parts.join('; ')}.${records}` : `Saved.${records}`;
});

// ---- delete the collection ----
const deleting = ref(false);
const deleteConfirm = ref('');
const deleteError = ref('');
async function remove() {
  deleteError.value = '';
  try {
    await client.cms.deleteCollection(slug.value, deleteConfirm.value);
    await loadRegistry(true);
    await router.push('/data');
  } catch (err) {
    deleteError.value = errorMessage(err);
  }
}

// ---- leave guard and shortcut ----
onBeforeRouteLeave(() => (dirty.value && !saving.value ? window.confirm('You have unsaved field changes. Leave anyway?') : true));
const onBeforeUnload = (e: BeforeUnloadEvent) => {
  if (dirty.value) e.preventDefault();
};
const onKey = (e: KeyboardEvent) => {
  if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === 's') {
    e.preventDefault();
    if (dirty.value) save();
  }
};
onMounted(() => {
  load();
  window.addEventListener('beforeunload', onBeforeUnload);
  window.addEventListener('keydown', onKey);
});
onBeforeUnmount(() => {
  window.removeEventListener('beforeunload', onBeforeUnload);
  window.removeEventListener('keydown', onKey);
});
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <div class="cms-crumbs">
          <NuxtLink to="/data">Collections</NuxtLink><span>/</span>
          <NuxtLink :to="`/data/${slug}`">{{ collection?.pluralName ?? slug }}</NuxtLink><span>/</span>
        </div>
        <h1 class="cms-title">Fields &amp; settings</h1>
        <p class="cms-desc">
          Changes apply to every record. Renamed fields keep their values; removed fields keep old values in earlier versions.
        </p>
      </div>
      <div class="cms-actions">
        <span v-if="collection" class="cms-badge">Schema v{{ collection.schemaVersion }}</span>
        <NuxtLink :to="`/data/${slug}`" class="btn btn-secondary">Open records</NuxtLink>
      </div>
    </div>

    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-else-if="loading" class="cms-muted">Loading…</p>
    <template v-else-if="collection">
      <p v-if="viewOnly" class="cms-warning">You can look at these fields, but your role cannot change them.</p>
      <p v-if="lastChanges && !dirty" class="cms-success" role="status">{{ changeSummary }}</p>

      <div class="cms-editor">
        <div class="cms-page">
          <section class="cms-card">
            <h2 class="cms-card-title">Fields</h2>
            <p class="cms-card-desc">The order here is the order in the editor. Groups and lists have their own fields; open them with the arrow.</p>
            <CmsFieldList
              v-model="fields"
              top-level
              :readonly="viewOnly"
              :collections="relationTargets"
              path="fields"
              :errors="errors"
            />
            <p v-if="Object.keys(renames).length" class="cms-muted">
              Renaming: {{ Object.entries(renames).map(([a, b]) => `${a} → ${b}`).join(', ') }}. Stored values move along.
            </p>
            <p v-if="removedNames.length" class="cms-muted">
              Removing: {{ removedNames.join(', ') }}. Their values are dropped from the current records.
            </p>
          </section>

          <section class="cms-card">
            <h2 class="cms-card-title">Collection</h2>
            <div class="cms-form">
              <div class="cms-field w-half" :class="{ 'has-error': errors.name }">
                <label class="cms-label" for="sc-name">Name of one item<span class="req">*</span></label>
                <input id="sc-name" v-model="form.name" class="form-input" :disabled="viewOnly" />
                <span v-if="errors.name" class="cms-field-error">{{ errors.name }}</span>
              </div>
              <div class="cms-field w-half">
                <label class="cms-label" for="sc-plural">Plural</label>
                <input id="sc-plural" v-model="form.pluralName" class="form-input" :disabled="viewOnly" />
              </div>
              <div class="cms-field w-half">
                <label class="cms-label" for="sc-group">Menu group</label>
                <input id="sc-group" v-model="form.group" class="form-input" :disabled="viewOnly" placeholder="Collections" />
              </div>
              <div class="cms-field w-half">
                <span class="cms-label">API name</span>
                <code class="cms-mono" style="padding-top: 0.5rem">/api/v1/cms/public/{{ collection.slug }}</code>
              </div>
              <div class="cms-field w-full">
                <label class="cms-label" for="sc-desc">Description</label>
                <input id="sc-desc" v-model="form.description" class="form-input" :disabled="viewOnly" />
              </div>
              <div class="cms-field w-full">
                <span class="cms-label">Icon</span>
                <div class="cms-chips" role="radiogroup" aria-label="Icon">
                  <label v-for="(icon, key) in cmsIcons" :key="key" class="cms-chip" :class="{ on: form.icon === key }" :title="key">
                    <input v-model="form.icon" type="radio" name="sc-icon" :value="key" :disabled="viewOnly" />
                    <component :is="icon" :size="15" />
                  </label>
                </div>
              </div>
            </div>
          </section>
        </div>

        <aside class="cms-side">
          <section class="cms-card">
            <h2 class="cms-card-title">Settings</h2>
            <div class="cms-field">
              <label class="cms-label" for="sc-title">Title field</label>
              <select id="sc-title" v-model="settings.titleField" class="form-input cms-select" :disabled="viewOnly">
                <option value="">— first text field</option>
                <option v-for="f in textFields" :key="f.name" :value="f.name">{{ f.label || f.name }}</option>
              </select>
              <span class="cms-hint">Shown in lists, search and relationship pickers.</span>
            </div>
            <div class="cms-field">
              <label class="cms-label" for="sc-sort">Default order</label>
              <select id="sc-sort" v-model="settings.defaultSort" class="form-input cms-select" :disabled="viewOnly">
                <option value="">Last changed first</option>
                <option v-for="f in sortFields" :key="`a-${f.name}`" :value="f.name">{{ f.label || f.name }} (A→Z, low→high)</option>
                <option v-for="f in sortFields" :key="`d-${f.name}`" :value="`-${f.name}`">{{ f.label || f.name }} (Z→A, high→low)</option>
              </select>
            </div>
            <label class="cms-check-row"><span class="cms-switch"><input v-model="settings.drafts" type="checkbox" :disabled="viewOnly" /><span /></span> Drafts before publishing</label>
            <label class="cms-check-row"><span class="cms-switch"><input v-model="settings.publicRead" type="checkbox" :disabled="viewOnly" /><span /></span> Published records in the public API</label>
            <div class="cms-field">
              <label class="cms-label" for="sc-max">Versions kept per record</label>
              <input id="sc-max" v-model.number="settings.maxVersions" type="number" min="1" max="500" class="form-input" :disabled="viewOnly" />
            </div>
            <div class="cms-field">
              <span class="cms-label">Columns in the list</span>
              <div class="cms-chips">
                <button
                  v-for="f in columnFields"
                  :key="f.name"
                  type="button"
                  class="cms-chip"
                  :class="{ on: settings.listColumns.includes(f.name) }"
                  :aria-pressed="settings.listColumns.includes(f.name)"
                  :disabled="viewOnly"
                  @click="toggleColumn(f.name)"
                >
                  {{ f.label || f.name }}
                </button>
              </div>
              <span class="cms-hint">None chosen: the first three fields.</span>
            </div>
          </section>

          <section v-if="historyAllowed" class="cms-card">
            <h2 class="cms-card-title"><span><History :size="15" style="vertical-align: -2px" /> History</span></h2>
            <div class="cms-list">
              <div v-for="v in versions" :key="v.version" class="cms-list-item">
                <span class="cms-badge">v{{ v.version }}</span>
                <span class="grow">
                  {{ v.note || 'Fields changed' }}
                  <span class="cms-muted" style="display: block">{{ v.authorEmail ?? 'system' }} · {{ cmsDate(v.createdAtUtc) }}</span>
                </span>
              </div>
              <p v-if="!versions.length" class="cms-muted">No changes yet.</p>
            </div>
          </section>

          <section v-if="collection.canDeleteCollection" class="cms-card">
            <h2 class="cms-card-title">Delete collection</h2>
            <p class="cms-card-desc">Removes the collection and its {{ collection.recordCount }} record{{ collection.recordCount === 1 ? '' : 's' }}. This cannot be undone.</p>
            <div><button type="button" class="btn btn-danger btn-sm" @click="deleting = true; deleteConfirm = ''; deleteError = ''"><Trash2 :size="15" /> Delete…</button></div>
          </section>
        </aside>
      </div>

      <div v-if="!viewOnly" class="cms-savebar">
        <input v-model="note" class="form-input" style="max-width: 24rem; flex: 1" placeholder="What changed? (optional, shown in history)" aria-label="Change note" />
        <div class="cms-actions">
          <span v-if="saveError" class="cms-field-error" role="alert">{{ saveError }}</span>
          <span v-else-if="dirty" class="cms-muted">Unsaved changes</span>
          <button v-if="conflict" type="button" class="btn btn-secondary btn-sm" @click="load(); conflict = false; saveError = ''">Reload</button>
          <button type="button" class="btn btn-primary" :disabled="saving || !dirty" @click="save()"><Save :size="16" /> {{ saving ? 'Saving…' : 'Save fields' }}</button>
        </div>
      </div>
    </template>

    <ConfirmDialog
      :is-open="confirmingRemove"
      title="Remove fields?"
      :message="`${removedNames.join(', ')} will be removed from ${collection?.recordCount} record(s). Earlier versions keep the old values.`"
      confirm-label="Remove and save"
      danger
      @confirm="save(true)"
      @cancel="confirmingRemove = false"
    />

    <AppModal :open="deleting" title="Delete collection" :description="`Type ${slug} to confirm.`" size="sm" @close="deleting = false">
      <form id="delete-collection" class="cms-form" @submit.prevent="remove">
        <div class="cms-field w-full">
          <label class="cms-label" for="dc-confirm">API name</label>
          <input id="dc-confirm" v-model="deleteConfirm" class="form-input cms-mono" :placeholder="slug" autocomplete="off" />
        </div>
        <p v-if="deleteError" class="cms-error w-full">{{ deleteError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" @click="deleting = false">Cancel</button>
        <button type="submit" form="delete-collection" class="btn btn-danger" :disabled="deleteConfirm !== slug">Delete for good</button>
      </template>
    </AppModal>
  </div>
</template>
