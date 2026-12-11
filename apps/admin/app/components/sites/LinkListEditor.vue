<script setup lang="ts">
import type { SiteLink } from '@arabicdiraco/sdk';

/** Editable list of { label, href } links (navigation, footer, social). */
const links = defineModel<SiteLink[]>({ required: true });
defineProps<{ addLabel?: string; hrefPlaceholder?: string }>();

function move(index: number, delta: number) {
  const next = [...links.value];
  const [item] = next.splice(index, 1);
  next.splice(index + delta, 0, item!);
  links.value = next;
}

function remove(index: number) {
  links.value = links.value.filter((_, i) => i !== index);
}

function add() {
  links.value = [...links.value, { label: '', href: '' }];
}
</script>

<template>
  <div class="site-list">
    <div v-for="(link, index) in links" :key="index" class="site-list-item" style="grid-template-columns: 1fr 1fr auto auto auto">
      <input v-model="link.label" class="form-input" placeholder="Label" :aria-label="`Link ${index + 1} label`" />
      <input v-model="link.href" class="form-input" :placeholder="hrefPlaceholder || '/about or https://…'" :aria-label="`Link ${index + 1} address`" />
      <button type="button" class="site-icon-btn" :disabled="index === 0" title="Move up" @click="move(index, -1)">↑</button>
      <button type="button" class="site-icon-btn" :disabled="index === links.length - 1" title="Move down" @click="move(index, 1)">↓</button>
      <button type="button" class="site-icon-btn" title="Remove" @click="remove(index)">✕</button>
    </div>
    <div><button type="button" class="btn btn-secondary" @click="add">{{ addLabel || 'Add link' }}</button></div>
  </div>
</template>
