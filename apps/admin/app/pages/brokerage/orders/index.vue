<script setup lang="ts">
import { Search } from 'lucide-vue-next';
import type { BrokerageOrder, BrokerageOrderDetail, BrokeragePage } from '@arabicdiraco/sdk';

useHead({ title: 'Brokerage orders' });

const client = useArabicDiracoClient();
const route = useRoute();
const router = useRouter();
const { access, loadAccess } = useBrokerageAccess();

const list = ref<BrokeragePage<BrokerageOrder> | null>(null);
const error = ref('');
const notice = ref('');
const loading = ref(true);
const filter = reactive({
  status: route.query.status === undefined ? 'open' : String(route.query.status),
  symbol: String(route.query.symbol ?? ''),
  account: String(route.query.account ?? ''),
  page: Number(route.query.page ?? 1) || 1,
});

const statusChoices: [string, string][] = [
  ['open', 'Working'], ['closed', 'Finished'], ['', 'All orders'],
  ...Object.entries(brokerageOrderStatusLabel).filter(([k]) => k !== 'new'),
];

function syncQuery() {
  router.replace({
    query: {
      status: filter.status === 'open' ? undefined : filter.status || 'all',
      symbol: filter.symbol.trim() || undefined,
      account: filter.account.trim() || undefined,
      page: filter.page > 1 ? filter.page : undefined,
      order: selectedId.value || undefined,
    },
  });
}

async function load() {
  error.value = '';
  try {
    list.value = await client.brokerage.adminOrders({
      status: filter.status === 'all' ? undefined : filter.status || undefined,
      symbol: filter.symbol.trim() || undefined,
      account: filter.account.trim() || undefined,
      page: filter.page,
      pageSize: 25,
    });
    syncQuery();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

let timer: ReturnType<typeof setTimeout> | undefined;
watch(() => [filter.symbol, filter.account], () => {
  clearTimeout(timer);
  timer = setTimeout(() => { filter.page = 1; load(); }, 300);
});
watch(() => filter.status, () => { filter.page = 1; load(); });

// ---- one order ----
const selectedId = ref(String(route.query.order ?? ''));
const detail = ref<BrokerageOrderDetail | null>(null);
const detailError = ref('');
const detailLoading = ref(false);

async function openOrder(id: string) {
  selectedId.value = id;
  detail.value = null;
  detailError.value = '';
  detailLoading.value = true;
  syncQuery();
  try {
    detail.value = await client.brokerage.adminOrder(id);
  } catch (err) {
    detailError.value = errorMessage(err);
  } finally {
    detailLoading.value = false;
  }
}

function closeOrder() {
  selectedId.value = '';
  detail.value = null;
  cancelOpen.value = false;
  syncQuery();
}

// ---- staff cancel ----
const cancelOpen = ref(false);
const cancelReason = ref('');
const cancelError = ref('');
const cancelErrors = ref<Record<string, string>>({});
const cancelling = ref(false);

function startCancel() {
  cancelReason.value = '';
  cancelError.value = '';
  cancelErrors.value = {};
  cancelOpen.value = true;
}

async function confirmCancel() {
  if (!detail.value) return;
  cancelling.value = true;
  cancelError.value = '';
  cancelErrors.value = {};
  try {
    const order = await client.brokerage.adminCancel(detail.value.order.id, cancelReason.value.trim());
    notice.value = `Order ${brokerageOrderSummary(order)} is ${(brokerageOrderStatusLabel[order.status] ?? order.status).toLowerCase()}.`;
    cancelOpen.value = false;
    await Promise.all([openOrder(order.id), load()]);
  } catch (err) {
    cancelErrors.value = cmsFieldErrors(err);
    cancelError.value = errorMessage(err);
  } finally {
    cancelling.value = false;
  }
}

const order = computed(() => detail.value?.order);
const orderCurrency = computed(() => order.value?.filledValue.currency ?? 'USD');

onMounted(async () => {
  await Promise.all([loadAccess(), load()]);
  if (selectedId.value) openOrder(selectedId.value);
});
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">Orders</h1>
        <p class="cms-desc">Every order on the practice accounts, with each step and fill. Staff can cancel a working order with a reason; it is kept in the audit trail.</p>
      </div>
    </div>

    <div class="cms-toolbar bk-filters">
      <select v-model="filter.status" class="form-input cms-select" aria-label="Status">
        <option v-for="[k, label] in statusChoices" :key="k || 'all'" :value="k || 'all'">{{ label }}</option>
      </select>
      <div class="bk-search">
        <Search :size="15" />
        <input v-model="filter.symbol" class="form-input" type="search" placeholder="Symbol, e.g. AAPL" aria-label="Symbol" autocapitalize="characters" />
      </div>
      <div class="bk-search">
        <Search :size="15" />
        <input v-model="filter.account" class="form-input" type="search" placeholder="Account number" aria-label="Account number" autocapitalize="characters" />
      </div>
    </div>

    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-if="notice" class="cms-success">{{ notice }}</p>
    <p v-if="loading" class="cms-muted">Loading…</p>

    <template v-else-if="list">
      <div v-if="!list.items.length" class="cms-card cms-empty">
        <strong>No orders match</strong>
        <span>{{ filter.status === 'open' ? 'No order is working right now. Pick “All orders” to see finished ones.' : 'Change the filters.' }}</span>
      </div>
      <div v-else class="cms-table-wrap">
        <table class="cms-table">
          <thead>
            <tr><th>Order</th><th>Account</th><th>Status</th><th class="bk-num">Filled</th><th class="bk-num">Value</th><th>Placed</th></tr>
          </thead>
          <tbody>
            <tr v-for="o in list.items" :key="o.id" class="bk-click" tabindex="0" @click="openOrder(o.id)" @keydown.enter="openOrder(o.id)">
              <td>
                {{ brokerageOrderSummary(o) }}
                <span class="cms-muted bk-sub">{{ brokerageTifLabel[o.timeInForce] ?? o.timeInForce }}<template v-if="o.placedBy === 'staff'"> · placed by staff</template></span>
              </td>
              <td class="cms-mono">{{ o.accountNumber }}</td>
              <td>
                <span class="cms-badge" :class="brokerageOrderStatusBadge(o.status)">{{ brokerageOrderStatusLabel[o.status] ?? o.status }}</span>
                <span v-if="o.rejectReason" class="cms-muted bk-sub">{{ o.rejectReason }}</span>
              </td>
              <td class="bk-num">{{ brokerageQuantity(o.filledQuantity) }} / {{ brokerageQuantity(o.quantity) }}<span v-if="o.averageFillPrice != null" class="cms-muted bk-sub">at {{ brokeragePrice(o.averageFillPrice, o.filledValue.currency) }}</span></td>
              <td class="bk-num">{{ o.filledValue.minor ? brokerageMoney(o.filledValue) : '—' }}<span v-if="o.fees.minor" class="cms-muted bk-sub">fee {{ brokerageMoney(o.fees) }}</span></td>
              <td>{{ cmsDate(o.createdAtUtc) }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <Pagination :page="list.page" :page-size="list.pageSize" :total-count="list.total" @change="(p: number) => { filter.page = p; load(); }" />
    </template>

    <AppModal :open="!!selectedId" :title="order ? brokerageOrderSummary(order) : 'Order'" size="lg" :busy="cancelling" @close="closeOrder">
      <p v-if="detailError" class="cms-error">{{ detailError }}</p>
      <p v-if="detailLoading" class="cms-muted">Loading…</p>
      <div v-else-if="detail && order" class="bk-order">
        <div class="cms-chips">
          <span class="cms-badge" :class="brokerageOrderStatusBadge(order.status)">{{ brokerageOrderStatusLabel[order.status] ?? order.status }}</span>
          <span class="cms-muted bk-note">Practice order · simulated broker, no real money</span>
        </div>
        <dl class="bk-dl">
          <dt>Account</dt><dd class="cms-mono">{{ order.accountNumber }}</dd>
          <dt>Instrument</dt><dd>{{ order.symbol }} · {{ order.instrumentName }}</dd>
          <dt>Type</dt><dd>{{ brokerageOrderTypeLabel[order.type] ?? order.type }}, {{ (brokerageTifLabel[order.timeInForce] ?? order.timeInForce).toLowerCase() }}</dd>
          <dt>Quantity</dt><dd>{{ brokerageQuantity(order.filledQuantity) }} of {{ brokerageQuantity(order.quantity) }} filled</dd>
          <dt v-if="order.limitPrice != null">Limit price</dt><dd v-if="order.limitPrice != null">{{ brokeragePrice(order.limitPrice, orderCurrency) }}</dd>
          <dt v-if="order.stopPrice != null">Stop price</dt><dd v-if="order.stopPrice != null">{{ brokeragePrice(order.stopPrice, orderCurrency) }}</dd>
          <dt>Average fill</dt><dd>{{ brokeragePrice(order.averageFillPrice, orderCurrency) }}</dd>
          <dt>Filled value</dt><dd>{{ brokerageMoney(order.filledValue) }}</dd>
          <dt>Fees</dt><dd>{{ brokerageMoney(order.fees) }}</dd>
          <dt v-if="order.reserved.minor">Cash held</dt><dd v-if="order.reserved.minor">{{ brokerageMoney(order.reserved) }}</dd>
          <dt v-if="order.rejectReason">Why rejected</dt><dd v-if="order.rejectReason">{{ order.rejectReason }}</dd>
          <dt>Placed</dt><dd>{{ cmsDate(order.createdAtUtc) }} by {{ order.placedBy === 'staff' ? 'staff' : 'the customer' }}</dd>
          <dt v-if="order.closedAtUtc">Finished</dt><dd v-if="order.closedAtUtc">{{ cmsDate(order.closedAtUtc) }}</dd>
          <dt>Client order ID</dt><dd class="cms-mono">{{ order.clientOrderId }}</dd>
        </dl>

        <section class="cms-section">
          <h2 class="cms-section-title">Steps</h2>
          <ol class="bk-steps">
            <li v-for="e in detail.events" :key="e.sequence">
              <strong>{{ brokerageEventLabel[e.kind] ?? e.kind }}</strong>
              <span class="cms-muted">{{ cmsDate(e.atUtc) }}</span>
              <span v-if="e.reason" class="bk-sub">{{ e.reason }}</span>
            </li>
          </ol>
        </section>

        <section v-if="detail.executions.length" class="cms-section">
          <h2 class="cms-section-title">Fills</h2>
          <div class="cms-table-wrap">
            <table class="cms-table">
              <thead><tr><th class="bk-num">Quantity</th><th class="bk-num">Price</th><th class="bk-num">Value</th><th class="bk-num">Fee</th><th>Ledger</th><th>When</th></tr></thead>
              <tbody>
                <tr v-for="x in detail.executions" :key="x.id">
                  <td class="bk-num">{{ brokerageQuantity(x.quantity) }}</td>
                  <td class="bk-num">{{ brokeragePrice(x.price, x.value.currency) }}</td>
                  <td class="bk-num">{{ brokerageMoney(x.value) }}</td>
                  <td class="bk-num">{{ brokerageMoney(x.fee) }}</td>
                  <td class="cms-mono">#{{ x.ledgerEntryNumber }}</td>
                  <td>{{ cmsDate(x.executedAtUtc) }}</td>
                </tr>
              </tbody>
            </table>
          </div>
        </section>

        <div v-if="cancelOpen" class="cms-card bk-cancel">
          <div class="cms-field" :class="{ 'has-error': cancelErrors.reason }">
            <label class="cms-label" for="bk-cancel-reason">Why cancel this order?<span class="req">*</span></label>
            <textarea id="bk-cancel-reason" v-model="cancelReason" class="form-input" rows="2" maxlength="300" placeholder="Kept in the audit trail and shown to the customer" />
            <span v-if="cancelErrors.reason" class="cms-field-error">{{ cancelErrors.reason }}</span>
          </div>
          <p v-if="cancelError && !Object.keys(cancelErrors).length" class="cms-error">{{ cancelError }}</p>
        </div>
      </div>
      <template #footer>
        <template v-if="cancelOpen">
          <button type="button" class="btn btn-secondary" :disabled="cancelling" @click="cancelOpen = false">Keep the order</button>
          <button type="button" class="btn btn-danger" :disabled="cancelling || cancelReason.trim().length < 3" @click="confirmCancel">{{ cancelling ? 'Cancelling…' : 'Cancel the order' }}</button>
        </template>
        <template v-else>
          <NuxtLink v-if="order && access?.readAccounts" :to="`/brokerage/accounts?search=${order.accountNumber}`" class="btn btn-secondary">Account</NuxtLink>
          <button v-if="order?.canCancel && access?.cancelOrders" type="button" class="btn btn-danger" @click="startCancel">Cancel order…</button>
          <button type="button" class="btn btn-primary" @click="closeOrder">Close</button>
        </template>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.bk-order { display: flex; flex-direction: column; gap: 1rem; }
.bk-steps { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 0.5rem; border-left: 2px solid var(--border); }
.bk-steps li { display: flex; flex-wrap: wrap; gap: 0.25rem 0.75rem; padding-left: 0.875rem; position: relative; font-size: 0.875rem; }
.bk-steps li::before { content: ''; position: absolute; left: -5px; top: 0.4rem; width: 8px; height: 8px; border-radius: 999px; background: var(--primary); }
.bk-steps .bk-sub { flex-basis: 100%; color: var(--muted-foreground); }
.bk-cancel { gap: 0.5rem; }
</style>
