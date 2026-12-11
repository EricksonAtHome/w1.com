<script setup lang="ts">
import { ArrowLeft } from 'lucide-vue-next';
import type { BrokerageAdminAccountDetail } from '@arabicdiraco/sdk';

const client = useArabicDiracoClient();
const route = useRoute();
const id = computed(() => String(route.params.id));
const { access, loadAccess } = useBrokerageAccess();

const detail = ref<BrokerageAdminAccountDetail | null>(null);
const loading = ref(true);
const error = ref('');
const notice = ref('');

useHead({ title: () => (detail.value ? `Account ${detail.value.summary.account.number}` : 'Brokerage account') });

async function load() {
  error.value = '';
  try {
    detail.value = await client.brokerage.adminAccount(id.value);
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

const account = computed(() => detail.value?.summary.account);
const portfolio = computed(() => detail.value?.portfolio);

// ---- status ----
const statusOpen = ref(false);
const saving = ref(false);
const statusForm = reactive({ status: 'active', reason: '' });
const statusErrors = ref<Record<string, string>>({});
const statusError = ref('');
const statusChoices = computed(() => Object.entries(brokerageAccountStatusLabel).filter(([k]) => k !== account.value?.status));

function openStatus() {
  statusForm.status = statusChoices.value[0]?.[0] ?? 'restricted';
  statusForm.reason = '';
  statusErrors.value = {};
  statusError.value = '';
  statusOpen.value = true;
}

async function saveStatus() {
  saving.value = true;
  statusErrors.value = {};
  statusError.value = '';
  try {
    await client.brokerage.setAccountStatus(id.value, statusForm.status as 'active' | 'restricted' | 'closed', statusForm.reason.trim());
    statusOpen.value = false;
    notice.value = `The account is now ${(brokerageAccountStatusLabel[statusForm.status] ?? statusForm.status).toLowerCase()}.`;
    await load();
  } catch (err) {
    statusErrors.value = cmsFieldErrors(err);
    statusError.value = errorMessage(err);
  } finally {
    saving.value = false;
  }
}

onMounted(async () => {
  await Promise.all([loadAccess(), load()]);
});
</script>

<template>
  <div class="cms-page">
    <NuxtLink to="/brokerage/accounts" class="cms-back"><ArrowLeft :size="15" /> Accounts</NuxtLink>
    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-if="notice" class="cms-success">{{ notice }}</p>
    <p v-if="loading" class="cms-muted">Loading…</p>

    <template v-else-if="detail && account && portfolio">
      <div class="cms-head">
        <div>
          <h1 class="cms-title cms-mono">{{ account.number }}</h1>
          <p class="cms-desc">
            {{ detail.summary.ownerEmail ?? 'Unknown owner' }} · opened {{ cmsDate(account.openedAtUtc, false) }} · practice money in {{ account.baseCurrency }}
          </p>
        </div>
        <div class="cms-chips">
          <span class="cms-badge" :class="brokerageAccountStatusBadge(account.status)">{{ brokerageAccountStatusLabel[account.status] ?? account.status }}</span>
          <button v-if="access?.updateAccounts && account.status !== 'closed'" type="button" class="btn btn-secondary btn-sm" @click="openStatus">Change status</button>
        </div>
      </div>
      <p v-if="account.statusReason" class="cms-muted">Reason for the status: {{ account.statusReason }}</p>

      <div class="cms-grid bk-stats">
        <StatCard title="Total value" :value="brokerageMoney(portfolio.totalValue)" />
        <StatCard title="Invested" :value="brokerageMoney(portfolio.investedValue)" />
        <StatCard title="Cash" :value="brokerageMoney(portfolio.cash[0]?.balance)" :subtitle="portfolio.cash[0]?.reserved.minor ? `${brokerageMoney(portfolio.cash[0]?.reserved)} held for working buys` : undefined" />
        <StatCard title="Buying power" :value="brokerageMoney(portfolio.buyingPower)" />
      </div>

      <section class="cms-section">
        <h2 class="cms-section-title">Positions</h2>
        <div v-if="!portfolio.positions.length" class="cms-card cms-empty"><span>No positions.</span></div>
        <div v-else class="cms-table-wrap">
          <table class="cms-table">
            <thead><tr><th>Instrument</th><th class="bk-num">Quantity</th><th class="bk-num">Average cost</th><th class="bk-num">Price</th><th class="bk-num">Value</th><th class="bk-num">Gain</th></tr></thead>
            <tbody>
              <tr v-for="p in portfolio.positions" :key="p.instrumentId">
                <td><strong>{{ p.symbol }}</strong><span class="cms-muted bk-sub">{{ p.name }}</span></td>
                <td class="bk-num">{{ brokerageQuantity(p.quantity) }}<span v-if="p.reserved" class="cms-muted bk-sub">{{ brokerageQuantity(p.reserved) }} in sell orders</span></td>
                <td class="bk-num">{{ brokeragePrice(p.averageCost, p.currency) }}</td>
                <td class="bk-num">{{ brokeragePrice(p.price, p.currency) }}</td>
                <td class="bk-num">{{ brokerageMoney(p.marketValue) }}</td>
                <td class="bk-num" :class="brokerageTrend(p.unrealisedGain?.minor)">{{ brokerageMoney(p.unrealisedGain, true) }}<span class="bk-sub">{{ brokeragePercent(p.unrealisedGainPercent) }}</span></td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>

      <section class="cms-section">
        <h2 class="cms-section-title">Recent orders</h2>
        <div v-if="!detail.recentOrders.length" class="cms-card cms-empty"><span>No orders.</span></div>
        <div v-else class="cms-table-wrap">
          <table class="cms-table">
            <thead><tr><th>Order</th><th>Status</th><th class="bk-num">Filled</th><th>Placed</th></tr></thead>
            <tbody>
              <tr v-for="o in detail.recentOrders" :key="o.id" class="bk-click" tabindex="0"
                  @click="navigateTo(`/brokerage/orders?order=${o.id}`)" @keydown.enter="navigateTo(`/brokerage/orders?order=${o.id}`)">
                <td>{{ brokerageOrderSummary(o) }}</td>
                <td><span class="cms-badge" :class="brokerageOrderStatusBadge(o.status)">{{ brokerageOrderStatusLabel[o.status] ?? o.status }}</span></td>
                <td class="bk-num">{{ brokerageQuantity(o.filledQuantity) }}<span v-if="o.averageFillPrice != null" class="cms-muted bk-sub">at {{ brokeragePrice(o.averageFillPrice) }}</span></td>
                <td>{{ cmsDate(o.createdAtUtc) }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>

      <section class="cms-section">
        <h2 class="cms-section-title">Ledger activity</h2>
        <p class="cms-muted bk-note">Every line is a posting in the client ledger. Entries can't be changed; a correction is a new entry.</p>
        <div v-if="!detail.activity.items.length" class="cms-card cms-empty"><span>No activity.</span></div>
        <div v-else class="cms-table-wrap">
          <table class="cms-table">
            <thead><tr><th>#</th><th>What</th><th class="bk-num">Cash</th><th class="bk-num">Shares</th><th class="bk-num">Cash after</th><th>When</th></tr></thead>
            <tbody>
              <tr v-for="(l, i) in detail.activity.items" :key="`${l.entryNumber}-${i}`">
                <td class="cms-mono">{{ l.entryNumber }}</td>
                <td><strong>{{ brokerageEntryTypeLabel[l.type] ?? l.type }}</strong><span class="cms-muted bk-sub">{{ l.description }}</span></td>
                <td class="bk-num" :class="brokerageTrend(l.cash?.minor)">{{ l.cash ? brokerageMoney(l.cash, true) : '' }}</td>
                <td class="bk-num">{{ l.quantity != null ? `${l.quantity > 0 ? '+' : ''}${brokerageQuantity(l.quantity)} ${l.symbol ?? ''}` : '' }}</td>
                <td class="bk-num">{{ l.cashBalanceAfter ? brokerageMoney(l.cashBalanceAfter) : '' }}</td>
                <td>{{ cmsDate(l.atUtc) }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>
    </template>

    <AppModal :open="statusOpen" title="Change the account status" :busy="saving" size="sm" @close="statusOpen = false">
      <form id="bk-status" class="cms-form" @submit.prevent="saveStatus">
        <div class="cms-field w-full" :class="{ 'has-error': statusErrors.status }">
          <label class="cms-label" for="bk-st">New status</label>
          <select id="bk-st" v-model="statusForm.status" class="form-input cms-select">
            <option v-for="[k, label] in statusChoices" :key="k" :value="k">{{ label }}</option>
          </select>
          <span class="cms-hint">Sell only: the customer can sell and withdraw, not buy or deposit. Closed is final and needs an empty account.</span>
          <span v-if="statusErrors.status" class="cms-field-error">{{ statusErrors.status }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': statusErrors.reason }">
          <label class="cms-label" for="bk-reason">Reason<span class="req">*</span></label>
          <textarea id="bk-reason" v-model="statusForm.reason" class="form-input" rows="2" maxlength="500" placeholder="Why the status changes; kept in the audit trail" />
          <span v-if="statusErrors.reason" class="cms-field-error">{{ statusErrors.reason }}</span>
        </div>
        <p v-if="statusError && !Object.keys(statusErrors).length" class="cms-error w-full">{{ statusError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="saving" @click="statusOpen = false">Cancel</button>
        <button type="submit" form="bk-status" class="btn btn-primary" :disabled="saving || statusForm.reason.trim().length < 3">{{ saving ? 'Saving…' : 'Change status' }}</button>
      </template>
    </AppModal>
  </div>
</template>
