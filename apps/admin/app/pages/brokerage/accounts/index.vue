<script setup lang="ts">
import { Search } from 'lucide-vue-next';
import type { BrokerageAdminAccount, BrokeragePage } from '@arabicdiraco/sdk';

useHead({ title: 'Brokerage accounts' });

const client = useArabicDiracoClient();
const route = useRoute();
const router = useRouter();
const list = ref<BrokeragePage<BrokerageAdminAccount> | null>(null);
const error = ref('');
const loading = ref(true);
const filter = reactive({ search: String(route.query.search ?? ''), status: String(route.query.status ?? ''), page: Number(route.query.page ?? 1) || 1 });

async function load() {
  error.value = '';
  try {
    list.value = await client.brokerage.adminAccounts({ search: filter.search.trim() || undefined, status: filter.status || undefined, page: filter.page, pageSize: 25 });
    router.replace({ query: { search: filter.search.trim() || undefined, status: filter.status || undefined, page: filter.page > 1 ? filter.page : undefined } });
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

let timer: ReturnType<typeof setTimeout> | undefined;
watch(() => filter.search, () => {
  clearTimeout(timer);
  timer = setTimeout(() => { filter.page = 1; load(); }, 250);
});
watch(() => filter.status, () => { filter.page = 1; load(); });

onMounted(load);
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">Brokerage accounts</h1>
        <p class="cms-desc">Practice accounts with simulated money. Cash and positions come from the client ledger.</p>
      </div>
    </div>

    <div class="cms-toolbar bk-filters">
      <div class="bk-search">
        <Search :size="15" />
        <input v-model="filter.search" class="form-input" type="search" placeholder="Account number or e-mail" aria-label="Search accounts" />
      </div>
      <select v-model="filter.status" class="form-input cms-select" aria-label="Status">
        <option value="">All statuses</option>
        <option v-for="(label, key) in brokerageAccountStatusLabel" :key="key" :value="key">{{ label }}</option>
      </select>
    </div>

    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-if="loading" class="cms-muted">Loading…</p>

    <template v-else-if="list">
      <div v-if="!list.items.length" class="cms-card cms-empty">
        <strong>{{ filter.search || filter.status ? 'No accounts match' : 'No practice accounts yet' }}</strong>
        <span>{{ filter.search || filter.status ? 'Change the search or the status.' : 'Customers open a practice account from the investing pages.' }}</span>
      </div>
      <div v-else class="cms-table-wrap">
        <table class="cms-table">
          <thead>
            <tr><th>Account</th><th>Owner</th><th>Status</th><th class="bk-num">Cash</th><th class="bk-num">Positions</th><th class="bk-num">Working orders</th><th>Opened</th></tr>
          </thead>
          <tbody>
            <tr v-for="a in list.items" :key="a.account.id" class="bk-click" tabindex="0"
                @click="navigateTo(`/brokerage/accounts/${a.account.id}`)" @keydown.enter="navigateTo(`/brokerage/accounts/${a.account.id}`)">
              <td><strong class="cms-mono">{{ a.account.number }}</strong></td>
              <td class="bk-wrap">{{ a.ownerEmail ?? '—' }}</td>
              <td><span class="cms-badge" :class="brokerageAccountStatusBadge(a.account.status)">{{ brokerageAccountStatusLabel[a.account.status] ?? a.account.status }}</span></td>
              <td class="bk-num">{{ brokerageMoney(a.cash) }}</td>
              <td class="bk-num">{{ a.positions }}</td>
              <td class="bk-num">{{ a.openOrders }}</td>
              <td>{{ cmsDate(a.account.openedAtUtc, false) }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <Pagination v-if="list.total > list.pageSize" :page="list.page" :page-size="list.pageSize" :total-count="list.total" @change="(p) => { filter.page = p; load(); }" />
    </template>
  </div>
</template>
