<script setup lang="ts">
import type { SiteEntryField } from '@arabicdiraco/sdk';

/** Extra labelled facts of an entry, e.g. "Country: …" or "Supervisory authority: …". */
const fields = defineModel<SiteEntryField[]>({ required: true });

function remove(index: number) {
  fields.value = fields.value.filter((_, i) => i !== index);
}

function add() {
  fields.value = [...fields.value, { label: '', value: '' }];
}
</script>

<template>
  <div class="site-list">
    <div v-for="(field, index) in fields" :key="index" class="site-list-item" style="grid-template-columns: 1fr 2fr auto">
      <input v-model="field.label" class="form-input" placeholder="Label" :aria-label="`Fact ${index + 1} label`" />
      <input v-model="field.value" class="form-input" placeholder="Value" :aria-label="`Fact ${index + 1} value`" />
      <button type="button" class="site-icon-btn" title="Remove" @click="remove(index)">✕</button>
    </div>
    <div><button type="button" class="btn btn-secondary" @click="add">Add fact</button></div>
  </div>
</template>
