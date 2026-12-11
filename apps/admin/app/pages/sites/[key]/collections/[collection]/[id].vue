<script setup lang="ts">
import type { SiteEntryInput } from '@arabicdiraco/sdk';

const route = useRoute();
const key = computed(() => String(route.params.key));
const collection = computed(() => findSiteCollection(String(route.params.collection)));
const id = computed(() => String(route.params.id));
const isNew = computed(() => id.value === 'new');
const client = useArabicDiracoClient();

const empty = (): SiteEntryInput => ({
  collection: collection.value.key, slug: '', title: '', kicker: '', summary: '', body: '', imageUrl: '', link: '',
  fields: [], seoTitle: '', seoDescription: '', isPublished: false, isFeatured: false, sortOrder: 0, publishedAtUtc: null, translations: {}
});

const form = ref<SiteEntryInput | null>(isNew.value ? empty() : null);
const saving = ref(false);
const error = ref('');
const saved = ref(route.query.saved === '1');
const slugTouched = ref(!isNew.value);

/** yyyy-mm-dd for the date input. */
const publishedDate = computed({
  get: () => form.value?.publishedAtUtc?.slice(0, 10) ?? '',
  set: (value: string) => {
    if (form.value) form.value.publishedAtUtc = value ? `${value}T00:00:00Z` : null;
  }
});

onMounted(async () => {
  if (isNew.value) return;
  try {
    const { id: _id, updatedAtUtc: _u, ...rest } = await client.getSiteEntryAdmin(key.value, id.value);
    form.value = rest;
  } catch (err) {
    error.value = errorMessage(err);
  }
});

watch(() => form.value?.title, (title) => {
  if (form.value && !slugTouched.value && title) form.value.slug = slugify(title);
});

async function save() {
  if (!form.value) return;
  saving.value = true;
  error.value = '';
  saved.value = false;
  try {
    const body = { ...form.value, fields: form.value.fields.filter((f) => f.label.trim() && f.value.trim()) };
    const entry = await client.saveSiteEntry(key.value, body, isNew.value ? undefined : id.value);
    saved.value = true;
    if (isNew.value) await navigateTo(`/sites/${key.value}/collections/${collection.value.key}/${entry.id}?saved=1`, { replace: true });
    const { id: _id, updatedAtUtc: _u, ...rest } = entry;
    form.value = rest;
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    saving.value = false;
  }
}

async function remove() {
  if (!confirm(`Delete this ${collection.value.singular}? It disappears from the website.`)) return;
  try {
    await client.deleteSiteEntry(key.value, id.value);
    await navigateTo(`/sites/${key.value}/collections/${collection.value.key}`);
  } catch (err) {
    error.value = errorMessage(err);
  }
}
</script>

<template>
  <div class="site-page">
    <div class="site-header">
      <div>
        <p class="site-crumbs">
          <NuxtLink to="/sites">Websites</NuxtLink> / <NuxtLink :to="`/sites/${key}`">{{ key }}</NuxtLink> /
          <NuxtLink :to="`/sites/${key}/collections/${collection.key}`">{{ collection.label }}</NuxtLink>
        </p>
        <h1 class="site-title">{{ isNew ? `New ${collection.singular}` : form?.title || collection.singular }}</h1>
      </div>
      <div class="site-actions">
        <button v-if="!isNew" class="btn btn-danger" @click="remove">Delete</button>
        <button class="btn btn-primary" :disabled="saving || !form" @click="save">{{ saving ? 'Saving…' : 'Save' }}</button>
      </div>
    </div>
    <p v-if="error" class="site-error">{{ error }}</p>
    <p v-if="saved" class="site-success">Saved. The website shows the changes within a minute.</p>

    <template v-if="form">
      <section class="site-card">
        <h2 class="site-card-title">Content</h2>
        <div class="site-row">
          <div class="site-field">
            <label class="site-label" for="e-title">{{ collection.key === 'leadership' ? 'Name' : 'Title' }}</label>
            <input id="e-title" v-model="form.title" class="form-input" />
          </div>
          <div class="site-field">
            <label class="site-label" for="e-slug">Address</label>
            <input id="e-slug" v-model="form.slug" class="form-input" @input="slugTouched = true" />
            <span v-if="collection.hasPage" class="site-hint">
              Page address: /{{ collection.key === 'divisions' ? 'activities' : collection.key }}/{{ form.slug || '…' }}
            </span>
          </div>
        </div>
        <div class="site-field">
          <label class="site-label" for="e-kicker">{{ collection.kickerLabel }}</label>
          <input id="e-kicker" v-model="form.kicker" class="form-input" />
        </div>
        <div class="site-field">
          <label class="site-label" for="e-summary">Summary</label>
          <textarea id="e-summary" v-model="form.summary" class="form-input" rows="2"></textarea>
          <span class="site-hint">Shown on cards and lists.</span>
        </div>
        <div class="site-field">
          <label class="site-label" for="e-body">{{ collection.key === 'leadership' ? 'Biography' : 'Full text' }}</label>
          <textarea id="e-body" v-model="form.body" class="form-input" rows="10"></textarea>
          <span class="site-hint">Leave a blank line between paragraphs. Start lines with "- " for a list; a short line above a list becomes its heading.</span>
        </div>
        <SitesImageField id="e-image" v-model="form.imageUrl" :label="collection.key === 'leadership' ? 'Portrait' : 'Image or logo'" />
        <div class="site-field">
          <label class="site-label" for="e-link">Link</label>
          <input id="e-link" v-model="form.link" class="form-input" placeholder="https://… or /investments (optional)" />
          <span class="site-hint">{{ collection.hasPage ? 'Shown as a button on the item\'s page.' : 'Cards link here, e.g. to the company\'s own website.' }}</span>
        </div>
      </section>

      <section class="site-card">
        <h2 class="site-card-title">Key information</h2>
        <p class="site-card-desc">Labelled facts, e.g. country, licence number or supervisory authority. Only enter verified information.</p>
        <SitesFieldListEditor v-model="form.fields" />
      </section>

      <section class="site-card">
        <h2 class="site-card-title">Publishing &amp; SEO</h2>
        <div class="site-actions">
          <label class="site-check"><input v-model="form.isPublished" type="checkbox" /> Published on the website</label>
          <label class="site-check"><input v-model="form.isFeatured" type="checkbox" /> Featured</label>
        </div>
        <div class="site-row">
          <div class="site-field">
            <label class="site-label" for="e-date">Publication date</label>
            <input id="e-date" v-model="publishedDate" type="date" class="form-input" />
          </div>
          <div class="site-field">
            <label class="site-label" for="e-order">Sort order</label>
            <input id="e-order" v-model.number="form.sortOrder" type="number" class="form-input" />
            <span class="site-hint">Lower numbers come first; equal numbers are sorted newest first.</span>
          </div>
        </div>
        <div v-if="collection.hasPage" class="site-row">
          <div class="site-field">
            <label class="site-label" for="e-seot">SEO title</label>
            <input id="e-seot" v-model="form.seoTitle" class="form-input" placeholder="Defaults to the title" />
          </div>
          <div class="site-field">
            <label class="site-label" for="e-seod">SEO description</label>
            <input id="e-seod" v-model="form.seoDescription" class="form-input" placeholder="Defaults to the summary" />
          </div>
        </div>
      </section>

      <section class="site-card">
        <h2 class="site-card-title">Arabic <span lang="ar">(العربية)</span></h2>
        <SitesTranslationEditor v-model="form.translations" :source="form" />
      </section>
    </template>
  </div>
</template>
