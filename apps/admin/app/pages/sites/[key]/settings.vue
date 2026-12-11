<script setup lang="ts">
import type { SiteInput } from '@arabicdiraco/sdk';

const route = useRoute();
const key = computed(() => String(route.params.key));
const client = useArabicDiracoClient();

const form = ref<SiteInput | null>(null);
const saving = ref(false);
const error = ref('');
const saved = ref(false);

onMounted(async () => {
  try {
    const { id: _id, key: _key, updatedAtUtc: _u, ...rest } = await client.getSiteAdmin(key.value);
    form.value = rest;
  } catch (err) {
    error.value = errorMessage(err);
  }
});

async function save() {
  if (!form.value) return;
  saving.value = true;
  error.value = '';
  saved.value = false;
  try {
    const clean = (links: { label: string; href: string }[]) => links.filter((l) => l.label.trim() && l.href.trim());
    const { id: _id, key: _key, updatedAtUtc: _u, ...rest } = await client.saveSite(key.value, {
      ...form.value,
      navigation: clean(form.value.navigation),
      footerLinks: clean(form.value.footerLinks),
      socialLinks: clean(form.value.socialLinks)
    });
    form.value = rest;
    saved.value = true;
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    saving.value = false;
  }
}
</script>

<template>
  <div class="site-page">
    <div class="site-header">
      <div>
        <p class="site-crumbs"><NuxtLink to="/sites">Websites</NuxtLink> / <NuxtLink :to="`/sites/${key}`">{{ form?.name || key }}</NuxtLink></p>
        <h1 class="site-title">Global settings</h1>
        <p class="site-desc">Applies to every page of the website.</p>
      </div>
      <div class="site-actions">
        <button class="btn btn-primary" :disabled="saving || !form" @click="save">{{ saving ? 'Saving…' : 'Save settings' }}</button>
      </div>
    </div>
    <p v-if="error" class="site-error">{{ error }}</p>
    <p v-if="saved" class="site-success">Settings saved. The website shows the changes within a minute.</p>

    <template v-if="form">
      <section class="site-card">
        <h2 class="site-card-title">Identity</h2>
        <div class="site-row">
          <div class="site-field">
            <label class="site-label" for="s-name">Name</label>
            <input id="s-name" v-model="form.name" class="form-input" />
          </div>
          <div class="site-field">
            <label class="site-label" for="s-tagline">Tagline</label>
            <input id="s-tagline" v-model="form.tagline" class="form-input" />
          </div>
        </div>
        <SitesImageField id="s-logo" v-model="form.logoUrl" label="Logo" hint="Used on the DIRACO company site; leave empty to show the Diraco wordmark. Product sites always show the shared DIRACO logo." />
      </section>

      <section class="site-card">
        <h2 class="site-card-title">Contact details</h2>
        <p class="site-card-desc">Shown on the contact and legal pages. Empty fields are not shown.</p>
        <div class="site-row">
          <div class="site-field">
            <label class="site-label" for="s-email">Email</label>
            <input id="s-email" v-model="form.contactEmail" type="email" class="form-input" />
          </div>
          <div class="site-field">
            <label class="site-label" for="s-phone">Phone</label>
            <input id="s-phone" v-model="form.contactPhone" class="form-input" />
          </div>
        </div>
        <div class="site-field">
          <label class="site-label" for="s-address">Registered address</label>
          <textarea id="s-address" v-model="form.address" class="form-input" rows="3"></textarea>
        </div>
      </section>

      <section class="site-card">
        <h2 class="site-card-title">Navigation</h2>
        <p class="site-card-desc">Links in the top bar, in this order.</p>
        <SitesLinkListEditor v-model="form.navigation" />
      </section>

      <section class="site-card">
        <h2 class="site-card-title">Footer</h2>
        <div class="site-field">
          <label class="site-label" for="s-footer">Footer text</label>
          <textarea id="s-footer" v-model="form.footerText" class="form-input" rows="2"></textarea>
        </div>
        <div class="site-field">
          <span class="site-label">Footer links</span>
          <SitesLinkListEditor v-model="form.footerLinks" />
        </div>
        <div class="site-field">
          <span class="site-label">Social media links</span>
          <SitesLinkListEditor v-model="form.socialLinks" add-label="Add social link" href-placeholder="https://…" />
        </div>
        <div class="site-field">
          <label class="site-label" for="s-legal">Legal notice</label>
          <textarea id="s-legal" v-model="form.legalNotice" class="form-input" rows="3"></textarea>
          <span class="site-hint">Shown in small print at the bottom of every page.</span>
        </div>
      </section>

      <section class="site-card">
        <h2 class="site-card-title">Default SEO</h2>
        <p class="site-card-desc">Used when a page has no SEO title, description or image of its own.</p>
        <div class="site-field">
          <label class="site-label" for="s-seot">Default title</label>
          <input id="s-seot" v-model="form.defaultSeoTitle" class="form-input" />
        </div>
        <div class="site-field">
          <label class="site-label" for="s-seod">Default description</label>
          <textarea id="s-seod" v-model="form.defaultSeoDescription" class="form-input" rows="2"></textarea>
        </div>
        <SitesImageField id="s-og" v-model="form.defaultOgImageUrl" label="Default sharing image" />
      </section>

      <section class="site-card">
        <h2 class="site-card-title">Arabic <span lang="ar">(العربية)</span></h2>
        <SitesTranslationEditor v-model="form.translations" :source="form" />
      </section>
    </template>
  </div>
</template>
