<script setup lang="ts">
import { ArrowDown, ArrowUp, Eye, Plus, RotateCcw, Trash2 } from 'lucide-vue-next';
import type { NavigationAdmin, NavigationDocument, NavigationGroup, NavigationLink, NavigationSite } from '@arabicdiraco/sdk';

useHead({ title: 'Menu & footer' });

const client = useArabicDiracoClient();

const data = ref<NavigationAdmin | null>(null);
const draft = ref<NavigationDocument | null>(null);
const saved = ref('');
const loading = ref(true);
const saving = ref(false);
const error = ref('');
const notice = ref('');
const errors = ref<Record<string, string>>({});
const conflict = ref(false);
const previewSite = ref('main');

const MAX_HEADER = 20;
const MAX_GROUPS = 6;
const MAX_GROUP_LINKS = 20;

const clone = <T>(value: T): T => JSON.parse(JSON.stringify(value));
const snapshot = (doc: NavigationDocument | null) => JSON.stringify(doc ?? null);
const viewOnly = computed(() => !data.value?.canEdit);
const dirty = computed(() => !!draft.value && snapshot(draft.value) !== saved.value);
const sites = computed<NavigationSite[]>(() => data.value?.sites ?? []);
const hasProducts = computed(() => sites.value.some((s) => s.kind === 'product'));

/** Fills in what older or default documents may lack, so the form can bind to every field. */
function prepare(doc: NavigationDocument): NavigationDocument {
  const fixLink = (l: NavigationLink): NavigationLink => ({ ...l, labels: { ...(l.labels ?? {}) }, hiddenOn: [...(l.hiddenOn ?? [])], local: !!l.local });
  return {
    mainSiteUrl: doc.mainSiteUrl ?? '',
    header: (doc.header ?? []).map(fixLink),
    footer: (doc.footer ?? []).map((g) => ({ ...g, titles: { ...(g.titles ?? {}) }, hiddenOn: [...(g.hiddenOn ?? [])], links: (g.links ?? []).map(fixLink) })),
  };
}

async function load() {
  loading.value = true;
  error.value = '';
  conflict.value = false;
  try {
    data.value = await client.navigation.get();
    draft.value = prepare(clone(data.value.document));
    saved.value = snapshot(draft.value);
    errors.value = {};
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

let seq = 0;
const newId = () => `n${Date.now().toString(36)}${(seq++).toString(36)}`;
const newLink = (): NavigationLink => ({ id: newId(), label: '', labels: {}, href: '/', local: false, hiddenOn: [] });

// ---- editing helpers ----
function move<T>(list: T[], index: number, by: number) {
  const to = index + by;
  if (to < 0 || to >= list.length) return;
  const [item] = list.splice(index, 1);
  list.splice(to, 0, item!);
}
const isPath = (href: string) => href.trim().startsWith('/') && !href.trim().startsWith('//');
const shownOn = (hiddenOn: string[], site: string) => !hiddenOn.includes(site);
function toggleSite(hiddenOn: string[], site: string) {
  const i = hiddenOn.indexOf(site);
  if (i >= 0) hiddenOn.splice(i, 1);
  else hiddenOn.push(site);
}
function setArabic(target: { labels?: Record<string, string> | null; titles?: Record<string, string> | null }, key: 'labels' | 'titles', value: string) {
  const map = { ...(target[key] ?? {}) };
  if (value.trim()) map.ar = value;
  else delete map.ar;
  target[key] = map;
}
const err = (path: string) => errors.value[path];

function addHeaderLink() {
  draft.value?.header.push(newLink());
}
function addGroup() {
  draft.value?.footer.push({ id: newId(), title: '', titles: {}, hiddenOn: [], links: [newLink()] });
}
function restoreDefault() {
  if (!data.value || !draft.value) return;
  const keepUrl = draft.value.mainSiteUrl;
  draft.value = prepare(clone(data.value.defaultDocument));
  draft.value.mainSiteUrl = keepUrl;
  errors.value = {};
  notice.value = 'The default links are back in the editor. Save to use them.';
}
function discard() {
  if (!saved.value) return;
  draft.value = JSON.parse(saved.value);
  errors.value = {};
}

async function save() {
  if (!draft.value || !data.value) return;
  saving.value = true;
  error.value = '';
  notice.value = '';
  errors.value = {};
  conflict.value = false;
  const doc: NavigationDocument = clone(draft.value);
  doc.mainSiteUrl = doc.mainSiteUrl?.trim() || null;
  try {
    data.value = await client.navigation.update(doc, data.value.revision);
    draft.value = prepare(clone(data.value.document));
    saved.value = snapshot(draft.value);
    notice.value = 'Saved. The websites show the new menu and footer within a minute.';
  } catch (e) {
    errors.value = cmsFieldErrors(e);
    error.value = errorMessage(e);
    conflict.value = cmsErrorCode(e) === 'REVISION_CHANGED';
  } finally {
    saving.value = false;
  }
}

// ---- preview: what the chosen site will show (the server decides this for real) ----
const preview = computed(() => {
  const doc = draft.value;
  if (!doc) return null;
  const site = previewSite.value;
  const main = (doc.mainSiteUrl ?? '').trim().replace(/\/$/, '');
  // A main-website page on a product site needs the main website's address; without it the link is left out.
  const mainPage = (l: NavigationLink) => isPath(l.href) && !l.local && site !== 'main';
  const href = (l: NavigationLink) => (mainPage(l) ? main + l.href.trim() : l.href.trim());
  const links = (list: NavigationLink[]) =>
    list
      .filter((l) => shownOn(l.hiddenOn, site) && l.label.trim() && !(mainPage(l) && !main))
      .map((l) => ({ id: l.id, label: l.label.trim(), href: href(l) }));
  return {
    header: links(doc.header),
    footer: doc.footer.filter((g) => shownOn(g.hiddenOn, site)).map((g) => ({ id: g.id, title: g.title, links: links(g.links) })).filter((g) => g.links.length),
  };
});

const siteName = (key: string) => sites.value.find((s) => s.key === key)?.name ?? key;
const siteTitle = (s: NavigationSite) => [s.host, s.status && s.status !== 'active' ? s.status : null].filter(Boolean).join(' · ');
const hiddenSummary = (hiddenOn: string[]) => (hiddenOn.length ? `Hidden on ${hiddenOn.map(siteName).join(', ')}` : 'On every site');

onBeforeRouteLeave(() => (dirty.value && !saving.value ? window.confirm('You have unsaved changes to the menu and footer. Leave anyway?') : true));
onMounted(load);
</script>

<template>
  <div class="cms-page nv-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">Menu &amp; footer</h1>
        <p class="cms-desc">
          One menu bar and footer for the main website and every product's website. Each link is shown everywhere unless
          you switch a site off for it.
        </p>
      </div>
      <button v-if="!viewOnly && draft" type="button" class="btn btn-secondary" :disabled="saving" @click="restoreDefault">
        <RotateCcw :size="15" /> Default links
      </button>
    </div>

    <p v-if="error" class="cms-error">
      {{ error }}
      <button v-if="conflict" type="button" class="btn btn-secondary btn-sm nv-reload" @click="load">Reload</button>
    </p>
    <p v-if="notice" class="cms-success">{{ notice }}</p>
    <p v-if="loading" class="cms-muted">Loading…</p>

    <template v-else-if="data && draft">
      <p class="cms-hint">
        <template v-if="data.isDefault">Nothing saved yet: every site shows the main website's usual links.</template>
        <template v-else>Last saved {{ cmsDate(data.updatedAtUtc) }}<template v-if="data.updatedBy"> by {{ data.updatedBy }}</template>.</template>
        <template v-if="viewOnly"> You can look but not change it: that takes an administrator.</template>
      </p>

      <!-- Main website address -->
      <section class="cms-card nv-card">
        <h2 class="cms-card-title">Main website address</h2>
        <p class="cms-card-desc">Links to pages of the main website, such as /news, point here when they are shown on a product's site.</p>
        <div class="cms-field nv-url" :class="{ 'has-error': err('mainSiteUrl') }">
          <label class="cms-label" for="nv-main-url">Address</label>
          <input id="nv-main-url" v-model="draft.mainSiteUrl" class="form-input" type="url" placeholder="https://diraco.com" :disabled="viewOnly" autocomplete="off" />
          <span v-if="err('mainSiteUrl')" class="cms-field-error">{{ err('mainSiteUrl') }}</span>
        </div>
        <p v-if="hasProducts && !draft.mainSiteUrl?.trim()" class="cms-warning nv-warn">
          Without this address, product sites leave out the links to main-website pages.
        </p>
      </section>

      <!-- Preview -->
      <section class="cms-card nv-card">
        <div class="nv-card-head">
          <h2 class="cms-card-title"><Eye :size="16" /> Preview</h2>
          <label class="nv-preview-pick">
            <span class="cms-hint">Site</span>
            <select v-model="previewSite" class="form-input cms-select" aria-label="Site to preview">
              <option v-for="s in sites" :key="s.key" :value="s.key">{{ s.name }}</option>
            </select>
          </label>
        </div>
        <div v-if="preview" class="nv-preview">
          <p class="nv-preview-label">Menu bar</p>
          <div class="nv-preview-row">
            <span v-for="l in preview.header" :key="l.id" class="nv-preview-link" :title="l.href">{{ l.label }}</span>
            <span v-if="!preview.header.length" class="cms-muted">No links on this site.</span>
          </div>
          <p class="nv-preview-label">Footer</p>
          <div class="nv-preview-foot">
            <div v-for="g in preview.footer" :key="g.id" class="nv-preview-group">
              <strong>{{ g.title }}</strong>
              <span v-for="l in g.links" :key="l.id" :title="l.href">{{ l.label }}</span>
            </div>
            <span v-if="!preview.footer.length" class="cms-muted">No footer links on this site.</span>
          </div>
        </div>
      </section>

      <!-- Menu bar -->
      <section class="cms-card nv-card">
        <div class="nv-card-head">
          <div class="nv-card-text">
            <h2 class="cms-card-title">Menu bar</h2>
            <p class="cms-card-desc">The links across the top, in this order. {{ draft.header.length }} of {{ MAX_HEADER }}.</p>
          </div>
          <button v-if="!viewOnly" type="button" class="btn btn-secondary btn-sm" :disabled="draft.header.length >= MAX_HEADER" @click="addHeaderLink">
            <Plus :size="14" /> Add link
          </button>
        </div>
        <p v-if="err('header')" class="cms-field-error">{{ err('header') }}</p>
        <div class="nv-list">
          <NavLinkRow
            v-for="(l, i) in draft.header" :key="l.id" :link="l" :index="i" :count="draft.header.length" :sites="sites"
            :view-only="viewOnly" :path="`header[${i}]`" :errors="errors"
            @move="(by) => move(draft!.header, i, by)" @remove="draft!.header.splice(i, 1)"
          />
          <p v-if="!draft.header.length" class="cms-muted">No links in the menu bar.</p>
        </div>
      </section>

      <!-- Footer -->
      <section class="cms-card nv-card">
        <div class="nv-card-head">
          <div class="nv-card-text">
            <h2 class="cms-card-title">Footer</h2>
            <p class="cms-card-desc">Groups of links at the bottom. On the main website the first group is the top row of the footer.</p>
          </div>
          <button v-if="!viewOnly" type="button" class="btn btn-secondary btn-sm" :disabled="draft.footer.length >= MAX_GROUPS" @click="addGroup">
            <Plus :size="14" /> Add group
          </button>
        </div>
        <p v-if="err('footer')" class="cms-field-error">{{ err('footer') }}</p>
        <div class="cms-rows">
          <div v-for="(g, gi) in draft.footer" :key="g.id" class="cms-row nv-group">
            <div class="cms-row-head">
              <span>{{ g.title || 'New group' }} <small class="cms-hint">· {{ hiddenSummary(g.hiddenOn) }}</small></span>
              <template v-if="!viewOnly">
                <button type="button" class="cms-icon-btn" :disabled="gi === 0" :aria-label="`Move ${g.title || 'group'} up`" @click="move(draft.footer, gi, -1)"><ArrowUp :size="15" /></button>
                <button type="button" class="cms-icon-btn" :disabled="gi === draft.footer.length - 1" :aria-label="`Move ${g.title || 'group'} down`" @click="move(draft.footer, gi, 1)"><ArrowDown :size="15" /></button>
                <button type="button" class="cms-icon-btn" :aria-label="`Remove group ${g.title || ''}`" @click="draft.footer.splice(gi, 1)"><Trash2 :size="15" /></button>
              </template>
            </div>
            <div class="cms-row-body">
              <div class="nv-group-fields">
                <div class="cms-field" :class="{ 'has-error': err(`footer[${gi}].title`) }">
                  <label class="cms-label" :for="`nv-g-title-${g.id}`">Group title</label>
                  <input :id="`nv-g-title-${g.id}`" v-model="g.title" class="form-input" maxlength="60" :disabled="viewOnly" />
                  <span v-if="err(`footer[${gi}].title`)" class="cms-field-error">{{ err(`footer[${gi}].title`) }}</span>
                </div>
                <div class="cms-field">
                  <label class="cms-label" :for="`nv-g-ar-${g.id}`">Arabic title <span class="cms-hint">(optional)</span></label>
                  <input :id="`nv-g-ar-${g.id}`" :value="g.titles?.ar ?? ''" class="form-input" dir="rtl" lang="ar" maxlength="60" :disabled="viewOnly" @input="setArabic(g, 'titles', ($event.target as HTMLInputElement).value)" />
                </div>
              </div>
              <div class="nv-sites" role="group" :aria-label="`Sites that show the group ${g.title}`">
                <span class="nv-sites-label">Group shown on</span>
                <label v-for="s in sites" :key="s.key" class="nv-site" :class="{ on: shownOn(g.hiddenOn, s.key) }" :title="siteTitle(s)">
                  <input type="checkbox" :checked="shownOn(g.hiddenOn, s.key)" :disabled="viewOnly" @change="toggleSite(g.hiddenOn, s.key)" />
                  {{ s.name }}
                </label>
              </div>
              <p v-if="err(`footer[${gi}].links`)" class="cms-field-error">{{ err(`footer[${gi}].links`) }}</p>
              <div class="nv-list nv-group-links">
                <NavLinkRow
                  v-for="(l, i) in g.links" :key="l.id" :link="l" :index="i" :count="g.links.length" :sites="sites"
                  :view-only="viewOnly" :path="`footer[${gi}].links[${i}]`" :errors="errors"
                  @move="(by) => move(g.links, i, by)" @remove="g.links.splice(i, 1)"
                />
              </div>
              <button v-if="!viewOnly" type="button" class="btn btn-ghost btn-sm nv-add-sub" :disabled="g.links.length >= MAX_GROUP_LINKS" @click="g.links.push(newLink())">
                <Plus :size="14" /> Add link to {{ g.title || 'this group' }}
              </button>
            </div>
          </div>
          <p v-if="!draft.footer.length" class="cms-muted">No footer groups.</p>
        </div>
      </section>

      <div v-if="!viewOnly && dirty" class="cms-savebar">
        <span class="cms-hint">Unsaved changes</span>
        <div class="cms-actions">
          <button type="button" class="btn btn-secondary" :disabled="saving" @click="discard">Discard</button>
          <button type="button" class="btn btn-primary" :disabled="saving" @click="save">{{ saving ? 'Saving…' : 'Save' }}</button>
        </div>
      </div>
    </template>
  </div>
</template>

<style scoped>
.nv-page { max-width: 64rem; }
.nv-card { display: flex; flex-direction: column; gap: 0.875rem; }
.nv-card-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 0.75rem; flex-wrap: wrap; }
.nv-card-head .cms-card-title { display: inline-flex; align-items: center; gap: 0.5rem; }
.nv-url { max-width: 28rem; }
.nv-warn { justify-content: flex-start; }
.nv-reload { margin-left: 0.5rem; }
.nv-card-text { display: flex; flex-direction: column; gap: 0.25rem; }
.nv-list { display: flex; flex-direction: column; }
.nv-group-fields { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 0.75rem 1rem; max-width: 36rem; }
.nv-group-links { margin-top: 0.75rem; padding-top: 0.25rem; border-top: 1px solid var(--border); }
.nv-group-links > :first-child { border-top: 0; }
.nv-sites { display: flex; flex-wrap: wrap; align-items: center; gap: 0.375rem; margin-top: 0.75rem; }
.nv-sites-label { font-size: 0.75rem; color: var(--muted-foreground); margin-right: 0.25rem; }
.nv-site { display: inline-flex; align-items: center; gap: 0.375rem; padding: 0.1875rem 0.625rem; border: 1px solid var(--border); border-radius: 999px; font-size: 0.75rem; cursor: pointer; user-select: none; color: var(--muted-foreground); text-decoration: line-through; background: var(--background); }
.nv-site.on { background: var(--primary); color: var(--primary-foreground); border-color: var(--primary); text-decoration: none; }
.nv-site input { position: absolute; opacity: 0; width: 0; height: 0; }
.nv-site:has(input:focus-visible) { box-shadow: 0 0 0 3px var(--accent-focus); }
.nv-add-sub { align-self: flex-start; margin-top: 0.25rem; }
.nv-preview { display: flex; flex-direction: column; gap: 0.5rem; }
.nv-preview-label { font-size: 0.75rem; font-weight: 500; color: var(--muted-foreground); text-transform: uppercase; letter-spacing: 0.04em; margin: 0.25rem 0 0; }
.nv-preview-row { display: flex; flex-wrap: wrap; gap: 0.25rem 1.25rem; padding: 0.75rem 1rem; border: 1px solid var(--border); border-radius: var(--radius-md); font-size: 0.875rem; font-weight: 500; }
.nv-preview-foot { display: flex; flex-wrap: wrap; gap: 1rem 2.5rem; padding: 0.75rem 1rem; border: 1px solid var(--border); border-radius: var(--radius-md); font-size: 0.8125rem; color: var(--muted-foreground); }
.nv-preview-group { display: flex; flex-direction: column; gap: 0.25rem; }
.nv-preview-group strong { color: var(--foreground); font-weight: 500; }
.nv-preview-pick { display: inline-flex; align-items: center; gap: 0.5rem; }
.nv-preview-pick select { min-width: 12rem; }
@media (max-width: 760px) {
  .nv-group-fields { grid-template-columns: minmax(0, 1fr); }
  /* Phones: site switches and the preview's menu bar are one row that scrolls sideways. */
  .nv-sites { flex-wrap: nowrap; overflow-x: auto; scrollbar-width: none; }
  .nv-sites::-webkit-scrollbar { display: none; }
  .nv-site, .nv-sites-label { flex: 0 0 auto; white-space: nowrap; }
  .nv-preview-row { flex-wrap: nowrap; overflow-x: auto; white-space: nowrap; }
  .nv-preview-pick select { min-width: 0; }
}
</style>
