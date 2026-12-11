<script setup lang="ts">
import { ArrowDown, ArrowUp, ChevronDown, ChevronRight, Pencil, Plus, Trash2 } from 'lucide-vue-next';
import type { CmsField } from '@arabicdiraco/sdk';

/** The fields of a collection (or of a group/list inside it), in order, with add, edit, move and remove. */
defineOptions({ name: 'CmsFieldList' });

const props = defineProps<{
  topLevel?: boolean;
  readonly?: boolean;
  collections: { slug: string; pluralName: string }[];
  /** error key prefix of this list, e.g. "fields" or "fields.3.fields" */
  path: string;
  errors?: Record<string, string>;
}>();
const fields = defineModel<CmsField[]>({ required: true });

const editing = ref<CmsField | null>(null);
const editingIndex = ref(-1);
const open = ref(false);
const expanded = ref<Record<string, boolean>>({});

function add() {
  editing.value = { name: '', label: '', type: 'text' };
  editingIndex.value = -1;
  open.value = true;
}
function edit(i: number) {
  editing.value = fields.value[i]!;
  editingIndex.value = i;
  open.value = true;
}
function saveField(f: CmsField) {
  if (editingIndex.value < 0) fields.value = [...fields.value, f];
  else Object.assign(fields.value[editingIndex.value]!, f); // keep the object: the page remembers original names by it
  open.value = false;
}
function move(i: number, delta: number) {
  const list = [...fields.value];
  const [item] = list.splice(i, 1);
  list.splice(i + delta, 0, item!);
  fields.value = list;
}
function remove(i: number) {
  fields.value = fields.value.filter((_, j) => j !== i);
}
const errorsFor = (i: number) =>
  Object.entries(props.errors ?? {})
    .filter(([k]) => k === `${props.path}.${i}` || (k.startsWith(`${props.path}.${i}.`) && !k.startsWith(`${props.path}.${i}.fields.`)))
    .map(([, v]) => v);
const subFields = (f: CmsField) => {
  f.fields ??= [];
  return f;
};
</script>

<template>
  <div class="cms-rows">
    <div v-for="(f, i) in fields" :key="i" class="cms-row">
      <div class="cms-row-head">
        <button v-if="['group', 'array'].includes(f.type)" type="button" class="cms-icon-btn" :aria-label="expanded[i] ? 'Hide sub-fields' : 'Show sub-fields'" @click="expanded[i] = !expanded[i]">
          <component :is="expanded[i] ? ChevronDown : ChevronRight" :size="15" />
        </button>
        <span class="cms-row-title">
          {{ f.label || f.name }}
          <code class="cms-muted cms-mono" style="margin-left: 0.375rem">{{ f.name }}</code>
        </span>
        <span class="cms-chips" style="flex: 0 0 auto">
          <span class="cms-badge">{{ cmsTypeLabel(f.type) }}{{ f.hasMany ? ' · several' : '' }}{{ f.type === 'relationship' && f.relationTo ? ` → ${f.relationTo}` : '' }}</span>
          <span v-if="f.required" class="cms-badge">required</span>
          <span v-if="f.unique" class="cms-badge">unique</span>
          <span v-if="f.private" class="cms-badge">private</span>
        </span>
        <template v-if="!readonly">
          <button type="button" class="cms-icon-btn" :aria-label="`Edit ${f.label || f.name}`" @click="edit(i)"><Pencil :size="15" /></button>
          <button type="button" class="cms-icon-btn" :disabled="i === 0" aria-label="Move up" @click="move(i, -1)"><ArrowUp :size="15" /></button>
          <button type="button" class="cms-icon-btn" :disabled="i === fields.length - 1" aria-label="Move down" @click="move(i, 1)"><ArrowDown :size="15" /></button>
          <button type="button" class="cms-icon-btn" :aria-label="`Remove ${f.label || f.name}`" @click="remove(i)"><Trash2 :size="15" /></button>
        </template>
      </div>
      <div v-if="errorsFor(i).length" class="cms-row-body">
        <p v-for="(e, k) in errorsFor(i)" :key="k" class="cms-field-error">{{ e }}</p>
      </div>
      <div v-if="['group', 'array'].includes(f.type) && expanded[i]" class="cms-row-body">
        <CmsFieldList
          v-model="subFields(f).fields!"
          :collections="collections"
          :readonly="readonly"
          :path="`${path}.${i}.fields`"
          :errors="errors"
        />
      </div>
    </div>
    <p v-if="!fields.length" class="cms-muted">No fields yet.</p>
    <div v-if="!readonly"><button type="button" class="btn btn-secondary btn-sm" @click="add"><Plus :size="15" /> Add field</button></div>

    <CmsFieldEditor
      :open="open"
      :field="editing"
      :is-new="editingIndex < 0"
      :siblings="fields"
      :top-level="!!topLevel"
      :collections="collections"
      @save="saveField"
      @close="open = false"
    />
  </div>
</template>
