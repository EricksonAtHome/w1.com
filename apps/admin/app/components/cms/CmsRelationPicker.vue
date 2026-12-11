<script setup lang="ts">
import { X } from 'lucide-vue-next';
import type { CmsRelation } from '@arabicdiraco/sdk';

/** Picks one or more records of another collection. Titles come from the server; only ids are stored. */
const props = defineProps<{
  relationTo: string;
  hasMany?: boolean;
  disabled?: boolean;
  inputId?: string;
  /** titles of records already known (from the record's relations) */
  known?: Record<string, CmsRelation> | null;
}>();
const model = defineModel<string | string[] | null | undefined>({ required: true });

const client = useArabicDiracoClient();
const q = ref('');
const open = ref(false);
const results = ref<CmsRelation[]>([]);
const titles = reactive<Record<string, string>>({});
const failed = ref('');

const selected = computed<string[]>(() =>
  props.hasMany ? (Array.isArray(model.value) ? model.value : []) : model.value ? [String(model.value)] : [],
);
const titleOf = (id: string) => titles[id] ?? props.known?.[id]?.title ?? `${id.slice(0, 8)}…`;

let timer: ReturnType<typeof setTimeout> | undefined;
async function search() {
  failed.value = '';
  try {
    const list = await client.cms.records(props.relationTo, { q: q.value || undefined, pageSize: 8, sort: 'title' });
    results.value = list.items.map((r) => ({ id: r.id, collection: r.collection, title: r.title, slug: r.slug, status: r.status }));
    for (const r of results.value) titles[r.id] = r.title;
  } catch (err) {
    results.value = [];
    failed.value = errorMessage(err);
  }
}
watch(q, () => {
  clearTimeout(timer);
  timer = setTimeout(search, 250);
});

function choose(r: CmsRelation) {
  titles[r.id] = r.title;
  if (props.hasMany) {
    if (!selected.value.includes(r.id)) model.value = [...selected.value, r.id];
  } else {
    model.value = r.id;
    open.value = false;
  }
  q.value = '';
}
function remove(id: string) {
  model.value = props.hasMany ? selected.value.filter((s) => s !== id) : null;
}
function focus() {
  open.value = true;
  if (!results.value.length) search();
}
function blur() {
  setTimeout(() => (open.value = false), 150);
}
</script>

<template>
  <div class="rel">
    <div v-if="selected.length" class="cms-chips">
      <span v-for="id in selected" :key="id" class="cms-chip on">
        {{ titleOf(id) }}
        <button v-if="!disabled" type="button" class="rel-x" :aria-label="`Remove ${titleOf(id)}`" @click="remove(id)"><X :size="12" /></button>
      </span>
    </div>
    <div v-if="!disabled && (hasMany || !selected.length)" class="rel-search">
      <input
        :id="inputId"
        v-model="q"
        type="search"
        class="form-input"
        :placeholder="`Search ${relationTo}…`"
        autocomplete="off"
        role="combobox"
        :aria-expanded="open"
        @focus="focus"
        @blur="blur"
      />
      <ul v-if="open" class="rel-menu" role="listbox">
        <li v-if="failed" class="rel-empty">{{ failed }}</li>
        <li v-else-if="!results.length" class="rel-empty">No records found</li>
        <li v-for="r in results" :key="r.id" role="option" :aria-selected="selected.includes(r.id)">
          <button type="button" :disabled="selected.includes(r.id)" @mousedown.prevent="choose(r)">
            <span>{{ r.title }}</span>
            <span class="cms-muted">{{ cmsStatusLabel[r.status] ?? r.status }}</span>
          </button>
        </li>
      </ul>
    </div>
  </div>
</template>

<style scoped>
.rel { display: flex; flex-direction: column; gap: 0.5rem; }
.rel-search { position: relative; }
.rel-x { display: inline-grid; place-items: center; color: inherit; opacity: 0.8; }
.rel-x:hover { opacity: 1; }
.rel-menu { position: absolute; z-index: 30; top: calc(100% + 4px); left: 0; right: 0; max-height: 16rem; overflow-y: auto; background: var(--popover); border: 1px solid var(--border); border-radius: var(--radius-md); box-shadow: var(--shadow-sm); padding: 0.25rem; list-style: none; }
.rel-menu button { width: 100%; display: flex; justify-content: space-between; gap: 0.75rem; padding: 0.5rem 0.625rem; border-radius: var(--radius-sm); font-size: 0.875rem; text-align: left; }
.rel-menu button:hover:not(:disabled) { background: var(--accent); }
.rel-menu button:disabled { opacity: 0.5; }
.rel-empty { padding: 0.5rem 0.625rem; font-size: 0.8125rem; color: var(--muted-foreground); }
</style>
