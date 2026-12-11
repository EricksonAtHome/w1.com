<script setup lang="ts">
import { Plus, X } from 'lucide-vue-next';
import type { CmsField } from '@arabicdiraco/sdk';

/** Popup that defines one field: its type, label and rules. Sub-fields of groups and lists are edited in the list. */
const props = defineProps<{
  open: boolean;
  /** the field to edit; a copy is edited and handed back on save */
  field: CmsField | null;
  isNew: boolean;
  /** other fields on the same level, for slugs and conditions */
  siblings: CmsField[];
  topLevel: boolean;
  collections: { slug: string; pluralName: string }[];
}>();
const emit = defineEmits<{ (e: 'save', field: CmsField): void; (e: 'close'): void }>();

const f = ref<CmsField>({ name: '', type: 'text' });
const nameTouched = ref(false);
const localError = ref('');
const defaultText = ref('');
const conditionValue = ref('');

watch(
  () => props.open,
  (open) => {
    if (!open || !props.field) return;
    f.value = cmsClone(props.field);
    f.value.options ??= [];
    nameTouched.value = !props.isNew;
    localError.value = '';
    defaultText.value = f.value.defaultValue === undefined || f.value.defaultValue === null ? '' : String(f.value.defaultValue);
    conditionValue.value = f.value.condition?.equalsValue === undefined || f.value.condition?.equalsValue === null ? '' : String(f.value.condition.equalsValue);
  },
);

/** "Monthly price" → "monthlyPrice" */
const camel = (label: string) =>
  slugify(label)
    .split('-')
    .filter(Boolean)
    .map((w, i) => (i === 0 ? w : w[0]!.toUpperCase() + w.slice(1)))
    .join('')
    .replace(/^[^a-z]+/, '');
watch(
  () => f.value.label,
  (label) => {
    if (!nameTouched.value) f.value.name = camel(label ?? '');
  },
);

const t = computed(() => f.value.type);
const isText = computed(() => ['text', 'textarea', 'email', 'url', 'slug'].includes(t.value));
const canMany = computed(() => ['select', 'relationship', 'image'].includes(t.value));
const canDefault = computed(() => ['text', 'textarea', 'number', 'boolean', 'select', 'email', 'url', 'color', 'date'].includes(t.value) && !f.value.hasMany);
const slugSources = computed(() => props.siblings.filter((s) => ['text', 'textarea'].includes(s.type)));
const conditionSources = computed(() => {
  const idx = props.siblings.findIndex((s) => s.name === props.field?.name);
  return (idx < 0 ? props.siblings : props.siblings.slice(0, idx)).filter((s) => s.name && s.name !== f.value.name);
});

function addOption() {
  f.value.options = [...(f.value.options ?? []), { value: '', label: '' }];
}

function save() {
  const out = cmsClone(f.value);
  if (!out.name) {
    localError.value = 'Give the field a name.';
    return;
  }
  out.label = out.label?.trim() || null;
  out.options = t.value === 'select'
    ? (out.options ?? []).map((o) => ({ value: (o.value || slugify(o.label)).trim(), label: o.label.trim() || o.value })).filter((o) => o.value)
    : null;
  if (!canMany.value) out.hasMany = false;
  if (t.value !== 'relationship') out.relationTo = null;
  if (t.value !== 'slug') out.from = null;
  if (!['group', 'array'].includes(t.value)) out.fields = null;
  else out.fields ??= [];
  if (!isText.value) Object.assign(out, { minLength: null, maxLength: null, pattern: null, patternMessage: null });
  if (t.value !== 'number') Object.assign(out, { min: null, max: null, integer: null });
  if (t.value !== 'array') Object.assign(out, { minRows: null, maxRows: null });
  if (!props.topLevel) out.unique = false;
  // number boxes that were cleared hold '' rather than nothing
  for (const key of ['min', 'max', 'minLength', 'maxLength', 'minRows', 'maxRows'] as const) {
    const v = out[key] as unknown;
    out[key] = v === '' || v === null || v === undefined || !Number.isFinite(Number(v)) ? null : Number(v);
  }

  if (!canDefault.value || defaultText.value === '') out.defaultValue = null;
  else if (t.value === 'number') out.defaultValue = Number(defaultText.value);
  else if (t.value === 'boolean') out.defaultValue = defaultText.value === 'true';
  else out.defaultValue = defaultText.value;

  if (out.condition?.field) {
    const source = props.siblings.find((s) => s.name === out.condition!.field);
    const raw = conditionValue.value;
    out.condition = raw === ''
      ? { field: out.condition.field, notEmpty: true }
      : { field: out.condition.field, equalsValue: source?.type === 'number' ? Number(raw) : source?.type === 'boolean' ? raw === 'true' : raw };
  } else out.condition = null;
  emit('save', out);
}
</script>

<template>
  <AppModal :open="open" :title="isNew ? 'Add field' : `Field: ${field?.label || field?.name}`" size="lg" @close="emit('close')">
    <form id="field-editor" class="cms-form" @submit.prevent="save">
      <div class="cms-field w-full">
        <span class="cms-label">Type</span>
        <div class="cms-chips" role="radiogroup" aria-label="Type">
          <label v-for="ft in cmsFieldTypes" :key="ft.value" class="cms-chip" :class="{ on: f.type === ft.value }" :title="ft.hint">
            <input v-model="f.type" type="radio" name="fe-type" :value="ft.value" />{{ ft.label }}
          </label>
        </div>
        <span class="cms-hint">{{ cmsFieldTypes.find((x) => x.value === f.type)?.hint }}</span>
      </div>

      <div class="cms-field w-half">
        <label class="cms-label" for="fe-label">Label</label>
        <input id="fe-label" v-model="f.label" class="form-input" placeholder="Monthly price" autofocus />
      </div>
      <div class="cms-field w-half">
        <label class="cms-label" for="fe-name">Name in the API<span class="req">*</span></label>
        <input id="fe-name" v-model="f.name" class="form-input cms-mono" placeholder="monthlyPrice" @input="nameTouched = true" />
        <span v-if="!isNew && topLevel" class="cms-hint">Renaming moves the values stored under the old name.</span>
      </div>
      <div class="cms-field w-full">
        <label class="cms-label" for="fe-desc">Help text</label>
        <input id="fe-desc" v-model="f.description" class="form-input" placeholder="Shown under the field" />
      </div>

      <!-- type specific -->
      <template v-if="t === 'select'">
        <div class="cms-field w-full">
          <span class="cms-label">Options</span>
          <div class="cms-rows">
            <div v-for="(o, i) in f.options ?? []" :key="i" class="cms-toolbar">
              <input v-model="o.label" class="form-input" placeholder="Label" style="flex: 1" :aria-label="`Option ${i + 1} label`" />
              <input v-model="o.value" class="form-input cms-mono" :placeholder="slugify(o.label) || 'value'" style="flex: 1" :aria-label="`Option ${i + 1} value`" />
              <button type="button" class="cms-icon-btn" aria-label="Remove option" @click="f.options!.splice(i, 1)"><X :size="15" /></button>
            </div>
          </div>
          <div><button type="button" class="btn btn-secondary btn-sm" @click="addOption"><Plus :size="15" /> Add option</button></div>
        </div>
      </template>
      <div v-if="t === 'relationship'" class="cms-field w-half">
        <label class="cms-label" for="fe-rel">Links to</label>
        <select id="fe-rel" v-model="f.relationTo" class="form-input cms-select">
          <option v-for="c in collections" :key="c.slug" :value="c.slug">{{ c.pluralName }}</option>
        </select>
      </div>
      <div v-if="t === 'slug'" class="cms-field w-half">
        <label class="cms-label" for="fe-from">Made from</label>
        <select id="fe-from" v-model="f.from" class="form-input cms-select">
          <option :value="null">— typed by hand</option>
          <option v-for="s in slugSources" :key="s.name" :value="s.name">{{ s.label || s.name }}</option>
        </select>
      </div>
      <template v-if="t === 'number'">
        <div class="cms-field w-third"><label class="cms-label" for="fe-min">Minimum</label><input id="fe-min" v-model.number="f.min" type="number" class="form-input" /></div>
        <div class="cms-field w-third"><label class="cms-label" for="fe-max">Maximum</label><input id="fe-max" v-model.number="f.max" type="number" class="form-input" /></div>
        <div class="cms-field w-third" style="justify-content: flex-end"><label class="cms-check-row"><input v-model="f.integer" type="checkbox" /> Whole numbers only</label></div>
      </template>
      <template v-if="isText">
        <div class="cms-field w-third"><label class="cms-label" for="fe-minl">Min length</label><input id="fe-minl" v-model.number="f.minLength" type="number" min="0" class="form-input" /></div>
        <div class="cms-field w-third"><label class="cms-label" for="fe-maxl">Max length</label><input id="fe-maxl" v-model.number="f.maxLength" type="number" min="1" class="form-input" /></div>
        <div class="cms-field w-third"><label class="cms-label" for="fe-pat">Pattern (regex)</label><input id="fe-pat" v-model="f.pattern" class="form-input cms-mono" placeholder="^[A-Z]{3}$" /></div>
      </template>
      <template v-if="t === 'array'">
        <div class="cms-field w-third"><label class="cms-label" for="fe-minr">Min rows</label><input id="fe-minr" v-model.number="f.minRows" type="number" min="0" class="form-input" /></div>
        <div class="cms-field w-third"><label class="cms-label" for="fe-maxr">Max rows</label><input id="fe-maxr" v-model.number="f.maxRows" type="number" min="1" class="form-input" /></div>
      </template>
      <div v-if="canDefault" class="cms-field w-half">
        <label class="cms-label" for="fe-default">Default value</label>
        <select v-if="t === 'boolean'" id="fe-default" v-model="defaultText" class="form-input cms-select">
          <option value="">No</option><option value="true">Yes</option>
        </select>
        <select v-else-if="t === 'select'" id="fe-default" v-model="defaultText" class="form-input cms-select">
          <option value="">—</option>
          <option v-for="o in f.options ?? []" :key="o.value" :value="o.value || slugify(o.label)">{{ o.label || o.value }}</option>
        </select>
        <input v-else id="fe-default" v-model="defaultText" class="form-input" :type="t === 'number' ? 'number' : t === 'date' ? 'date' : 'text'" />
      </div>
      <div class="cms-field w-half">
        <label class="cms-label" for="fe-width">Width in the editor</label>
        <select id="fe-width" v-model="f.width" class="form-input cms-select">
          <option :value="null">Full</option><option value="half">Half</option><option value="third">Third</option>
        </select>
      </div>

      <div class="cms-field w-full">
        <span class="cms-label">Rules</span>
        <div class="cms-chips">
          <label class="cms-check-row"><input v-model="f.required" type="checkbox" /> Required</label>
          <label v-if="topLevel && !['group', 'array', 'json', 'boolean'].includes(t)" class="cms-check-row"><input v-model="f.unique" type="checkbox" /> Unique</label>
          <label v-if="canMany" class="cms-check-row"><input v-model="f.hasMany" type="checkbox" /> Several values</label>
          <label class="cms-check-row"><input v-model="f.readOnly" type="checkbox" /> Read-only in the editor</label>
          <label class="cms-check-row"><input v-model="f.private" type="checkbox" /> Hidden from the public API</label>
        </div>
      </div>

      <div v-if="conditionSources.length" class="cms-field w-full">
        <span class="cms-label">Show only when</span>
        <div class="cms-toolbar">
          <select
            :value="f.condition?.field ?? ''"
            class="form-input cms-select"
            style="max-width: 14rem"
            aria-label="Field the condition checks"
            @change="f.condition = ($event.target as HTMLSelectElement).value ? { field: ($event.target as HTMLSelectElement).value } : null"
          >
            <option value="">Always show</option>
            <option v-for="s in conditionSources" :key="s.name" :value="s.name">{{ s.label || s.name }}</option>
          </select>
          <input v-if="f.condition?.field" v-model="conditionValue" class="form-input" style="flex: 1" placeholder="equals… (empty: has any value)" aria-label="Condition value" />
        </div>
      </div>
      <p v-if="localError" class="cms-error w-full">{{ localError }}</p>
    </form>
    <template #footer>
      <button type="button" class="btn btn-secondary" @click="emit('close')">Cancel</button>
      <button type="submit" form="field-editor" class="btn btn-primary">{{ isNew ? 'Add field' : 'Done' }}</button>
    </template>
  </AppModal>
</template>
