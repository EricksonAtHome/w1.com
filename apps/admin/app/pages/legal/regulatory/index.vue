<script setup lang="ts">
import { AlertTriangle, CheckCircle2, Stamp } from 'lucide-vue-next';
import type { RegulatoryProductSummary } from '@arabicdiraco/sdk';

useHead({ title: 'Regulatory register' });

const client = useArabicDiracoClient();
const items = ref<RegulatoryProductSummary[]>([]);
const loading = ref(true);
const error = ref('');

onMounted(async () => {
  try {
    items.value = await client.regulatory.overview();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
});
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">Regulatory register</h1>
        <p class="cms-desc">
          Per product and jurisdiction: the licences, registrations and legal reviews it needs. Items marked as needed
          for launch must be approved by a second person before the product can go live. This register records
          decisions; it doesn't replace legal advice.
        </p>
      </div>
    </div>

    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-else-if="loading" class="cms-muted">Loading…</p>
    <div v-else-if="!items.length" class="cms-card cms-empty">
      <strong>No products to show</strong>
      <span>Create a product first, or ask for access to its register.</span>
    </div>

    <div class="cms-grid">
      <NuxtLink v-for="p in items" :key="p.productKey" :to="`/legal/regulatory/${p.productKey}`" class="cms-tile">
        <div class="cms-tile-head">
          <span class="cms-tile-icon"><Stamp :size="16" /></span>
          <strong>{{ p.productName }}</strong>
        </div>
        <span class="cms-muted">{{ p.total }} {{ p.total === 1 ? 'item' : 'items' }} · {{ p.satisfied }} satisfied</span>
        <div class="cms-chips">
          <span class="cms-badge" :class="productStatusBadge(p.productStatus)">{{ productStatusLabel[p.productStatus] ?? p.productStatus }}</span>
          <span v-if="p.blocking" class="cms-badge danger"><AlertTriangle :size="12" /> {{ p.blocking }} blocking launch</span>
          <span v-else-if="p.total" class="cms-badge published"><CheckCircle2 :size="12" /> Launch items approved</span>
          <span v-if="p.inReview" class="cms-badge changed">{{ p.inReview }} in review</span>
          <span v-if="p.rejected" class="cms-badge danger">{{ p.rejected }} rejected</span>
          <span v-if="p.expired" class="cms-badge danger">{{ p.expired }} expired</span>
          <span v-if="p.expiringSoon" class="cms-badge changed">{{ p.expiringSoon }} expiring within 60 days</span>
        </div>
      </NuxtLink>
    </div>
  </div>
</template>
