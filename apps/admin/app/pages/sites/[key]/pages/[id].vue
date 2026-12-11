<script setup lang="ts">
import type { SitePageInput } from '@arabicdiraco/sdk';

const route = useRoute();
const key = computed(() => String(route.params.key));
const id = computed(() => String(route.params.id));
const isNew = computed(() => id.value === 'new');
const client = useArabicDiracoClient();

const empty = (): SitePageInput => ({
  slug: '', title: '', kicker: '', summary: '', heroImageUrl: '', backHref: '', backLabel: '',
  sections: [], seoTitle: '', seoDescription: '', ogImageUrl: '', isPublished: false, sortOrder: 0, translations: {}
});

const form = ref<SitePageInput | null>(isNew.value ? empty() : null);
const saving = ref(false);
const error = ref('');
const saved = ref(route.query.saved === '1');
const slugTouched = ref(!isNew.value);

onMounted(async () => {
  if (isNew.value) return;
  try {
    const { id: _id, updatedAtUtc: _u, ...rest } = await client.getSitePageAdmin(key.value, id.value);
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
    const page = await client.saveSitePage(key.value, form.value, isNew.value ? undefined : id.value);
    saved.value = true;
    if (isNew.value) await navigateTo(`/sites/${key.value}/pages/${page.id}?saved=1`, { replace: true });
    const { id: _id, updatedAtUtc: _u, ...rest } = page;
    form.value = rest;
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    saving.value = false;
  }
}

async function remove() {
  if (!confirm('Delete this page? It disappears from the website.')) return;
  try {
    await client.deleteSitePage(key.value, id.value);
    await navigateTo(`/sites/${key.value}/pages`);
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
          <NuxtLink :to="`/sites/${key}/pages`">Pages</NuxtLink>
        </p>
        <h1 class="site-title">{{ isNew ? 'New page' : form?.title || 'Page' }}</h1>
      </div>
      <div class="site-actions">
        <button v-if="!isNew" class="btn btn-danger" @click="remove">Delete</button>
        <button class="btn btn-primary" :disabled="saving || !form" @click="save">{{ saving ? 'Saving…' : 'Save page' }}</button>
      </div>
    </div>
    <p v-if="error" class="site-error">{{ error }}</p>
    <p v-if="saved" class="site-success">Page saved. The website shows the changes within a minute.</p>

    <template v-if="form">
      <section class="site-card">
        <h2 class="site-card-title">Title band</h2>
        <div class="site-row">
          <div class="site-field">
            <label class="site-label" for="p-title">Title</label>
            <input id="p-title" v-model="form.title" class="form-input" />
          </div>
          <div class="site-field">
            <label class="site-label" for="p-slug">Address</label>
            <input id="p-slug" v-model="form.slug" class="form-input" placeholder="about or corporate/governance" @input="slugTouched = true" />
            <span class="site-hint">Lowercase letters, numbers, hyphens and slashes. "home" is the homepage.</span>
          </div>
        </div>
        <div class="site-field">
          <label class="site-label" for="p-kicker">Kicker</label>
          <input id="p-kicker" v-model="form.kicker" class="form-input" placeholder="Small uppercase line above the title" />
        </div>
        <div class="site-field">
          <label class="site-label" for="p-summary">Summary</label>
          <textarea id="p-summary" v-model="form.summary" class="form-input" rows="2"></textarea>
        </div>
        <div class="site-row">
          <div class="site-field">
            <label class="site-label" for="p-backlabel">"Back to" link text</label>
            <input id="p-backlabel" v-model="form.backLabel" class="form-input" placeholder="Back to Corporate (optional)" />
          </div>
          <div class="site-field">
            <label class="site-label" for="p-backhref">"Back to" link address</label>
            <input id="p-backhref" v-model="form.backHref" class="form-input" placeholder="/corporate" />
          </div>
        </div>
        <SitesImageField id="p-hero" v-model="form.heroImageUrl" label="Page image (optional)" hint="On the homepage this replaces the globe in the hero." />
      </section>

      <section class="site-card">
        <h2 class="site-card-title">Content blocks</h2>
        <p class="site-card-desc">The page body, from top to bottom.</p>
        <SitesBlockEditor v-model="form.sections" />
      </section>

      <section class="site-card">
        <h2 class="site-card-title">SEO</h2>
        <div class="site-field">
          <label class="site-label" for="p-seot">SEO title</label>
          <input id="p-seot" v-model="form.seoTitle" class="form-input" placeholder="Defaults to the page title" />
        </div>
        <div class="site-field">
          <label class="site-label" for="p-seod">SEO description</label>
          <textarea id="p-seod" v-model="form.seoDescription" class="form-input" rows="2" placeholder="Defaults to the summary"></textarea>
        </div>
        <SitesImageField id="p-og" v-model="form.ogImageUrl" label="Sharing image" />
      </section>

      <section class="site-card">
        <h2 class="site-card-title">Arabic <span lang="ar">(العربية)</span></h2>
        <SitesTranslationEditor v-model="form.translations" :source="form" />
      </section>

      <section class="site-card">
        <h2 class="site-card-title">Publishing</h2>
        <label class="site-check"><input v-model="form.isPublished" type="checkbox" /> Published on the website</label>
        <div class="site-field" style="max-width: 12rem">
          <label class="site-label" for="p-order">Sort order</label>
          <input id="p-order" v-model.number="form.sortOrder" type="number" class="form-input" />
        </div>
      </section>
    </template>
  </div>
</template>
