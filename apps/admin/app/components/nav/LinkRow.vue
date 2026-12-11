<script setup lang="ts">
/**
 * One link of the shared menu bar or footer: label and address on one line, the sites it shows on as switches under
 * them, and the Arabic label and "local" choice folded away. Edits the link in place.
 */
import { ArrowDown, ArrowUp, Trash2 } from 'lucide-vue-next';
import type { NavigationLink, NavigationSite } from '@arabicdiraco/sdk';

const props = defineProps<{
  link: NavigationLink;
  index: number;
  count: number;
  sites: NavigationSite[];
  viewOnly: boolean;
  /** Field path of this link in the document, such as header[2], for server errors. */
  path: string;
  errors: Record<string, string>;
}>();
const emit = defineEmits<{ move: [by: number]; remove: [] }>();

const l = props.link;
const err = (field: string) => props.errors[`${props.path}.${field}`];
const isPath = computed(() => l.href.trim().startsWith('/') && !l.href.trim().startsWith('//'));
const shown = (site: string) => !l.hiddenOn.includes(site);
function toggle(site: string) {
  const i = l.hiddenOn.indexOf(site);
  if (i >= 0) l.hiddenOn.splice(i, 1);
  else l.hiddenOn.push(site);
}
function setArabic(value: string) {
  const map = { ...(l.labels ?? {}) };
  if (value.trim()) map.ar = value;
  else delete map.ar;
  l.labels = map;
}
const siteTitle = (s: NavigationSite) => [s.host, s.status && s.status !== 'active' ? s.status : null].filter(Boolean).join(' · ');
const name = computed(() => l.label.trim() || 'link');
const extras = computed(() => [l.labels?.ar ? 'Arabic label' : null, l.local ? 'page of the visitor’s site' : null].filter(Boolean).join(', '));
</script>

<template>
  <div class="nl-row">
    <div class="nl-main">
      <div class="cms-field" :class="{ 'has-error': err('label') }">
        <label class="cms-label" :for="`nl-label-${l.id}`">Label</label>
        <input :id="`nl-label-${l.id}`" v-model="l.label" class="form-input" maxlength="60" :disabled="viewOnly" />
        <span v-if="err('label')" class="cms-field-error">{{ err('label') }}</span>
      </div>
      <div class="cms-field" :class="{ 'has-error': err('href') }">
        <label class="cms-label" :for="`nl-href-${l.id}`">Address</label>
        <input :id="`nl-href-${l.id}`" v-model="l.href" class="form-input cms-mono" maxlength="500" placeholder="/news or https://…" :disabled="viewOnly" autocomplete="off" />
        <span v-if="err('href')" class="cms-field-error">{{ err('href') }}</span>
      </div>
      <div v-if="!viewOnly" class="nl-actions">
        <button type="button" class="cms-icon-btn" :disabled="index === 0" :aria-label="`Move ${name} up`" @click="emit('move', -1)"><ArrowUp :size="15" /></button>
        <button type="button" class="cms-icon-btn" :disabled="index === count - 1" :aria-label="`Move ${name} down`" @click="emit('move', 1)"><ArrowDown :size="15" /></button>
        <button type="button" class="cms-icon-btn" :aria-label="`Remove ${name}`" @click="emit('remove')"><Trash2 :size="15" /></button>
      </div>
    </div>
    <div class="nl-sites" role="group" :aria-label="`Sites that show ${name}`">
      <span class="nl-sites-label">Shown on</span>
      <label v-for="s in sites" :key="s.key" class="nl-site" :class="{ on: shown(s.key) }" :title="siteTitle(s)">
        <input type="checkbox" :checked="shown(s.key)" :disabled="viewOnly" @change="toggle(s.key)" />
        {{ s.name }}
      </label>
    </div>
    <details class="nl-more">
      <summary>More<template v-if="extras">: {{ extras }}</template></summary>
      <div class="nl-more-body">
        <div class="cms-field nl-ar">
          <label class="cms-label" :for="`nl-ar-${l.id}`">Arabic label <span class="cms-hint">(optional)</span></label>
          <input :id="`nl-ar-${l.id}`" :value="l.labels?.ar ?? ''" class="form-input" dir="rtl" lang="ar" maxlength="60" :disabled="viewOnly" @input="setArabic(($event.target as HTMLInputElement).value)" />
        </div>
        <label v-if="isPath" class="cms-check-row">
          <input v-model="l.local" type="checkbox" :disabled="viewOnly" /> A page of the site the visitor is on, not of the main website
        </label>
      </div>
    </details>
  </div>
</template>

<style scoped>
.nl-row { padding: 0.75rem 0; border-top: 1px solid var(--border); display: flex; flex-direction: column; gap: 0.5rem; }
.nl-row:first-child { border-top: 0; padding-top: 0.25rem; }
.nl-main { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1.4fr) auto; gap: 0.75rem; align-items: end; }
.nl-actions { display: flex; gap: 0.125rem; padding-bottom: 0.25rem; }
.nl-sites { display: flex; flex-wrap: wrap; align-items: center; gap: 0.375rem; }
.nl-sites-label { font-size: 0.75rem; color: var(--muted-foreground); margin-right: 0.25rem; }
.nl-site { display: inline-flex; align-items: center; gap: 0.375rem; padding: 0.1875rem 0.625rem; border: 1px solid var(--border); border-radius: 999px; font-size: 0.75rem; cursor: pointer; user-select: none; color: var(--muted-foreground); text-decoration: line-through; background: var(--background); }
.nl-site.on { background: var(--primary); color: var(--primary-foreground); border-color: var(--primary); text-decoration: none; }
.nl-site input { position: absolute; opacity: 0; width: 0; height: 0; }
.nl-site:has(input:focus-visible) { box-shadow: 0 0 0 3px var(--accent-focus); }
.nl-site:has(input:disabled) { cursor: default; }
.nl-more { font-size: 0.8125rem; }
.nl-more summary { cursor: pointer; color: var(--muted-foreground); width: fit-content; }
.nl-more-body { display: flex; flex-direction: column; gap: 0.75rem; padding-top: 0.625rem; }
.nl-ar { max-width: 20rem; }
@media (max-width: 760px) {
  .nl-main { grid-template-columns: minmax(0, 1fr); }
  .nl-actions { justify-content: flex-end; order: -1; padding: 0; }
  /* Phones: the site switches are one row that scrolls sideways. */
  .nl-sites { flex-wrap: nowrap; overflow-x: auto; scrollbar-width: none; }
  .nl-sites::-webkit-scrollbar { display: none; }
  .nl-site, .nl-sites-label { flex: 0 0 auto; white-space: nowrap; }
}
</style>
