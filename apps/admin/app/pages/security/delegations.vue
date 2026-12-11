<script setup lang="ts">
/** Delegations live on the roles page, in their own tab; this address keeps a menu entry for people who may only lend access. */
await navigateTo({ path: '/security/roles', query: { tab: 'delegations' } }, { replace: true });
</script>

<template>
  <div />
</template>
