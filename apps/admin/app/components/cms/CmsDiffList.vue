<script setup lang="ts">
import type { CmsDiffEntry } from '@arabicdiraco/sdk';

/** What changed, field by field: old value in red, new value in green. */
defineProps<{ changes: CmsDiffEntry[]; empty?: string }>();
</script>

<template>
  <div class="cms-diff">
    <p v-if="!changes.length" class="cms-muted">{{ empty ?? 'No changes.' }}</p>
    <div v-for="c in changes" :key="c.path" class="cms-diff-item">
      <div class="cms-diff-path"><span>{{ c.path || '(whole value)' }}</span><span class="cms-muted">{{ c.change }}</span></div>
      <div v-if="c.change !== 'added'" class="cms-diff-before">− {{ cmsPretty(c.before) }}</div>
      <div v-if="c.change !== 'removed'" class="cms-diff-after">+ {{ cmsPretty(c.after) }}</div>
    </div>
  </div>
</template>
