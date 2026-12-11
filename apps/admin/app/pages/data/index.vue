<script setup lang="ts">
import { Plus } from 'lucide-vue-next';
import type { CmsCollectionSummary } from '@arabicdiraco/sdk';

useHead({ title: 'Collections' });

const client = useArabicDiracoClient();
const { can, load: loadRegistry } = useCmsRegistry();
const route = useRoute();
const router = useRouter();

const collections = ref<CmsCollectionSummary[]>([]);
const loading = ref(true);
const error = ref('');

async function load() {
  loading.value = true;
  error.value = '';
  try {
    collections.value = await client.cms.collections();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

const groups = computed(() => {
  const map = new Map<string, CmsCollectionSummary[]>();
  for (const c of collections.value) {
    const g = c.group || 'Collections';
    map.set(g, [...(map.get(g) ?? []), c]);
  }
  return [...map.entries()];
});

// ---- new collection popup ----
const creating = ref(false);
const saving = ref(false);
const form = reactive({ name: '', pluralName: '', slug: '', group: '', icon: 'database', description: '' });
const formErrors = ref<Record<string, string>>({});
const formError = ref('');
const slugTouched = ref(false);

/** "Insurance plan" → "Insurance plans", "Company" → "Companies"; editors can type their own plural */
const pluralOf = (name: string) => {
  const n = name.trim();
  if (!n) return '';
  if (/[^aeiou]y$/i.test(n)) return n.slice(0, -1) + 'ies';
  if (/(s|x|z|ch|sh)$/i.test(n)) return n + 'es';
  return n + 's';
};
const plural = computed(() => form.pluralName.trim() || pluralOf(form.name));
const suggestedSlug = computed(() => slugify(plural.value));
watch(suggestedSlug, (s) => {
  if (!slugTouched.value) form.slug = s;
});

function openNew() {
  Object.assign(form, { name: '', pluralName: '', slug: '', group: '', icon: 'database', description: '' });
  slugTouched.value = false;
  formErrors.value = {};
  formError.value = '';
  creating.value = true;
}

async function create() {
  saving.value = true;
  formErrors.value = {};
  formError.value = '';
  try {
    // Start with a title field; the schema page adds the rest.
    const created = await client.cms.createCollection({
      name: form.name.trim(),
      pluralName: plural.value || undefined,
      slug: form.slug.trim() || undefined,
      group: form.group.trim() || null,
      icon: form.icon,
      description: form.description.trim() || null,
      fields: [{ name: 'title', label: 'Title', type: 'text', required: true }],
      settings: { titleField: 'title', drafts: true },
    });
    creating.value = false;
    await loadRegistry(true);
    await router.push(`/data/${created.slug}/schema`);
  } catch (err) {
    formErrors.value = cmsFieldErrors(err);
    formError.value = errorMessage(err);
  } finally {
    saving.value = false;
  }
}

onMounted(async () => {
  await Promise.all([load(), loadRegistry()]);
  if (route.query.new && can('data.schema', 'create')) openNew();
});
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">Collections</h1>
        <p class="cms-desc">
          Your own kinds of content, such as products, services, locations or insurance plans. Each collection gets
          its own fields, editor, versions, permissions and API.
        </p>
      </div>
      <button v-if="can('data.schema', 'create')" type="button" class="btn btn-primary" @click="openNew"><Plus :size="16" /> New collection</button>
    </div>

    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-else-if="loading" class="cms-muted">Loading…</p>
    <div v-else-if="!collections.length" class="cms-card cms-empty">
      <strong>No collections yet</strong>
      <span>Create one to start adding your own content.</span>
      <button v-if="can('data.schema', 'create')" type="button" class="btn btn-primary" @click="openNew"><Plus :size="16" /> New collection</button>
    </div>

    <section v-for="[group, items] in groups" :key="group" class="cms-page" style="gap: 0.75rem">
      <h2 class="cms-muted" style="font-weight: 600; text-transform: uppercase; letter-spacing: 0.04em; font-size: 0.75rem">{{ group }}</h2>
      <div class="cms-grid">
        <NuxtLink v-for="c in items" :key="c.id" :to="`/data/${c.slug}`" class="cms-tile">
          <div class="cms-tile-head">
            <span class="cms-tile-icon"><component :is="cmsIcon(c.icon)" :size="16" /></span>
            <strong>{{ c.pluralName }}</strong>
          </div>
          <span class="cms-muted">{{ c.description || `/${c.slug}` }}</span>
          <div class="cms-chips">
            <span class="cms-badge">{{ c.recordCount }} {{ c.recordCount === 1 ? 'record' : 'records' }}</span>
            <span v-if="c.statusCounts.published" class="cms-badge published">{{ c.statusCounts.published }} published</span>
            <span v-if="c.statusCounts.draft" class="cms-badge">{{ c.statusCounts.draft }} draft</span>
            <span v-if="c.statusCounts.changed" class="cms-badge changed">{{ c.statusCounts.changed }} changed</span>
          </div>
        </NuxtLink>
      </div>
    </section>

    <AppModal :open="creating" title="New collection" description="You choose its fields on the next screen." :busy="saving" @close="creating = false">
      <form id="new-collection" class="cms-form" @submit.prevent="create">
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.name }">
          <label class="cms-label" for="nc-name">Name of one item<span class="req">*</span></label>
          <input id="nc-name" v-model="form.name" class="form-input" placeholder="Insurance plan" required autofocus />
          <span v-if="formErrors.name" class="cms-field-error">{{ formErrors.name }}</span>
        </div>
        <div class="cms-field w-half">
          <label class="cms-label" for="nc-plural">Plural</label>
          <input id="nc-plural" v-model="form.pluralName" class="form-input" :placeholder="pluralOf(form.name) || 'Insurance plans'" />
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': formErrors.slug }">
          <label class="cms-label" for="nc-slug">API name</label>
          <input id="nc-slug" v-model="form.slug" class="form-input cms-mono" placeholder="insurance-plans" @input="slugTouched = true" />
          <span class="cms-hint">Used in addresses: /api/v1/cms/public/{{ form.slug || '…' }}</span>
          <span v-if="formErrors.slug" class="cms-field-error">{{ formErrors.slug }}</span>
        </div>
        <div class="cms-field w-half">
          <label class="cms-label" for="nc-group">Menu group</label>
          <input id="nc-group" v-model="form.group" class="form-input" placeholder="Products" />
        </div>
        <div class="cms-field w-full">
          <span class="cms-label">Icon</span>
          <div class="cms-chips" role="radiogroup" aria-label="Icon">
            <label v-for="(icon, key) in cmsIcons" :key="key" class="cms-chip" :class="{ on: form.icon === key }" :title="key">
              <input v-model="form.icon" type="radio" name="nc-icon" :value="key" />
              <component :is="icon" :size="15" />
            </label>
          </div>
        </div>
        <div class="cms-field w-full">
          <label class="cms-label" for="nc-desc">Description</label>
          <input id="nc-desc" v-model="form.description" class="form-input" placeholder="What editors keep here" />
        </div>
        <p v-if="formError && !Object.keys(formErrors).length" class="cms-error w-full">{{ formError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="saving" @click="creating = false">Cancel</button>
        <button type="submit" form="new-collection" class="btn btn-primary" :disabled="saving || !form.name.trim()">{{ saving ? 'Creating…' : 'Create and add fields' }}</button>
      </template>
    </AppModal>
  </div>
</template>
