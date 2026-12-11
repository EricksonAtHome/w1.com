<script setup lang="ts">
import { Search, CornerDownLeft, Newspaper, Mic, Music, Radio, BookOpen, BadgeCheck, FileText } from 'lucide-vue-next';
import type { Component } from 'vue';
import type { CmsSearchHit } from '@arabicdiraco/sdk';

/**
 * Search popup (Ctrl+K / ⌘K): jump to any admin page or quick action, and
 * search published content through the API.
 */
const { paletteOpen } = useAdminUi();
const { allItems, quickActions } = useAdminNav();
const client = useArabicDiracoClient();

const query = ref('');
const active = ref(0);
const input = ref<HTMLInputElement | null>(null);
const contentResults = ref<{ type: string; id: string; title: string; description?: string }[]>([]);
const recordResults = ref<CmsSearchHit[]>([]);
const { registry } = useCmsRegistry();
const searching = ref(false);

interface Row {
  key: string;
  section: string;
  label: string;
  hint?: string;
  icon: Component;
  to: string;
}

const contentTypes: Record<string, { label: string; icon: Component; to: string }> = {
  article: { label: 'Article', icon: Newspaper, to: '/news' },
  podcast: { label: 'Podcast', icon: Mic, to: '/podcasts' },
  audiotrack: { label: 'Audio track', icon: Music, to: '/audio' },
  radiostation: { label: 'Radio station', icon: Radio, to: '/radio' },
  book: { label: 'Book', icon: BookOpen, to: '/books' },
  creator: { label: 'Creator', icon: BadgeCheck, to: '/creators' },
};

const norm = (s: string) => s.toLowerCase().normalize('NFKD');

const rows = computed<Row[]>(() => {
  const q = norm(query.value.trim());
  const match = (...parts: (string | undefined)[]) => !q || q.split(/\s+/).every((w) => parts.some((p) => p && norm(p).includes(w)));

  const actions = quickActions.value
    .filter((a) => match(a.label, a.hint))
    .map((a) => ({ key: 'a' + a.to, section: 'Quick actions', label: a.label, hint: a.hint, icon: a.icon, to: a.to }));

  const pages = allItems.value
    .filter((i) => match(i.label, i.group, i.keywords))
    .map((i) => ({ key: 'p' + i.path, section: 'Pages', label: i.label, hint: i.group, icon: i.icon, to: i.path }));

  const content = contentResults.value.map((r) => {
    const t = contentTypes[r.type] ?? { label: r.type, icon: FileText, to: '/' };
    return {
      key: 'c' + r.type + r.id,
      section: 'Content',
      label: r.title,
      hint: t.label,
      icon: t.icon,
      to: `${t.to}?q=${encodeURIComponent(r.title)}`,
    };
  });

  const records = recordResults.value.map((r) => ({
    key: 'r' + r.collection + r.id,
    section: 'Records',
    label: r.title,
    hint: `${r.collectionName} · ${cmsStatusLabel[r.status] ?? r.status}`,
    icon: cmsIcon(registry.value?.collections.find((c) => c.slug === r.collection)?.icon),
    to: `/data/${r.collection}/${r.id}`,
  }));

  return [...actions, ...pages.slice(0, q ? 8 : 30), ...records, ...content];
});

const sections = computed(() => {
  const out: { name: string; rows: (Row & { index: number })[] }[] = [];
  rows.value.forEach((row, index) => {
    let s = out.find((x) => x.name === row.section);
    if (!s) out.push((s = { name: row.section, rows: [] }));
    s.rows.push({ ...row, index });
  });
  return out;
});

// content search through the API, a moment after typing stops
let timer: ReturnType<typeof setTimeout> | undefined;
let seq = 0;
watch(query, (q) => {
  active.value = 0;
  clearTimeout(timer);
  const term = q.trim();
  if (term.length < 2) {
    contentResults.value = [];
    recordResults.value = [];
    searching.value = false;
    return;
  }
  searching.value = true;
  timer = setTimeout(async () => {
    const mine = ++seq;
    try {
      // published content and the records of the user's collections, side by side; either may fail alone
      const [res, records] = await Promise.allSettled([
        client.search(term) as Promise<any>,
        registry.value?.collections.length ? client.cms.search(term, 3) : Promise.resolve([] as CmsSearchHit[]),
      ]);
      if (mine !== seq) return;
      contentResults.value = res.status === 'fulfilled' ? (res.value?.results ?? []).slice(0, 8) : [];
      recordResults.value = records.status === 'fulfilled' ? records.value.slice(0, 10) : [];
    } finally {
      if (mine === seq) searching.value = false;
    }
  }, 250);
});

const close = () => {
  paletteOpen.value = false;
};

const go = (row?: Row) => {
  if (!row) return;
  close();
  navigateTo(row.to);
};

const scrollActive = () =>
  nextTick(() => document.querySelector('.cp-row.is-active')?.scrollIntoView({ block: 'nearest' }));

const onKey = (e: KeyboardEvent) => {
  if (e.key === 'ArrowDown') {
    e.preventDefault();
    active.value = Math.min(rows.value.length - 1, active.value + 1);
    scrollActive();
  } else if (e.key === 'ArrowUp') {
    e.preventDefault();
    active.value = Math.max(0, active.value - 1);
    scrollActive();
  } else if (e.key === 'Enter') {
    e.preventDefault();
    go(rows.value[active.value]);
  }
};

watch(paletteOpen, (open) => {
  if (open) {
    query.value = '';
    contentResults.value = [];
    recordResults.value = [];
    active.value = 0;
  }
});
</script>

<template>
  <AppModal :open="paletteOpen" title="Search" size="md" @close="close">
    <div class="cp">
      <label class="cp-input">
        <Search :size="16" aria-hidden="true" />
        <input
          ref="input"
          v-model="query"
          autofocus
          type="search"
          placeholder="Search pages, actions, records and content…"
          aria-label="Search"
          aria-controls="cp-list"
          :aria-activedescendant="rows[active] ? 'cp-' + rows[active].key : undefined"
          @keydown="onKey"
        />
        <span v-if="searching" class="cp-spinner" aria-hidden="true"></span>
      </label>

      <div id="cp-list" class="cp-list" role="listbox">
        <div v-for="section in sections" :key="section.name" class="cp-section">
          <div class="cp-section-title">{{ section.name }}</div>
          <button
            v-for="row in section.rows"
            :id="'cp-' + row.key"
            :key="row.key"
            type="button"
            role="option"
            :aria-selected="row.index === active"
            :class="['cp-row', { 'is-active': row.index === active }]"
            @mousemove="active = row.index"
            @click="go(row)"
          >
            <component :is="row.icon" :size="16" class="cp-icon" aria-hidden="true" />
            <span class="cp-label">{{ row.label }}</span>
            <span v-if="row.hint" class="cp-hint">{{ row.hint }}</span>
            <CornerDownLeft v-if="row.index === active" :size="14" class="cp-enter" aria-hidden="true" />
          </button>
        </div>
        <p v-if="!rows.length && !searching" class="cp-empty">Nothing found for “{{ query }}”.</p>
      </div>

      <div class="cp-foot">
        <span><kbd>↑</kbd><kbd>↓</kbd> move</span>
        <span><kbd>Enter</kbd> open</span>
        <span><kbd>Esc</kbd> close</span>
      </div>
    </div>
  </AppModal>
</template>

<style scoped>
.cp { display: flex; flex-direction: column; gap: 0.75rem; }
.cp-input {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  height: 2.5rem;
  padding: 0 0.75rem;
  border: 1px solid var(--input);
  border-radius: var(--radius-md);
  color: var(--muted-foreground);
}
.cp-input:focus-within { border-color: var(--ring); box-shadow: 0 0 0 3px var(--accent-focus); }
.cp-input input { flex: 1; min-width: 0; height: 100%; border: 0; outline: none; background: transparent; color: var(--foreground); font-size: 0.9375rem; }
.cp-input input::-webkit-search-cancel-button { display: none; }
.cp-spinner {
  width: 14px; height: 14px; border-radius: 50%;
  border: 2px solid var(--border); border-top-color: var(--foreground);
  animation: cp-spin 0.7s linear infinite;
}
@keyframes cp-spin { to { transform: rotate(360deg); } }

.cp-list { max-height: 50vh; overflow-y: auto; margin: 0 -0.5rem; }
.cp-section + .cp-section { margin-top: 0.5rem; }
.cp-section-title {
  padding: 0.25rem 0.75rem;
  font-size: 0.6875rem; font-weight: 600; letter-spacing: 0.06em; text-transform: uppercase;
  color: var(--muted-foreground);
}
.cp-row {
  display: flex; align-items: center; gap: 0.625rem;
  width: 100%; padding: 0.5rem 0.75rem;
  border-radius: var(--radius-md);
  text-align: left; font-size: 0.875rem; color: var(--foreground);
}
.cp-row.is-active { background: var(--accent); }
.cp-icon { flex-shrink: 0; color: var(--muted-foreground); }
.cp-label { flex: 1; min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.cp-hint { flex-shrink: 0; font-size: 0.75rem; color: var(--muted-foreground); }
.cp-enter { flex-shrink: 0; color: var(--muted-foreground); }
.cp-empty { padding: 1.5rem 0.75rem; text-align: center; color: var(--muted-foreground); }

.cp-foot { display: flex; gap: 1rem; font-size: 0.75rem; color: var(--muted-foreground); }
kbd {
  display: inline-block; min-width: 1.25rem; padding: 0 0.3rem; margin-right: 0.2rem;
  border: 1px solid var(--border); border-radius: var(--radius-sm);
  background: var(--muted); font-family: inherit; font-size: 0.6875rem; text-align: center;
}
@media (max-width: 640px) { .cp-foot { display: none; } }
</style>
