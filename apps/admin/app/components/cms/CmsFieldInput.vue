<script setup lang="ts">
import { ArrowDown, ArrowUp, Plus, Trash2 } from 'lucide-vue-next';
import type { CmsField, CmsRelation } from '@arabicdiraco/sdk';

/**
 * Editor for one field of a collection, made from its definition. Groups and lists render their own fields
 * with this component. The server validates everything again; this only helps people get it right.
 */
defineOptions({ name: 'CmsFieldInput' });

const props = defineProps<{
  field: CmsField;
  /** error key of this value, e.g. "contact.email" or "benefits.0.title" */
  path: string;
  errors?: Record<string, string>;
  disabled?: boolean;
  relations?: Record<string, CmsRelation> | null;
}>();
const model = defineModel<any>({ required: true });

const id = computed(() => `f-${props.path.replace(/[^a-zA-Z0-9]/g, '-')}`);
const label = computed(() => props.field.label || props.field.name);
const ownError = computed(() => props.errors?.[props.path]);
/** errors of list items such as "tags.0" belong to the whole field */
const itemError = computed(() =>
  !ownError.value && ['select', 'relationship', 'image'].includes(props.field.type)
    ? Object.entries(props.errors ?? {}).find(([k]) => k.startsWith(`${props.path}.`))?.[1]
    : undefined,
);
const error = computed(() => ownError.value ?? itemError.value);

// ---- numbers, dates and JSON keep a text copy while typing ----
const numberText = computed({
  get: () => (model.value === null || model.value === undefined ? '' : String(model.value)),
  // Vue hands number inputs over as numbers, or as text when the browser can't read them
  set: (v: string | number | null) => {
    const text = v === null || v === undefined ? '' : String(v).trim();
    if (text === '') model.value = null;
    else {
      const n = Number(text);
      model.value = Number.isFinite(n) ? n : text;
    }
  },
});

const toLocal = (iso?: string | null) => {
  if (!iso) return '';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '';
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
};
const datetimeText = computed({
  get: () => toLocal(model.value),
  set: (v: string) => {
    model.value = v ? new Date(v).toISOString().replace(/\.\d{3}Z$/, 'Z') : null;
  },
});

const jsonText = ref(model.value === null || model.value === undefined ? '' : JSON.stringify(model.value, null, 2));
const jsonError = ref('');
function commitJson() {
  if (!jsonText.value.trim()) {
    model.value = null;
    jsonError.value = '';
    return;
  }
  try {
    model.value = JSON.parse(jsonText.value);
    jsonError.value = '';
  } catch {
    jsonError.value = 'This is not valid JSON.';
  }
}

// ---- choices ----
const many = computed<string[]>(() => (Array.isArray(model.value) ? model.value : []));
function toggleOption(value: string) {
  model.value = many.value.includes(value) ? many.value.filter((v) => v !== value) : [...many.value, value];
}

// ---- groups and lists ----
const group = computed<Record<string, any>>(() => {
  if (!model.value || typeof model.value !== 'object' || Array.isArray(model.value)) model.value = {};
  return model.value;
});
const rows = computed<Record<string, any>[]>(() => (Array.isArray(model.value) ? model.value : []));
const canAddRow = computed(() => !props.disabled && (props.field.maxRows == null || rows.value.length < props.field.maxRows));

function addRow() {
  const row: Record<string, any> = {};
  for (const f of props.field.fields ?? []) row[f.name] = cmsEmptyValue(f);
  model.value = [...rows.value, row];
}
function moveRow(i: number, delta: number) {
  const list = [...rows.value];
  const [item] = list.splice(i, 1);
  list.splice(i + delta, 0, item!);
  model.value = list;
}
function removeRow(i: number) {
  model.value = rows.value.filter((_, idx) => idx !== i);
}
const rowTitle = (row: Record<string, any>, i: number) => {
  const first = (props.field.fields ?? []).find((f) => ['text', 'email', 'url', 'slug', 'select', 'number'].includes(f.type));
  const value = first ? row?.[first.name] : null;
  return value !== null && value !== undefined && value !== '' ? String(value) : `Row ${i + 1}`;
};

// ---- images that hold several pictures ----
const images = computed<string[]>(() => (Array.isArray(model.value) ? model.value : []));
function setImage(i: number, url: string | null | undefined) {
  const list = [...images.value];
  if (url) list[i] = url;
  else list.splice(i, 1);
  model.value = list;
}
</script>

<template>
  <!-- group: its fields in a box -->
  <fieldset v-if="field.type === 'group'" class="cms-field">
    <legend class="cms-label">{{ label }}</legend>
    <span v-if="field.description" class="cms-hint">{{ field.description }}</span>
    <div class="cms-group">
      <div class="cms-form">
        <template v-for="sub in field.fields ?? []" :key="sub.name">
          <CmsFieldInput
            v-if="cmsFieldVisible(sub, group)"
            v-model="group[sub.name]"
            :class="`w-${sub.width || 'full'}`"
            :field="sub"
            :path="`${path}.${sub.name}`"
            :errors="errors"
            :disabled="disabled || field.readOnly"
            :relations="relations"
          />
        </template>
      </div>
    </div>
    <span v-if="error" class="cms-field-error">{{ error }}</span>
  </fieldset>

  <!-- list: repeating rows -->
  <div v-else-if="field.type === 'array'" class="cms-field">
    <span class="cms-label">{{ label }}<span v-if="field.required || field.minRows" class="req">*</span></span>
    <span v-if="field.description" class="cms-hint">{{ field.description }}</span>
    <div class="cms-rows">
      <div v-for="(row, i) in rows" :key="row.id ?? i" class="cms-row">
        <div class="cms-row-head">
          <span>{{ rowTitle(row, i) }}</span>
          <template v-if="!disabled && !field.readOnly">
            <button type="button" class="cms-icon-btn" :disabled="i === 0" aria-label="Move up" @click="moveRow(i, -1)"><ArrowUp :size="15" /></button>
            <button type="button" class="cms-icon-btn" :disabled="i === rows.length - 1" aria-label="Move down" @click="moveRow(i, 1)"><ArrowDown :size="15" /></button>
            <button type="button" class="cms-icon-btn" aria-label="Remove row" @click="removeRow(i)"><Trash2 :size="15" /></button>
          </template>
        </div>
        <div class="cms-row-body cms-form">
          <template v-for="sub in field.fields ?? []" :key="sub.name">
            <CmsFieldInput
              v-if="cmsFieldVisible(sub, row)"
              v-model="row[sub.name]"
              :class="`w-${sub.width || 'full'}`"
              :field="sub"
              :path="`${path}.${i}.${sub.name}`"
              :errors="errors"
              :disabled="disabled || field.readOnly"
              :relations="relations"
            />
          </template>
        </div>
      </div>
      <p v-if="!rows.length" class="cms-muted">No rows yet.</p>
    </div>
    <div>
      <button v-if="canAddRow && !field.readOnly" type="button" class="btn btn-secondary btn-sm" @click="addRow"><Plus :size="15" /> Add row</button>
    </div>
    <span v-if="error" class="cms-field-error">{{ error }}</span>
  </div>

  <!-- image -->
  <div v-else-if="field.type === 'image'" class="cms-field" :class="{ 'has-error': error }">
    <template v-if="field.hasMany">
      <span class="cms-label">{{ label }}<span v-if="field.required" class="req">*</span></span>
      <SitesImageField
        v-for="(img, i) in [...images, null]"
        :id="`${id}-${i}`"
        :key="i"
        :model-value="img"
        :label="i < images.length ? `Image ${i + 1}` : 'Add an image'"
        site-key="diraco"
        @update:model-value="setImage(i, $event)"
      />
    </template>
    <SitesImageField v-else :id="id" v-model="model" :label="label + (field.required ? ' *' : '')" :hint="field.description ?? undefined" site-key="diraco" />
    <span v-if="error" class="cms-field-error">{{ error }}</span>
  </div>

  <!-- yes / no -->
  <div v-else-if="field.type === 'boolean'" class="cms-field" :class="{ 'has-error': error }">
    <label class="cms-check-row" :for="id">
      <span class="cms-switch">
        <input :id="id" v-model="model" type="checkbox" :disabled="disabled || field.readOnly" />
        <span />
      </span>
      {{ label }}
    </label>
    <span v-if="field.description" class="cms-hint">{{ field.description }}</span>
    <span v-if="error" class="cms-field-error">{{ error }}</span>
  </div>

  <!-- everything else: label, input, hint, error -->
  <div v-else class="cms-field" :class="{ 'has-error': error || jsonError }">
    <label class="cms-label" :for="id">{{ label }}<span v-if="field.required" class="req">*</span></label>

    <textarea
      v-if="field.type === 'textarea'"
      :id="id"
      v-model="model"
      class="form-input"
      rows="5"
      :placeholder="field.placeholder ?? ''"
      :disabled="disabled || field.readOnly"
      :maxlength="field.maxLength ?? undefined"
    />

    <input
      v-else-if="field.type === 'number'"
      :id="id"
      v-model="numberText"
      class="form-input"
      type="number"
      inputmode="decimal"
      :step="field.integer ? 1 : 'any'"
      :min="field.min ?? undefined"
      :max="field.max ?? undefined"
      :placeholder="field.placeholder ?? ''"
      :disabled="disabled || field.readOnly"
    />

    <input v-else-if="field.type === 'date'" :id="id" v-model="model" class="form-input" type="date" :disabled="disabled || field.readOnly" />

    <input v-else-if="field.type === 'datetime'" :id="id" v-model="datetimeText" class="form-input" type="datetime-local" :disabled="disabled || field.readOnly" />

    <div v-else-if="field.type === 'color'" class="cms-color">
      <input :id="`${id}-picker`" type="color" :value="model || '#000000'" :disabled="disabled || field.readOnly" :aria-label="`${label} picker`" @input="model = ($event.target as HTMLInputElement).value" />
      <input :id="id" v-model="model" class="form-input" type="text" placeholder="#rrggbb" :disabled="disabled || field.readOnly" />
    </div>

    <template v-else-if="field.type === 'select'">
      <div v-if="field.hasMany" class="cms-chips" role="group" :aria-label="label">
        <label v-for="o in field.options ?? []" :key="o.value" class="cms-chip" :class="{ on: many.includes(o.value) }">
          <input type="checkbox" :checked="many.includes(o.value)" :disabled="disabled || field.readOnly" @change="toggleOption(o.value)" />
          {{ o.label || o.value }}
        </label>
      </div>
      <select v-else :id="id" v-model="model" class="form-input cms-select" :disabled="disabled || field.readOnly">
        <option :value="null">—</option>
        <option v-for="o in field.options ?? []" :key="o.value" :value="o.value">{{ o.label || o.value }}</option>
      </select>
    </template>

    <CmsRelationPicker
      v-else-if="field.type === 'relationship'"
      v-model="model"
      :input-id="id"
      :relation-to="field.relationTo ?? ''"
      :has-many="field.hasMany"
      :known="relations"
      :disabled="disabled || field.readOnly"
    />

    <textarea
      v-else-if="field.type === 'json'"
      :id="id"
      v-model="jsonText"
      class="form-input cms-mono"
      rows="6"
      spellcheck="false"
      :disabled="disabled || field.readOnly"
      @blur="commitJson"
    />

    <input
      v-else
      :id="id"
      v-model="model"
      class="form-input"
      :type="field.type === 'email' ? 'email' : field.type === 'url' ? 'url' : 'text'"
      :placeholder="field.placeholder ?? (field.type === 'slug' && field.from ? `Made from ${field.from} when empty` : '')"
      :disabled="disabled || field.readOnly"
      :maxlength="field.maxLength ?? undefined"
    />

    <span v-if="field.description" class="cms-hint">{{ field.description }}</span>
    <span v-if="jsonError" class="cms-field-error">{{ jsonError }}</span>
    <span v-else-if="error" class="cms-field-error">{{ error }}</span>
  </div>
</template>
