<script setup lang="ts">
import { ArrowRight, Pause, Play, RefreshCw } from 'lucide-vue-next';
import type { BrokerageOverview, BrokerageSettings } from '@arabicdiraco/sdk';

useHead({ title: 'Brokerage' });

const client = useArabicDiracoClient();
const { access, accessError, loadAccess } = useBrokerageAccess();
const overview = ref<BrokerageOverview | null>(null);
const settings = ref<BrokerageSettings | null>(null);
const loading = ref(true);
const error = ref('');
const notice = ref('');

async function load() {
  error.value = '';
  try {
    [overview.value, settings.value] = await Promise.all([client.brokerage.overview(), client.brokerage.settings()]);
  } catch (err) {
    error.value = errorMessage(err);
  }
}

// ---- trading switch (kill switch) ----
const switchOpen = ref(false);
const switching = ref(false);
const switchError = ref('');
async function toggleTrading() {
  if (!settings.value) return;
  switching.value = true;
  switchError.value = '';
  try {
    const enable = !settings.value.tradingEnabled;
    settings.value = await client.brokerage.updateSettings({ tradingEnabled: enable, version: settings.value.version });
    notice.value = enable ? 'Trading is on again. New orders are accepted.' : 'Trading is paused. New orders are refused; orders already working can still fill or be cancelled.';
    switchOpen.value = false;
    await load();
  } catch (err) {
    switchError.value = errorMessage(err);
  } finally {
    switching.value = false;
  }
}

// ---- simulated market ----
const stepping = ref(false);
async function stepMarket() {
  stepping.value = true;
  notice.value = '';
  error.value = '';
  try {
    const r = await client.brokerage.stepMarket();
    notice.value = `${r.moved} simulated prices moved one step; working orders were checked against the new prices.`;
    await load();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    stepping.value = false;
  }
}

const links = computed(() => [
  { to: '/brokerage/accounts', label: 'Accounts', text: 'Practice accounts, their cash, positions and status.', show: access.value?.readAccounts },
  { to: '/brokerage/orders', label: 'Orders', text: 'Every order with its history and fills; cancel one with a reason.', show: access.value?.readOrders },
  { to: '/brokerage/instruments', label: 'Instruments', text: 'What can be traded, simulated prices and how the simulated broker behaves.', show: access.value?.readInstruments },
  { to: '/brokerage/reconciliation', label: 'Reconciliation', text: 'The client ledger against the broker’s record; corrections need a second person.', show: access.value?.readReconciliation },
  { to: '/brokerage/settings', label: 'Trading settings', text: 'Limits, fees and the trading switch.', show: access.value?.readSettings },
].filter((l) => l.show));

onMounted(async () => {
  loading.value = true;
  await Promise.all([loadAccess(), load()]);
  loading.value = false;
});
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">Brokerage</h1>
        <p class="cms-desc">Practice investing with simulated money, simulated prices and a simulated broker. Every balance comes from the client ledger.</p>
      </div>
      <div class="cms-chips">
        <button v-if="access?.updateInstruments" type="button" class="btn btn-secondary" :disabled="stepping" @click="stepMarket">
          <RefreshCw :size="15" /> {{ stepping ? 'Moving prices…' : 'Move prices one step' }}
        </button>
      </div>
    </div>

    <div class="bk-sim" role="note">
      <strong>Simulation only.</strong>
      No real money, securities, broker or market data. Real trading stays off until DIRACO holds the licences and has
      signed broker, custody and clearing agreements, and the owner approves it.
    </div>

    <p v-if="error || accessError" class="cms-error">{{ error || accessError }}</p>
    <p v-if="notice" class="cms-success">{{ notice }}</p>
    <p v-if="loading" class="cms-muted">Loading…</p>

    <template v-else-if="overview">
      <div class="cms-card bk-switch" :class="{ paused: !overview.tradingEnabled }">
        <div>
          <span class="cms-badge" :class="overview.tradingEnabled ? 'published' : 'danger'">{{ overview.tradingEnabled ? 'Trading on' : 'Trading paused' }}</span>
          <p class="cms-muted bk-switch-text">
            {{ overview.tradingEnabled ? 'Customers can place orders.' : 'New orders are refused. Orders already working can still fill or be cancelled.' }}
            Last reconciliation: {{ overview.lastReconciliationUtc ? cmsDate(overview.lastReconciliationUtc) : 'never' }}.
          </p>
        </div>
        <button v-if="access?.manageSettings && settings" type="button" class="btn" :class="overview.tradingEnabled ? 'btn-danger' : 'btn-primary'" @click="switchOpen = true">
          <component :is="overview.tradingEnabled ? Pause : Play" :size="15" /> {{ overview.tradingEnabled ? 'Pause trading' : 'Resume trading' }}
        </button>
      </div>

      <div class="cms-grid bk-stats">
        <StatCard title="Accounts" :value="overview.accounts" :subtitle="`${overview.activeAccounts} active`" />
        <StatCard title="Working orders" :value="overview.openOrders" />
        <StatCard title="Orders today" :value="overview.ordersToday" :subtitle="overview.rejectedToday ? `${overview.rejectedToday} rejected` : undefined" />
        <StatCard title="Fills today" :value="overview.executionsToday" :subtitle="`${brokerageMoney(overview.tradedToday)} traded`" />
        <StatCard title="Open breaks" :value="overview.openBreaks" subtitle="Differences with the broker's record" />
      </div>

      <div class="bk-links">
        <NuxtLink v-for="l in links" :key="l.to" :to="l.to" class="cms-card bk-link">
          <div>
            <strong>{{ l.label }}</strong>
            <span class="cms-muted">{{ l.text }}</span>
          </div>
          <ArrowRight :size="16" />
        </NuxtLink>
      </div>
    </template>

    <AppModal :open="switchOpen" :title="overview?.tradingEnabled ? 'Pause trading?' : 'Resume trading?'" size="sm" :busy="switching" @close="switchOpen = false">
      <p class="cms-muted">
        <template v-if="overview?.tradingEnabled">
          Customers can't place new orders while trading is paused. Orders already working stay at the broker: they can
          still fill, and they can be cancelled. To stop one instrument from filling, halt it instead. The change is recorded in the audit trail.
        </template>
        <template v-else>Customers can place orders again. The change is recorded in the audit trail.</template>
      </p>
      <p v-if="switchError" class="cms-error">{{ switchError }}</p>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="switching" @click="switchOpen = false">Cancel</button>
        <button type="button" class="btn" :class="overview?.tradingEnabled ? 'btn-danger' : 'btn-primary'" :disabled="switching" @click="toggleTrading">
          {{ switching ? 'Saving…' : overview?.tradingEnabled ? 'Pause trading' : 'Resume trading' }}
        </button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.bk-switch { display: flex; flex-direction: row; align-items: center; justify-content: space-between; gap: 1rem; flex-wrap: wrap; }
.bk-switch-text { margin: 0.5rem 0 0; font-size: 0.875rem; }
.bk-links { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 17rem), 1fr)); gap: 0.75rem; }
.bk-link { display: flex; flex-direction: row; align-items: center; justify-content: space-between; gap: 0.75rem; text-decoration: none; color: inherit; }
.bk-link div { display: flex; flex-direction: column; gap: 0.25rem; min-width: 0; }
.bk-link span { font-size: 0.8125rem; }
.bk-link > svg { flex-shrink: 0; }
.bk-link:hover, .bk-link:focus-visible { border-color: var(--primary); }
</style>
