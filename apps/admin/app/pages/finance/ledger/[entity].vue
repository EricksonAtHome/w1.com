<script setup lang="ts">
import { Lock, Plus, RotateCcw, Search, Trash2, X } from 'lucide-vue-next';
import type {
  CmsData, LedgerAccount, LedgerAccountInput, LedgerAccountStatement, LedgerAccountType, LedgerCurrency, LedgerEntitySummary, LedgerEntry, LedgerEntryList, LedgerLine,
  LedgerPeriod, LedgerTrialBalance,
} from '@arabicdiraco/sdk';

const route = useRoute();
const router = useRouter();
const client = useArabicDiracoClient();
const entityKey = computed(() => String(route.params.entity));

const entity = ref<LedgerEntitySummary | null>(null);
const accounts = ref<LedgerAccount[]>([]);
const currencies = ref<LedgerCurrency[]>([]);
const loading = ref(true);
const error = ref('');
const notice = ref('');

useHead(() => ({ title: entity.value ? `Ledger · ${entity.value.name}` : 'General ledger' }));

type Tab = 'journal' | 'accounts' | 'periods' | 'trial';
const tabs: Tab[] = ['journal', 'accounts', 'periods', 'trial'];
const tabLabel: Record<Tab, string> = { journal: 'Journal', accounts: 'Accounts', periods: 'Periods', trial: 'Trial balance' };
const tab = ref<Tab>(tabs.includes(route.query.tab as Tab) ? (route.query.tab as Tab) : 'journal');
watch(tab, (t) => {
  router.replace({ query: { ...route.query, tab: t } });
  void loadTab();
});

const access = computed(() => entity.value?.access);
const fc = computed(() => entity.value?.functionalCurrency ?? '');
const money = (amount: string | null | undefined) => groupDigits(amount);

async function load() {
  loading.value = true;
  error.value = '';
  try {
    [entity.value, accounts.value] = await Promise.all([client.ledger.entity(entityKey.value), client.ledger.accounts(entityKey.value)]);
    try {
      currencies.value = (await client.ledger.currencies()).items.filter((c) => c.isActive);
    } catch {
      currencies.value = [];
    }
    await loadTab();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

async function refreshSummary() {
  try {
    entity.value = await client.ledger.entity(entityKey.value);
  } catch {
    /* keep the last summary */
  }
}

async function loadTab() {
  if (tab.value === 'journal') await loadEntries();
  else if (tab.value === 'periods') await loadPeriods();
  else if (tab.value === 'trial') await loadTrial();
  else if (tab.value === 'accounts') accounts.value = await client.ledger.accounts(entityKey.value).catch(() => accounts.value);
}

// ================================================================ journal

const entries = ref<LedgerEntryList | null>(null);
const entryFilter = reactive({ status: '' as '' | 'draft' | 'posted', search: '', page: 1 });
const entriesBusy = ref(false);

async function loadEntries() {
  entriesBusy.value = true;
  try {
    entries.value = await client.ledger.entries(entityKey.value, {
      status: entryFilter.status || undefined, search: entryFilter.search.trim() || undefined, page: entryFilter.page, pageSize: 25,
    });
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    entriesBusy.value = false;
  }
}
function goToPage(page: number) {
  entryFilter.page = page;
  void loadEntries();
}
watch(() => entryFilter.status, () => { entryFilter.page = 1; void loadEntries(); });
let searchTimer: ReturnType<typeof setTimeout> | undefined;
watch(() => entryFilter.search, () => {
  clearTimeout(searchTimer);
  searchTimer = setTimeout(() => { entryFilter.page = 1; void loadEntries(); }, 300);
});

// ---- entry detail ----
const entry = ref<LedgerEntry | null>(null);
const entryHasForeign = computed(() => !!entry.value?.lines.some((l) => l.currency !== entry.value?.functionalCurrency));
/** "1,000.00 USD at 0.9215 (source, date)" for a line in another currency; empty otherwise. */
function originalText(l: LedgerLine, functional: string): string {
  if (l.currency === functional) return '';
  const source = l.rateSource ? ` (${l.rateSource}${l.rateDate ? `, ${l.rateDate}` : ''})` : '';
  return `${money(l.debitMinor > 0 ? l.debit : l.credit)} ${l.currency} at ${l.exchangeRate}${source}`;
}
const entryBusy = ref(false);
const entryError = ref('');

async function openEntry(id: string) {
  entryError.value = '';
  try {
    entry.value = await client.ledger.entry(entityKey.value, id);
  } catch (err) {
    error.value = errorMessage(err);
  }
}

async function afterEntryChange(updated: LedgerEntry | null, message: string) {
  entry.value = updated;
  notice.value = message;
  await Promise.all([loadEntries(), refreshSummary()]);
}

async function post() {
  if (!entry.value) return;
  entryBusy.value = true;
  entryError.value = '';
  try {
    const posted = await client.ledger.post(entityKey.value, entry.value.id);
    await afterEntryChange(posted, `Entry ${posted.number} posted.`);
  } catch (err) {
    if (cmsErrorCode(err) === 'APPROVAL_REQUIRED') openAsk('ledger.post', 'Ask to post this entry');
    else entryError.value = errorMessage(err);
  } finally {
    entryBusy.value = false;
  }
}

const confirmDelete = ref(false);
async function deleteDraft() {
  if (!entry.value) return;
  entryBusy.value = true;
  try {
    await client.ledger.deleteEntry(entityKey.value, entry.value.id);
    confirmDelete.value = false;
    await afterEntryChange(null, 'Draft deleted.');
  } catch (err) {
    confirmDelete.value = false;
    entryError.value = errorMessage(err);
  } finally {
    entryBusy.value = false;
  }
}

// ---- reversal ----
const reversing = ref(false);
const reverseForm = reactive({ date: '', description: '' });
const reverseErrors = ref<Record<string, string>>({});
const reverseError = ref('');

function openReverse() {
  if (!entry.value) return;
  Object.assign(reverseForm, { date: todayInput(), description: `Reversal of entry ${entry.value.number}: ${entry.value.description}`.slice(0, 500) });
  reverseErrors.value = {};
  reverseError.value = '';
  reversing.value = true;
}

/** With the right to reverse: post it now. With only the right to ask: send the same dates for approval. */
function submitReverse() {
  if (entry.value?.access.canReverse) return reverse();
  reversing.value = false;
  openAsk('ledger.reverse', 'Ask to reverse this entry', { entryDate: reverseForm.date || null, description: reverseForm.description.trim() || null });
}

async function reverse() {
  if (!entry.value) return;
  entryBusy.value = true;
  reverseErrors.value = {};
  reverseError.value = '';
  try {
    const created = await client.ledger.reverse(entityKey.value, entry.value.id, { entryDate: reverseForm.date || null, description: reverseForm.description.trim() || null });
    reversing.value = false;
    await afterEntryChange(created, `Reversing entry ${created.number} posted.`);
  } catch (err) {
    if (cmsErrorCode(err) === 'APPROVAL_REQUIRED') {
      reversing.value = false;
      openAsk('ledger.reverse', 'Ask to reverse this entry', { entryDate: reverseForm.date || null, description: reverseForm.description.trim() || null });
    } else {
      reverseErrors.value = cmsFieldErrors(err);
      reverseError.value = errorMessage(err);
    }
  } finally {
    entryBusy.value = false;
  }
}

// ---- asking for approval ----
const asking = ref<{ operation: string; title: string; extra: CmsData } | null>(null);
const askReason = ref('');
const askError = ref('');
function openAsk(operation: string, title: string, extra: CmsData = {}) {
  asking.value = { operation, title, extra };
  askReason.value = '';
  askError.value = '';
}
async function sendAsk() {
  if (!asking.value || !entry.value) return;
  entryBusy.value = true;
  askError.value = '';
  try {
    await client.cms.requestApproval({
      operation: asking.value.operation,
      input: { entity: entityKey.value, entry: entry.value.id, ...asking.value.extra },
      reason: askReason.value.trim() || null,
    });
    asking.value = null;
    notice.value = 'Sent for approval. It is carried out as soon as someone else approves it.';
  } catch (err) {
    askError.value = errorMessage(err);
  } finally {
    entryBusy.value = false;
  }
}

const canAskPost = computed(() => !!entry.value && entry.value.status === 'draft' && entry.value.access.needsApproval.includes('publish'));
const canAskReverse = computed(() => !!entry.value && entry.value.status === 'posted' && entry.value.access.needsApproval.includes('publish'));

// ---- entry editor ----
interface LineForm { accountId: string; description: string; debit: string; credit: string; currency: string; exchangeRate: string; rateSource: string }
const editorOpen = ref(false);
const editingId = ref<string | null>(null);
const editor = reactive({ entryDate: '', description: '', reference: '', lines: [] as LineForm[] });
const editorErrors = ref<Record<string, string>>({});
const editorError = ref('');
const activeAccounts = computed(() => accounts.value.filter((a) => a.isActive));
const emptyLine = (): LineForm => ({ accountId: '', description: '', debit: '', credit: '', currency: '', exchangeRate: '', rateSource: '' });

function openEditor(e?: LedgerEntry) {
  editingId.value = e?.id ?? null;
  editor.entryDate = e?.entryDate ?? todayInput();
  editor.description = e?.description ?? '';
  editor.reference = e?.reference ?? '';
  editor.lines = e
    ? e.lines.map((l) => ({
        accountId: l.accountId, description: l.description ?? '', debit: l.debitMinor > 0 ? l.debit : '', credit: l.creditMinor > 0 ? l.credit : '',
        currency: l.currency === (accounts.value.find((a) => a.id === l.accountId)?.currency ?? fc.value) ? '' : l.currency,
        exchangeRate: l.currency === fc.value ? '' : l.exchangeRate, rateSource: l.rateSource ?? '',
      }))
    : [emptyLine(), emptyLine()];
  editorErrors.value = {};
  editorError.value = '';
  editorOpen.value = true;
}

/** The currency a line is in: chosen, else the account's fixed currency, else the functional currency (as the server decides). */
const lineCurrency = (l: LineForm) => l.currency || accounts.value.find((a) => a.id === l.accountId)?.currency || fc.value;
const needsRate = (l: LineForm) => !!l.accountId && lineCurrency(l) !== fc.value;
const lineError = (i: number, field: string) => editorErrors.value[`lines.${i}.${field}`];

async function saveEditor() {
  entryBusy.value = true;
  editorErrors.value = {};
  editorError.value = '';
  const body = {
    entryDate: editor.entryDate,
    description: editor.description.trim(),
    reference: editor.reference.trim() || null,
    lines: editor.lines.map((l) => ({
      accountId: l.accountId, description: l.description.trim() || null, debit: l.debit.trim() || null, credit: l.credit.trim() || null,
      currency: l.currency || null, exchangeRate: needsRate(l) ? l.exchangeRate.trim() || null : null,
      rateSource: needsRate(l) ? l.rateSource.trim() || null : null,
    })),
  };
  try {
    const saved = editingId.value
      ? await client.ledger.updateEntry(entityKey.value, editingId.value, body)
      : await client.ledger.createEntry(entityKey.value, body);
    editorOpen.value = false;
    await afterEntryChange(saved, saved.totals.balanced ? 'Draft saved. It balances and can be posted.' : `Draft saved. It is out of balance by ${saved.totals.difference} ${saved.functionalCurrency}.`);
  } catch (err) {
    editorErrors.value = cmsFieldErrors(err);
    editorError.value = errorMessage(err);
  } finally {
    entryBusy.value = false;
  }
}

// ================================================================ accounts

const accountOpen = ref(false);
const editingAccount = ref<LedgerAccount | null>(null);
const aform = reactive({ code: '', name: '', type: 'asset', currency: '', description: '', isActive: true });
const aErrors = ref<Record<string, string>>({});
const aError = ref('');
const accountBusy = ref(false);

function openAccount(a?: LedgerAccount) {
  editingAccount.value = a ?? null;
  Object.assign(aform, a
    ? { code: a.code, name: a.name, type: a.type, currency: a.currency ?? '', description: a.description ?? '', isActive: a.isActive }
    : { code: '', name: '', type: 'asset', currency: '', description: '', isActive: true });
  aErrors.value = {};
  aError.value = '';
  accountOpen.value = true;
}

async function saveAccount() {
  accountBusy.value = true;
  aErrors.value = {};
  aError.value = '';
  const body: LedgerAccountInput = {
    code: aform.code.trim(), name: aform.name.trim(), type: aform.type as LedgerAccountType, currency: aform.currency || '',
    description: aform.description.trim() || null, isActive: aform.isActive,
  };
  try {
    if (editingAccount.value) await client.ledger.updateAccount(entityKey.value, editingAccount.value.id, body);
    else await client.ledger.createAccount(entityKey.value, body);
    accountOpen.value = false;
    accounts.value = await client.ledger.accounts(entityKey.value);
    notice.value = 'Account saved.';
    void refreshSummary();
  } catch (err) {
    aErrors.value = cmsFieldErrors(err);
    aError.value = errorMessage(err);
  } finally {
    accountBusy.value = false;
  }
}

async function starterChart() {
  accountBusy.value = true;
  try {
    accounts.value = await client.ledger.createStarterChart(entityKey.value);
    notice.value = `${accounts.value.length} accounts created. Add or rename accounts as you need.`;
    void refreshSummary();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    accountBusy.value = false;
  }
}

// ---- statement ----
const statement = ref<LedgerAccountStatement | null>(null);
const statementFor = ref<LedgerAccount | null>(null);
const statementRange = reactive({ from: '', to: '' });
const statementError = ref('');

async function openStatement(a: LedgerAccount) {
  statementFor.value = a;
  statement.value = null;
  statementError.value = '';
  await loadStatement();
}
async function loadStatement() {
  if (!statementFor.value) return;
  try {
    statement.value = await client.ledger.statement(entityKey.value, statementFor.value.id, statementRange.from || undefined, statementRange.to || undefined);
    statementError.value = '';
  } catch (err) {
    statementError.value = errorMessage(err);
  }
}

// ================================================================ periods

const periods = ref<LedgerPeriod[]>([]);
const periodBusy = ref<string | null>(null);
const periodError = ref('');
const lockConfirm = ref<LedgerPeriod | null>(null);
const newPeriod = reactive({ year: new Date().getFullYear(), month: new Date().getMonth() + 1 });

async function loadPeriods() {
  try {
    periods.value = await client.ledger.periods(entityKey.value);
  } catch (err) {
    periodError.value = errorMessage(err);
  }
}

async function setPeriod(p: LedgerPeriod, status: 'open' | 'closed' | 'locked') {
  periodBusy.value = p.id;
  periodError.value = '';
  try {
    await client.ledger.setPeriodStatus(entityKey.value, p.id, status);
    notice.value = `${periodLabel(p.year, p.month)} is now ${status}.`;
    lockConfirm.value = null;
    await loadPeriods();
  } catch (err) {
    lockConfirm.value = null;
    periodError.value = errorMessage(err);
  } finally {
    periodBusy.value = null;
  }
}

async function openPeriod() {
  periodBusy.value = 'new';
  periodError.value = '';
  try {
    await client.ledger.openPeriod(entityKey.value, Number(newPeriod.year), Number(newPeriod.month));
    await loadPeriods();
  } catch (err) {
    periodError.value = errorMessage(err);
  } finally {
    periodBusy.value = null;
  }
}

// ================================================================ trial balance

const trial = ref<LedgerTrialBalance | null>(null);
const trialRange = reactive({ from: '', to: '' });
const trialError = ref('');
async function loadTrial() {
  trialError.value = '';
  try {
    trial.value = await client.ledger.trialBalance(entityKey.value, trialRange.from || undefined, trialRange.to || undefined);
  } catch (err) {
    trialError.value = errorMessage(err);
  }
}

const entryStatusText = (e: { status: string; reversalOfId?: string | null; reversed?: boolean }) =>
  e.status === 'draft' ? 'Draft' : e.reversalOfId ? 'Reversal' : e.reversed ? 'Reversed' : 'Posted';
const entryStatusBadge = (e: { status: string; reversalOfId?: string | null; reversed?: boolean }) =>
  e.status === 'draft' ? 'changed' : e.reversed ? 'archived' : 'published';

onMounted(load);
</script>

<template>
  <div class="cms-page">
    <div class="cms-crumbs"><NuxtLink to="/finance/ledger">General ledger</NuxtLink><span>/</span></div>

    <p v-if="loading" class="cms-muted">Loading…</p>
    <p v-else-if="!entity" class="cms-error">{{ error || 'This ledger was not found.' }}</p>

    <template v-else>
      <div class="cms-head">
        <div>
          <h1 class="cms-title">{{ entity.name }}</h1>
          <p class="cms-desc">
            Books in <span class="cms-mono">{{ entity.functionalCurrency }}</span> · {{ entity.accountCount }} accounts · {{ entity.postedCount }} posted entries
            <template v-if="entity.draftCount"> · {{ entity.draftCount }} {{ entity.draftCount === 1 ? 'draft' : 'drafts' }}</template>
          </p>
        </div>
        <div class="cms-actions">
          <button v-if="access?.canCreate && accounts.length" type="button" class="btn btn-primary" @click="openEditor()"><Plus :size="16" /> New entry</button>
        </div>
      </div>

      <p v-if="error" class="cms-error">{{ error }}</p>
      <p v-if="notice" class="cms-success">{{ notice }}</p>
      <div v-if="access?.postNeedsApproval" class="cms-warning"><span>Your postings and reversals go to someone else for approval.</span></div>

      <div class="cms-tabs" role="tablist" aria-label="Ledger sections">
        <button v-for="t in tabs" :key="t" type="button" role="tab" class="cms-tab" :class="{ active: tab === t }" :aria-selected="tab === t" @click="tab = t">
          {{ tabLabel[t] }}
        </button>
      </div>

      <!-- Journal -->
      <section v-if="tab === 'journal'" class="cms-page" style="gap: 0.75rem">
        <div v-if="!accounts.length" class="cms-card cms-empty">
          <strong>No accounts yet</strong>
          <span>Entries are booked on accounts. Start from the starter chart or add your own on the Accounts tab.</span>
          <button type="button" class="btn btn-secondary" @click="tab = 'accounts'">Accounts</button>
        </div>
        <template v-else>
          <div class="cms-toolbar">
            <div class="lg-search">
              <Search :size="15" />
              <input v-model="entryFilter.search" class="form-input search-input" type="search" placeholder="Search description or reference" aria-label="Search entries" />
            </div>
            <select v-model="entryFilter.status" class="form-input cms-select lg-status" aria-label="Status">
              <option value="">All entries</option>
              <option value="draft">Drafts</option>
              <option value="posted">Posted</option>
            </select>
          </div>
          <p v-if="entriesBusy && !entries" class="cms-muted">Loading entries…</p>
          <div class="cms-table-wrap" :aria-busy="entriesBusy">
            <table class="cms-table lg-table">
              <thead><tr><th>No.</th><th>Date</th><th>Description</th><th>Reference</th><th class="lg-num">Total ({{ fc }})</th><th>Status</th></tr></thead>
              <tbody>
                <tr v-for="e in entries?.items ?? []" :key="e.id" class="lg-click" tabindex="0" @click="openEntry(e.id)" @keydown.enter="openEntry(e.id)">
                  <td class="cms-mono">{{ e.number ?? '—' }}</td>
                  <td>{{ e.entryDate }}</td>
                  <td class="lg-desc">{{ e.description }}</td>
                  <td class="cms-mono">{{ e.reference ?? '' }}</td>
                  <td class="lg-num cms-mono">{{ money(e.total) }}</td>
                  <td>
                    <span class="cms-badge" :class="entryStatusBadge(e)">{{ entryStatusText(e) }}</span>
                    <span v-if="e.status === 'draft' && !e.balanced" class="cms-badge danger">Out of balance</span>
                  </td>
                </tr>
                <tr v-if="entries && !entries.items.length"><td colspan="6" class="cms-muted">No entries{{ entryFilter.search || entryFilter.status ? ' match' : ' yet' }}.</td></tr>
              </tbody>
            </table>
          </div>
          <Pagination v-if="entries && entries.total > entries.pageSize" :page="entries.page" :page-size="entries.pageSize" :total-count="entries.total"
                      @change="goToPage" />
        </template>
      </section>

      <!-- Accounts -->
      <section v-else-if="tab === 'accounts'" class="cms-page" style="gap: 0.75rem">
        <div v-if="!accounts.length" class="cms-card cms-empty">
          <strong>No accounts yet</strong>
          <span>The starter chart has 19 common accounts (cash, receivables, payables, capital, revenue, expenses). You can change it afterwards.</span>
          <div v-if="access?.canManage" class="cms-actions">
            <button type="button" class="btn btn-primary" :disabled="accountBusy" @click="starterChart">Use the starter chart</button>
            <button type="button" class="btn btn-secondary" @click="openAccount()"><Plus :size="16" /> Add account</button>
          </div>
          <span v-else class="cms-hint">Someone who manages this ledger sets up the accounts.</span>
        </div>
        <template v-else>
          <div v-if="access?.canManage" class="cms-toolbar"><button type="button" class="btn btn-secondary btn-sm" @click="openAccount()"><Plus :size="14" /> Add account</button></div>
          <div class="cms-table-wrap">
            <table class="cms-table lg-table">
              <thead><tr><th>Code</th><th>Name</th><th>Type</th><th>Currency</th><th>Status</th><th /></tr></thead>
              <tbody>
                <tr v-for="a in accounts" :key="a.id" :class="{ 'lg-off': !a.isActive }">
                  <td class="cms-mono">{{ a.code }}</td>
                  <td>{{ a.name }}</td>
                  <td>{{ ledgerAccountTypeLabel[a.type] ?? a.type }}</td>
                  <td class="cms-mono">{{ a.currency ?? 'Any' }}</td>
                  <td><span class="cms-badge" :class="a.isActive ? 'published' : 'archived'">{{ a.isActive ? 'Active' : 'Inactive' }}</span></td>
                  <td class="lg-right">
                    <button type="button" class="btn btn-ghost btn-sm" @click="openStatement(a)">Statement</button>
                    <button v-if="access?.canManage" type="button" class="btn btn-ghost btn-sm" @click="openAccount(a)">Edit</button>
                  </td>
                </tr>
              </tbody>
            </table>
          </div>
        </template>
      </section>

      <!-- Periods -->
      <section v-else-if="tab === 'periods'" class="cms-page" style="gap: 0.75rem">
        <p class="cms-muted">
          A period opens when its first entry posts. Close a month once it is complete (no drafts left); a manager can
          reopen it, or lock it for good.
        </p>
        <p v-if="periodError" class="cms-error">{{ periodError }}</p>
        <div class="cms-table-wrap">
          <table class="cms-table lg-table">
            <thead><tr><th>Period</th><th>Status</th><th class="lg-num">Posted</th><th class="lg-num">Drafts</th><th>Closed</th><th /></tr></thead>
            <tbody>
              <tr v-for="p in periods" :key="p.id">
                <td>{{ periodLabel(p.year, p.month) }}</td>
                <td><span class="cms-badge" :class="ledgerPeriodBadge(p.status)"><Lock v-if="p.status === 'locked'" :size="12" /> {{ p.status }}</span></td>
                <td class="lg-num">{{ p.postedCount }}</td>
                <td class="lg-num">{{ p.draftCount }}</td>
                <td>{{ p.closedAtUtc ? cmsDate(p.closedAtUtc) : '' }}</td>
                <td class="lg-right">
                  <button v-if="p.status === 'open' && access?.canUpdate" type="button" class="btn btn-ghost btn-sm" :disabled="!!periodBusy" @click="setPeriod(p, 'closed')">Close</button>
                  <button v-if="p.status === 'closed' && access?.canManage" type="button" class="btn btn-ghost btn-sm" :disabled="!!periodBusy" @click="setPeriod(p, 'open')">Reopen</button>
                  <button v-if="p.status === 'closed' && access?.canManage" type="button" class="btn btn-ghost btn-sm" :disabled="!!periodBusy" @click="lockConfirm = p">Lock…</button>
                </td>
              </tr>
              <tr v-if="!periods.length"><td colspan="6" class="cms-muted">No periods yet.</td></tr>
            </tbody>
          </table>
        </div>
        <form v-if="access?.canUpdate" class="cms-toolbar" @submit.prevent="openPeriod">
          <label class="cms-label" for="lg-np-month">Open a period ahead of time</label>
          <select id="lg-np-month" v-model.number="newPeriod.month" class="form-input cms-select lg-status">
            <option v-for="(m, i) in monthNames" :key="m" :value="i + 1">{{ m }}</option>
          </select>
          <input v-model.number="newPeriod.year" type="number" min="2000" max="2100" class="form-input lg-year" aria-label="Year" />
          <button type="submit" class="btn btn-secondary btn-sm" :disabled="periodBusy === 'new'">Open</button>
        </form>
      </section>

      <!-- Trial balance -->
      <section v-else class="cms-page" style="gap: 0.75rem">
        <form class="cms-toolbar" @submit.prevent="loadTrial">
          <label class="cms-label" for="lg-tb-from">From</label>
          <input id="lg-tb-from" v-model="trialRange.from" type="date" class="form-input lg-date" />
          <label class="cms-label" for="lg-tb-to">To</label>
          <input id="lg-tb-to" v-model="trialRange.to" type="date" class="form-input lg-date" />
          <button type="submit" class="btn btn-secondary btn-sm">Show</button>
        </form>
        <p v-if="trialError" class="cms-error">{{ trialError }}</p>
        <template v-if="trial">
          <p class="cms-muted">
            {{ trial.from ? `${trial.from} to ${trial.to}` : `Up to ${trial.to}` }} · {{ trial.entryCount }} posted entries · amounts in {{ trial.functionalCurrency }}
            <span class="cms-badge" :class="trial.balanced ? 'published' : 'danger'">{{ trial.balanced ? 'Debits equal credits' : 'Out of balance' }}</span>
          </p>
          <div class="cms-table-wrap">
            <table class="cms-table lg-table">
              <thead><tr><th>Code</th><th>Account</th><th>Type</th><th class="lg-num">Debit</th><th class="lg-num">Credit</th><th class="lg-num">Balance</th></tr></thead>
              <tbody>
                <tr v-for="r in trial.rows" :key="r.accountId">
                  <td class="cms-mono">{{ r.code }}</td>
                  <td>{{ r.name }}</td>
                  <td>{{ ledgerAccountTypeLabel[r.type] ?? r.type }}</td>
                  <td class="lg-num cms-mono">{{ money(r.debit) }}</td>
                  <td class="lg-num cms-mono">{{ money(r.credit) }}</td>
                  <td class="lg-num cms-mono">{{ money(r.balance) }}</td>
                </tr>
                <tr v-if="!trial.rows.length"><td colspan="6" class="cms-muted">Nothing posted in this range.</td></tr>
              </tbody>
              <tfoot v-if="trial.rows.length">
                <tr><td colspan="3"><strong>Total</strong></td><td class="lg-num cms-mono"><strong>{{ money(trial.totalDebit) }}</strong></td><td class="lg-num cms-mono"><strong>{{ money(trial.totalCredit) }}</strong></td><td /></tr>
              </tfoot>
            </table>
          </div>
        </template>
      </section>
    </template>

    <!-- Entry detail -->
    <AppModal :open="!!entry" :title="entry ? (entry.number ? `Entry ${entry.number}` : 'Draft entry') : ''" :description="entry?.description" size="lg" :busy="entryBusy" @close="entry = null">
      <template v-if="entry">
        <div class="cms-chips lg-meta">
          <span class="cms-badge" :class="entryStatusBadge({ status: entry.status, reversalOfId: entry.reversalOfId, reversed: !!entry.reversedById })">
            {{ entryStatusText({ status: entry.status, reversalOfId: entry.reversalOfId, reversed: !!entry.reversedById }) }}
          </span>
          <span class="cms-badge">{{ entry.entryDate }}</span>
          <span v-if="entry.periodLabel" class="cms-badge">Period {{ entry.periodLabel }}</span>
          <span v-if="entry.reference" class="cms-badge cms-mono">{{ entry.reference }}</span>
          <span v-if="entry.reversalOfNumber" class="cms-badge">Reverses entry {{ entry.reversalOfNumber }}</span>
          <span v-if="entry.reversedByNumber" class="cms-badge archived">Reversed by entry {{ entry.reversedByNumber }}</span>
        </div>
        <div class="cms-table-wrap">
          <table class="cms-table lg-table">
            <thead><tr><th>Account</th><th class="lg-num">Debit</th><th class="lg-num">Credit</th><th v-if="entryHasForeign" class="lg-orig">Original amount</th></tr></thead>
            <tbody>
              <tr v-for="l in entry.lines" :key="l.lineNumber">
                <td class="lg-desc"><span class="cms-mono">{{ l.accountCode }}</span> {{ l.accountName }}<span v-if="l.description" class="cms-hint lg-block">{{ l.description }}</span><span v-if="originalText(l, entry.functionalCurrency)" class="cms-hint lg-orig-inline">{{ originalText(l, entry.functionalCurrency) }}</span></td>
                <td class="lg-num cms-mono">{{ money(l.functionalDebit) }}</td>
                <td class="lg-num cms-mono">{{ money(l.functionalCredit) }}</td>
                <td v-if="entryHasForeign" class="cms-hint lg-orig">{{ originalText(l, entry.functionalCurrency) }}</td>
              </tr>
            </tbody>
            <tfoot>
              <tr>
                <td><strong>Total ({{ entry.functionalCurrency }})</strong></td>
                <td class="lg-num cms-mono"><strong>{{ money(entry.totals.debit) }}</strong></td>
                <td class="lg-num cms-mono"><strong>{{ money(entry.totals.credit) }}</strong></td>
                <td v-if="entryHasForeign" class="lg-orig" />
              </tr>
            </tfoot>
          </table>
        </div>
        <p class="cms-hint lg-entry-foot">
          <span class="cms-badge" :class="entry.totals.balanced ? 'published' : 'danger'">{{ entry.totals.balanced ? 'Balanced' : `Out of balance by ${money(entry.totals.difference)} ${entry.functionalCurrency}` }}</span>
          <span v-if="entry.postedAtUtc">Posted {{ cmsDate(entry.postedAtUtc) }}.</span>
        </p>
        <p v-if="entryError" class="cms-error">{{ entryError }}</p>
      </template>
      <template #footer>
        <template v-if="entry">
          <button v-if="entry.access.canEdit" type="button" class="btn btn-ghost lg-left" :disabled="entryBusy" @click="confirmDelete = true"><Trash2 :size="15" /> Delete draft</button>
          <button v-if="entry.access.canEdit" type="button" class="btn btn-secondary" :disabled="entryBusy" @click="openEditor(entry); entry = null">Edit</button>
          <button v-if="entry.access.canPost" type="button" class="btn btn-primary" :disabled="entryBusy || !entry.totals.balanced" @click="post">{{ entryBusy ? 'Posting…' : 'Post' }}</button>
          <button v-else-if="canAskPost" type="button" class="btn btn-primary" :disabled="entryBusy || !entry.totals.balanced" @click="openAsk('ledger.post', 'Ask to post this entry')">Ask to post</button>
          <button v-if="entry.access.canReverse" type="button" class="btn btn-secondary" :disabled="entryBusy" @click="openReverse"><RotateCcw :size="15" /> Reverse…</button>
          <button v-else-if="canAskReverse" type="button" class="btn btn-secondary" :disabled="entryBusy" @click="openReverse"><RotateCcw :size="15" /> Ask to reverse…</button>
          <button type="button" class="btn btn-secondary" @click="entry = null">Close</button>
        </template>
      </template>
    </AppModal>

    <!-- Entry editor -->
    <AppModal :open="editorOpen" :title="editingId ? 'Edit draft' : 'New entry'"
              :description="`Saved as a draft. Amounts in ${fc} unless you choose another currency; the server works out the totals.`" size="lg" :busy="entryBusy" @close="editorOpen = false">
      <form id="lg-editor" class="cms-form" @submit.prevent="saveEditor">
        <div class="cms-field w-third" :class="{ 'has-error': editorErrors.entryDate }">
          <label class="cms-label" for="lg-e-date">Date<span class="req">*</span></label>
          <input id="lg-e-date" v-model="editor.entryDate" type="date" class="form-input" />
          <span v-if="editorErrors.entryDate" class="cms-field-error">{{ editorErrors.entryDate }}</span>
        </div>
        <div class="cms-field w-third" :class="{ 'has-error': editorErrors.reference }">
          <label class="cms-label" for="lg-e-ref">Reference</label>
          <input id="lg-e-ref" v-model="editor.reference" class="form-input cms-mono" placeholder="INV-1042" />
          <span v-if="editorErrors.reference" class="cms-field-error">{{ editorErrors.reference }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': editorErrors.description }">
          <label class="cms-label" for="lg-e-desc">Description<span class="req">*</span></label>
          <input id="lg-e-desc" v-model="editor.description" class="form-input" placeholder="Office rent for March" />
          <span v-if="editorErrors.description" class="cms-field-error">{{ editorErrors.description }}</span>
        </div>

        <div class="w-full lg-lines">
          <span class="cms-label">Lines</span>
          <span v-if="editorErrors.lines" class="cms-field-error">{{ editorErrors.lines }}</span>
          <div v-for="(l, i) in editor.lines" :key="i" class="lg-line">
            <div class="cms-field lg-line-account" :class="{ 'has-error': lineError(i, 'accountId') }">
              <label class="cms-label" :for="`lg-l-acc-${i}`">Account</label>
              <select :id="`lg-l-acc-${i}`" v-model="l.accountId" class="form-input cms-select">
                <option value="" disabled>Choose…</option>
                <option v-for="a in activeAccounts" :key="a.id" :value="a.id">{{ a.code }} · {{ a.name }}{{ a.currency ? ` (${a.currency})` : '' }}</option>
              </select>
              <span v-if="lineError(i, 'accountId')" class="cms-field-error">{{ lineError(i, 'accountId') }}</span>
            </div>
            <div class="cms-field lg-line-amount" :class="{ 'has-error': lineError(i, 'debit') }">
              <label class="cms-label" :for="`lg-l-dr-${i}`">Debit</label>
              <input :id="`lg-l-dr-${i}`" v-model="l.debit" class="form-input cms-mono lg-num" inputmode="decimal" placeholder="0.00" :disabled="!!l.credit.trim()" />
              <span v-if="lineError(i, 'debit')" class="cms-field-error">{{ lineError(i, 'debit') }}</span>
            </div>
            <div class="cms-field lg-line-amount" :class="{ 'has-error': lineError(i, 'credit') }">
              <label class="cms-label" :for="`lg-l-cr-${i}`">Credit</label>
              <input :id="`lg-l-cr-${i}`" v-model="l.credit" class="form-input cms-mono lg-num" inputmode="decimal" placeholder="0.00" :disabled="!!l.debit.trim()" />
              <span v-if="lineError(i, 'credit')" class="cms-field-error">{{ lineError(i, 'credit') }}</span>
            </div>
            <div class="cms-field lg-line-cur" :class="{ 'has-error': lineError(i, 'currency') }">
              <label class="cms-label" :for="`lg-l-cur-${i}`">Currency</label>
              <select :id="`lg-l-cur-${i}`" v-model="l.currency" class="form-input cms-select">
                <option value="">{{ lineCurrency({ ...l, currency: '' }) }}</option>
                <option v-for="c in currencies.filter((x) => x.code !== lineCurrency({ ...l, currency: '' }))" :key="c.code" :value="c.code">{{ c.code }}</option>
              </select>
              <span v-if="lineError(i, 'currency')" class="cms-field-error">{{ lineError(i, 'currency') }}</span>
            </div>
            <button type="button" class="cms-icon-btn lg-line-remove" :aria-label="`Remove line ${i + 1}`" :disabled="editor.lines.length <= 2" @click="editor.lines.splice(i, 1)"><X :size="15" /></button>
            <template v-if="needsRate(l)">
              <div class="cms-field lg-line-rate" :class="{ 'has-error': lineError(i, 'exchangeRate') }">
                <label class="cms-label" :for="`lg-l-rate-${i}`">{{ fc }} per 1 {{ lineCurrency(l) }}</label>
                <input :id="`lg-l-rate-${i}`" v-model="l.exchangeRate" class="form-input cms-mono" inputmode="decimal" placeholder="3.6725" />
                <span v-if="lineError(i, 'exchangeRate')" class="cms-field-error">{{ lineError(i, 'exchangeRate') }}</span>
              </div>
              <div class="cms-field lg-line-source" :class="{ 'has-error': lineError(i, 'rateSource') }">
                <label class="cms-label" :for="`lg-l-src-${i}`">Rate source</label>
                <input :id="`lg-l-src-${i}`" v-model="l.rateSource" class="form-input" placeholder="Central bank, bank statement…" />
                <span v-if="lineError(i, 'rateSource')" class="cms-field-error">{{ lineError(i, 'rateSource') }}</span>
              </div>
            </template>
            <div class="cms-field lg-line-note">
              <input :id="`lg-l-note-${i}`" v-model="l.description" class="form-input" placeholder="Note for this line (optional)" :aria-label="`Note for line ${i + 1}`" />
            </div>
          </div>
          <button type="button" class="btn btn-ghost btn-sm lg-add-line" @click="editor.lines.push(emptyLine())"><Plus :size="14" /> Add line</button>
        </div>
        <p v-if="editorError && !Object.keys(editorErrors).length" class="cms-error w-full">{{ editorError }}</p>
        <p v-else-if="Object.keys(editorErrors).length" class="cms-error w-full">Check the marked fields.</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="entryBusy" @click="editorOpen = false">Cancel</button>
        <button type="submit" form="lg-editor" class="btn btn-primary" :disabled="entryBusy || !editor.description.trim() || !editor.entryDate">{{ entryBusy ? 'Saving…' : 'Save draft' }}</button>
      </template>
    </AppModal>

    <!-- Reverse -->
    <AppModal :open="reversing" title="Reverse this entry" description="A new entry with debits and credits swapped is posted; the original stays unchanged." size="sm" :busy="entryBusy" @close="reversing = false">
      <form id="lg-reverse" class="cms-form" @submit.prevent="submitReverse">
        <div class="cms-field w-full" :class="{ 'has-error': reverseErrors.entryDate }">
          <label class="cms-label" for="lg-r-date">Date of the reversal</label>
          <input id="lg-r-date" v-model="reverseForm.date" type="date" class="form-input" />
          <span class="cms-hint">It must fall in an open period.</span>
          <span v-if="reverseErrors.entryDate" class="cms-field-error">{{ reverseErrors.entryDate }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': reverseErrors.description }">
          <label class="cms-label" for="lg-r-desc">Description</label>
          <input id="lg-r-desc" v-model="reverseForm.description" class="form-input" maxlength="500" />
          <span v-if="reverseErrors.description" class="cms-field-error">{{ reverseErrors.description }}</span>
        </div>
        <p v-if="reverseError && !Object.keys(reverseErrors).length" class="cms-error w-full">{{ reverseError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="entryBusy" @click="reversing = false">Cancel</button>
        <button type="submit" form="lg-reverse" class="btn btn-primary" :disabled="entryBusy">{{ entry?.access.canReverse ? 'Post reversal' : 'Continue' }}</button>
      </template>
    </AppModal>

    <!-- Ask for approval -->
    <AppModal :open="!!asking" :title="asking?.title ?? ''" description="Someone else who may post on this ledger approves it; then it is carried out in your name." size="sm" :busy="entryBusy" @close="asking = null">
      <form id="lg-ask" class="cms-form" @submit.prevent="sendAsk">
        <div class="cms-field w-full">
          <label class="cms-label" for="lg-ask-reason">Reason</label>
          <textarea id="lg-ask-reason" v-model="askReason" class="form-input" rows="3" maxlength="1000" placeholder="Month-end invoices" />
        </div>
        <p v-if="askError" class="cms-error w-full">{{ askError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" @click="asking = null">Cancel</button>
        <button type="submit" form="lg-ask" class="btn btn-primary" :disabled="entryBusy">Send for approval</button>
      </template>
    </AppModal>

    <!-- Delete draft -->
    <AppModal :open="confirmDelete" title="Delete this draft?" description="Drafts were never posted, so nothing in the books changes. The audit trail keeps a record." size="sm" :busy="entryBusy" @close="confirmDelete = false">
      <template #footer>
        <button type="button" class="btn btn-secondary" @click="confirmDelete = false">Cancel</button>
        <button type="button" class="btn btn-danger" :disabled="entryBusy" @click="deleteDraft">Delete</button>
      </template>
    </AppModal>

    <!-- Lock period -->
    <AppModal :open="!!lockConfirm" :title="lockConfirm ? `Lock ${periodLabel(lockConfirm.year, lockConfirm.month)}?` : ''"
              description="A locked month can never be opened again. Nothing can be posted into it, not even a reversal; corrections go into a later open month."
              size="sm" :busy="!!periodBusy" @close="lockConfirm = null">
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="!!periodBusy" @click="lockConfirm = null">Cancel</button>
        <button type="button" class="btn btn-danger" :disabled="!!periodBusy" @click="lockConfirm && setPeriod(lockConfirm, 'locked')">
          {{ periodBusy ? 'Locking…' : 'Lock for good' }}
        </button>
      </template>
    </AppModal>

    <!-- Account -->
    <AppModal :open="accountOpen" :title="editingAccount ? `Edit ${editingAccount.code}` : 'Add account'" size="sm" :busy="accountBusy" @close="accountOpen = false">
      <form id="lg-account" class="cms-form" @submit.prevent="saveAccount">
        <div class="cms-field w-half" :class="{ 'has-error': aErrors.code }">
          <label class="cms-label" for="lg-a-code">Code<span class="req">*</span></label>
          <input id="lg-a-code" v-model="aform.code" class="form-input cms-mono" placeholder="1010" :disabled="editingAccount?.hasEntries" />
          <span v-if="aErrors.code" class="cms-field-error">{{ aErrors.code }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': aErrors.type }">
          <label class="cms-label" for="lg-a-type">Type</label>
          <select id="lg-a-type" v-model="aform.type" class="form-input cms-select" :disabled="editingAccount?.hasEntries">
            <option v-for="(label, t) in ledgerAccountTypeLabel" :key="t" :value="t">{{ label }}</option>
          </select>
          <span v-if="aErrors.type" class="cms-field-error">{{ aErrors.type }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': aErrors.name }">
          <label class="cms-label" for="lg-a-name">Name<span class="req">*</span></label>
          <input id="lg-a-name" v-model="aform.name" class="form-input" placeholder="Bank USD" />
          <span v-if="aErrors.name" class="cms-field-error">{{ aErrors.name }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': aErrors.currency }">
          <label class="cms-label" for="lg-a-cur">Only in currency</label>
          <select id="lg-a-cur" v-model="aform.currency" class="form-input cms-select" :disabled="editingAccount?.hasEntries">
            <option value="">Any currency</option>
            <option v-for="c in currencies" :key="c.code" :value="c.code">{{ c.code }} · {{ c.name }}</option>
          </select>
          <span class="cms-hint">For a bank account in one currency, such as a USD account.</span>
          <span v-if="aErrors.currency" class="cms-field-error">{{ aErrors.currency }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': aErrors.description }">
          <label class="cms-label" for="lg-a-desc">Description</label>
          <input id="lg-a-desc" v-model="aform.description" class="form-input" />
          <span v-if="aErrors.description" class="cms-field-error">{{ aErrors.description }}</span>
        </div>
        <label v-if="editingAccount" class="cms-check-row w-full"><input v-model="aform.isActive" type="checkbox" /> Active (inactive accounts can't take new lines)</label>
        <p v-if="editingAccount?.hasEntries" class="cms-hint w-full">Code, type and currency are fixed because the account has entries.</p>
        <p v-if="aError && !Object.keys(aErrors).length" class="cms-error w-full">{{ aError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="accountBusy" @click="accountOpen = false">Cancel</button>
        <button type="submit" form="lg-account" class="btn btn-primary" :disabled="accountBusy || !aform.code.trim() || !aform.name.trim()">Save</button>
      </template>
    </AppModal>

    <!-- Statement -->
    <AppModal :open="!!statementFor" :title="statementFor ? `${statementFor.code} · ${statementFor.name}` : ''" description="Posted lines with a running balance in the functional currency." size="lg" @close="statementFor = null">
      <form class="cms-toolbar lg-meta" @submit.prevent="loadStatement">
        <label class="cms-label" for="lg-s-from">From</label>
        <input id="lg-s-from" v-model="statementRange.from" type="date" class="form-input lg-date" />
        <label class="cms-label" for="lg-s-to">To</label>
        <input id="lg-s-to" v-model="statementRange.to" type="date" class="form-input lg-date" />
        <button type="submit" class="btn btn-secondary btn-sm">Show</button>
      </form>
      <p v-if="statementError" class="cms-error">{{ statementError }}</p>
      <template v-if="statement">
        <div class="cms-table-wrap">
          <table class="cms-table lg-table">
            <thead><tr><th>Date</th><th>No.</th><th>Description</th><th class="lg-num">Debit</th><th class="lg-num">Credit</th><th class="lg-num">Balance</th></tr></thead>
            <tbody>
              <tr><td colspan="5" class="cms-muted">Opening balance</td><td class="lg-num cms-mono">{{ money(statement.opening) }}</td></tr>
              <tr v-for="l in statement.lines" :key="`${l.entryId}-${l.balanceMinor}-${l.debit}-${l.credit}`">
                <td>{{ l.entryDate }}</td>
                <td class="cms-mono">{{ l.number }}</td>
                <td class="lg-desc">{{ l.lineDescription || l.description }}<span v-if="l.currency !== statement.functionalCurrency" class="cms-hint lg-block">Original: {{ money(l.originalAmount) }} {{ l.currency }}</span></td>
                <td class="lg-num cms-mono">{{ money(l.debit) }}</td>
                <td class="lg-num cms-mono">{{ money(l.credit) }}</td>
                <td class="lg-num cms-mono">{{ money(l.balance) }}</td>
              </tr>
            </tbody>
            <tfoot><tr><td colspan="5"><strong>Closing balance ({{ statement.functionalCurrency }})</strong></td><td class="lg-num cms-mono"><strong>{{ money(statement.closing) }}</strong></td></tr></tfoot>
          </table>
        </div>
        <p v-if="statement.truncated" class="cms-warning"><span>Only the first lines are shown. Choose a shorter date range.</span></p>
      </template>
      <template #footer>
        <button type="button" class="btn btn-secondary" @click="statementFor = null">Close</button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.lg-table td.lg-num, .lg-table th.lg-num, input.lg-num { text-align: right; }
.lg-right { text-align: right; white-space: nowrap; }
.lg-desc { white-space: normal; max-width: 28rem; min-width: 11rem; overflow-wrap: break-word; }
.lg-orig-inline { display: none; }
.lg-table td.lg-orig { white-space: normal; overflow: visible; text-overflow: clip; min-width: 14rem; max-width: 22rem; overflow-wrap: break-word; }
.lg-entry-foot { display: flex; flex-wrap: wrap; gap: 0.5rem; align-items: center; }
.lg-block { display: block; }
.lg-click { cursor: pointer; }
.lg-off { opacity: 0.6; }
.lg-meta { margin-bottom: 0.75rem; }
.lg-search { position: relative; display: flex; align-items: center; flex: 1 1 16rem; max-width: 22rem; }
.lg-search svg { position: absolute; left: 0.75rem; color: var(--muted-foreground); pointer-events: none; }
.lg-search input { padding-left: 2.25rem; width: 100%; max-width: none; }
.lg-status { width: auto; min-width: 9rem; }
.lg-year { width: 6rem; }
.lg-date { width: auto; }
.lg-left { margin-right: auto; }
.lg-lines { display: flex; flex-direction: column; gap: 0.75rem; }
.lg-line {
  display: grid; grid-template-columns: minmax(0, 2.4fr) minmax(0, 1fr) minmax(0, 1fr) minmax(0, 0.8fr) auto; gap: 0.5rem 0.625rem;
  align-items: start; padding: 0.75rem; border-radius: var(--radius-md); background: var(--muted);
}
.lg-line-remove { margin-top: 1.5rem; }
.lg-line-rate { grid-column: 1 / span 1; }
.lg-line-source { grid-column: 2 / span 3; }
.lg-line-note { grid-column: 1 / -1; }
.lg-add-line { align-self: flex-start; }
.lg-table tfoot td { border-top: 1px solid var(--border); background: var(--muted); }
@media (max-width: 640px) {
  .cms-form > .w-half, .cms-form > .w-third { grid-column: span 6; }
  .lg-line { grid-template-columns: minmax(0, 1fr) minmax(0, 1fr) auto; }
  .lg-line-account { grid-column: 1 / span 2; }
  .lg-line-remove { grid-column: 3; grid-row: 1; }
  .lg-line-cur { grid-column: 1 / span 2; }
  .lg-line-rate, .lg-line-source { grid-column: 1 / -1; }
  .lg-search { max-width: none; }
  /* Phones: the original amount moves under the account instead of a fourth column. */
  .lg-table .lg-orig { display: none; }
  .lg-orig-inline { display: block; margin-top: 0.25rem; white-space: normal; }
}
</style>
