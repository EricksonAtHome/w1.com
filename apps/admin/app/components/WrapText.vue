<script setup lang="ts">
/**
 * Shows text that may only wrap after the given characters, such as a host name after its dots or a time zone after
 * its slash. Uses <wbr>, so copying the text never picks up hidden characters.
 */
const props = withDefaults(defineProps<{ text: string; after?: string }>(), { after: './' });
const parts = computed(() => {
  const out: string[] = [];
  let current = '';
  for (const ch of props.text) {
    current += ch;
    if (props.after.includes(ch)) {
      out.push(current);
      current = '';
    }
  }
  if (current) out.push(current);
  return out;
});
</script>

<template>
  <span class="wrap-text"><template v-for="(p, i) in parts" :key="i"><wbr v-if="i" />{{ p }}</template></span>
</template>

<style scoped>
.wrap-text { overflow-wrap: break-word; word-break: normal; }
</style>
