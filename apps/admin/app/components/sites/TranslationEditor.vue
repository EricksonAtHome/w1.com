<script setup lang="ts">
import type { SiteTranslations } from '@arabicdiraco/sdk';

/**
 * Arabic texts of a site, page or item. It lists every text the English version has, with the English
 * shown above the Arabic field. Only texts are translated: blocks, links, images and settings always come
 * from the English version, and an empty Arabic field shows the English text on the website.
 */
const props = defineProps<{
  /** The English content being edited (form of the page, item or site settings). */
  source: object;
}>();
const translations = defineModel<SiteTranslations | undefined>({ required: true });

// Must match SiteTranslations.TextKeys / ListKeys in the Arabic Diraco API.
const textKeys = new Set([
  'name', 'tagline', 'address', 'footerText', 'legalNotice', 'defaultSeoTitle', 'defaultSeoDescription',
  'title', 'kicker', 'summary', 'body', 'backLabel', 'seoTitle', 'seoDescription',
  'heading', 'intro', 'text', 'label', 'value', 'emptyText', 'buttonLabel', 'linkLabel', 'filter'
]);
const listKeys = new Set(['navigation', 'footerLinks', 'socialLinks', 'sections', 'items', 'fields']);
const longKeys = new Set(['body', 'summary', 'footerText', 'legalNotice', 'intro', 'text', 'seoDescription', 'defaultSeoDescription']);

const names: Record<string, string> = {
  name: 'Name', tagline: 'Tagline', address: 'Address', footerText: 'Footer text', legalNotice: 'Legal notice',
  defaultSeoTitle: 'Default SEO title', defaultSeoDescription: 'Default SEO description',
  title: 'Title', kicker: 'Kicker', summary: 'Summary', body: 'Text', backLabel: '"Back to" link text',
  seoTitle: 'SEO title', seoDescription: 'SEO description', heading: 'Heading', intro: 'Intro sentence',
  text: 'Text', label: 'Label', value: 'Value', emptyText: 'Text when empty', buttonLabel: 'Button text',
  linkLabel: 'Link text', filter: 'Filter (the Arabic kicker of the items to show)',
  navigation: 'Main menu', footerLinks: 'Footer links', socialLinks: 'Social links', sections: 'Block',
  items: 'Item', fields: 'Field'
};

type Path = (string | number)[];
interface Row { path: Path; group: string; label: string; english: string; long: boolean }

function walk(node: Record<string, unknown>, path: Path, group: string, rows: Row[]) {
  for (const [key, value] of Object.entries(node)) {
    if (textKeys.has(key) && typeof value === 'string' && value.trim()) {
      rows.push({ path: [...path, key], group, label: names[key] ?? key, english: value, long: longKeys.has(key) || value.length > 90 });
    } else if (listKeys.has(key) && Array.isArray(value)) {
      value.forEach((item, i) => {
        if (!item || typeof item !== 'object') return;
        const type = (item as { type?: string }).type;
        const name = `${names[key] ?? key} ${i + 1}${type ? ` (${type})` : ''}`;
        walk(item as Record<string, unknown>, [...path, key, i], group ? `${group} › ${name}` : name, rows);
      });
    }
  }
}

const rows = computed(() => {
  const list: Row[] = [];
  walk(props.source as Record<string, unknown>, [], '', list);
  return list;
});

const groups = computed(() => {
  const map = new Map<string, Row[]>();
  for (const row of rows.value) map.set(row.group, [...(map.get(row.group) ?? []), row]);
  return [...map.entries()];
});

function read(path: Path): string {
  let node: unknown = translations.value?.ar;
  for (const step of path) {
    if (!node || typeof node !== 'object') return '';
    node = (node as Record<string | number, unknown>)[step];
  }
  return typeof node === 'string' ? node : '';
}

function write(path: Path, value: string) {
  const all = { ...(translations.value ?? {}) } as Record<string, unknown>;
  const ar = JSON.parse(JSON.stringify(all.ar ?? {})) as Record<string | number, unknown>;
  let node = ar;
  path.forEach((step, i) => {
    if (i === path.length - 1) {
      node[step] = value;
      return;
    }
    const nextIsIndex = typeof path[i + 1] === 'number';
    let next = node[step];
    if (!next || typeof next !== 'object') next = nextIsIndex ? [] : {};
    if (Array.isArray(next)) {
      // Lists follow the English order: fill the places before this one with empty objects.
      for (let k = 0; k <= (path[i + 1] as number); k++) if (!next[k] || typeof next[k] !== 'object') next[k] = {};
    }
    node[step] = next;
    node = next as Record<string | number, unknown>;
  });
  translations.value = { ...all, ar };
}

const filled = computed(() => rows.value.filter((r) => read(r.path).trim()).length);
</script>

<template>
  <div class="site-translation">
    <p class="site-card-desc">
      {{ filled }} of {{ rows.length }} texts translated. An empty field shows the English text on the Arabic website.
      Blocks, links and images come from the English version; after moving blocks, check that the Arabic still matches.
    </p>
    <p v-if="!rows.length" class="site-muted">Fill in the English texts first.</p>
    <component :is="group ? 'details' : 'div'" v-for="[group, list] in groups" :key="group" class="site-translation-group">
      <summary v-if="group">{{ group }}</summary>
      <div v-for="row in list" :key="row.path.join('.')" class="site-field">
        <label class="site-label" :for="`ar-${row.path.join('-')}`">{{ row.label }}</label>
        <span class="site-hint site-translation-en">{{ row.english }}</span>
        <textarea
          v-if="row.long"
          :id="`ar-${row.path.join('-')}`"
          class="form-input"
          dir="rtl"
          lang="ar"
          rows="3"
          :value="read(row.path)"
          @input="write(row.path, ($event.target as HTMLTextAreaElement).value)"
        ></textarea>
        <input
          v-else
          :id="`ar-${row.path.join('-')}`"
          class="form-input"
          dir="rtl"
          lang="ar"
          :value="read(row.path)"
          @input="write(row.path, ($event.target as HTMLInputElement).value)"
        />
      </div>
    </component>
  </div>
</template>

<style scoped>
.site-translation-group {
  border-top: 1px solid var(--color-border, #e5e7eb);
  padding: 0.5rem 0;
}

.site-translation-group > summary {
  cursor: pointer;
  font-weight: 600;
  padding: 0.25rem 0;
}

.site-translation-en {
  display: block;
  white-space: pre-line;
  margin-bottom: 0.25rem;
}

.site-translation .form-input[lang='ar'] {
  font-family: 'IBM Plex Sans Arabic', system-ui, sans-serif;
}
</style>
