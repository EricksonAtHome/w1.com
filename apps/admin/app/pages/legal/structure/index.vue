<script setup lang="ts">
import { Building2, CalendarClock, Check, ChevronRight, Network, Pencil, Plus, Users, X } from 'lucide-vue-next';
import type {
  CorporateCatalog, CorporateParty, CorporatePartyList, CorporateStructure, GovernanceCalendar, GovernanceCalendarItem,
} from '@arabicdiraco/sdk';

useHead({ title: 'Corporate structure' });

const client = useArabicDiracoClient();
const { registry, load: loadRegistry } = useCmsRegistry();
const route = useRoute();
const router = useRouter();

type Tab = 'structure' | 'calendar' | 'parties';
const tabs: Tab[] = ['structure', 'calendar', 'parties'];
const tabLabel: Record<Tab, string> = { structure: 'Group structure', calendar: 'Governance calendar', parties: 'People and organisations' };
const tab = ref<Tab>(tabs.includes(route.query.tab as Tab) ? (route.query.tab as Tab) : 'structure');
watch(tab, (t) => {
  router.replace({ query: { ...route.query, tab: t } });
  void loadTab();
});

const error = ref('');
const notice = ref('');
const catalog = ref<CorporateCatalog | null>(null);
const countries = countryOptions();

/** Entities whose corporate record the user may change (from the registry). */
const writable = computed(() =>
  (registry.value?.resources ?? [])
    .filter((r) => r.key.startsWith('corporate:') && r.key !== 'corporate:*' && r.allowedActions.includes('update'))
    .map((r) => ({ key: r.key.slice('corporate:'.length), name: r.label.replace(/^Corporate record:\s*/, '') })),
);
/** Entities whose corporate record the user may read. */
const readable = computed(() =>
  (registry.value?.resources ?? [])
    .filter((r) => r.key.startsWith('corporate:') && r.key !== 'corporate:*' && r.allowedActions.includes('read'))
    .map((r) => ({ key: r.key.slice('corporate:'.length), name: r.label.replace(/^Corporate record:\s*/, '') })),
);
const canReadParties = computed(() => !!registry.value?.resources.find((r) => r.key === 'corporate-parties')?.allowedActions.includes('read'));

// ---------------------------------------------------------------- Structure
const structure = ref<CorporateStructure | null>(null);
const asOf = ref(todayInput());
const structureBusy = ref(false);
const rows = computed(() => (structure.value ? corporateTree(structure.value) : []));

async function loadStructure() {
  structureBusy.value = true;
  error.value = '';
  try {
    structure.value = await client.corporate.structure(asOf.value || undefined);
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    structureBusy.value = false;
  }
}
watch(asOf, () => { if (tab.value === 'structure') void loadStructure(); });

// ---------------------------------------------------------------- Calendar
const calendar = ref<GovernanceCalendar | null>(null);
const calendarBusy = ref(false);
const calendarEntity = ref('');
const includeDone = ref(false);
const calendarGroups = computed(() => {
  const groups: { label: string; items: GovernanceCalendarItem[] }[] = [];
  for (const item of calendar.value?.items ?? []) {
    const label = item.overdue && item.status === 'open'
      ? 'Overdue'
      : new Date(`${item.dueOn}T00:00:00Z`).toLocaleDateString('en-GB', { month: 'long', year: 'numeric', timeZone: 'UTC' });
    const last = groups.at(-1);
    if (last?.label === label) last.items.push(item);
    else groups.push({ label, items: [item] });
  }
  return groups;
});

async function loadCalendar() {
  calendarBusy.value = true;
  error.value = '';
  try {
    calendar.value = await client.corporate.calendar({ entity: calendarEntity.value || undefined, includeDone: includeDone.value });
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    calendarBusy.value = false;
  }
}
watch([calendarEntity, includeDone], () => void loadCalendar());

const itemOpen = ref(false);
const itemEditing = ref<GovernanceCalendarItem | null>(null);
const itemSaving = ref(false);
const itemErrors = ref<Record<string, string>>({});
const itemError = ref('');
const itemForm = reactive({ entity: '', title: '', kind: 'board_meeting', dueOn: '', recurrence: 'none', ownerEmail: '', notes: '' });

function openItem(item?: GovernanceCalendarItem) {
  itemEditing.value = item ?? null;
  Object.assign(itemForm, item
    ? { entity: item.entity, title: item.title, kind: item.kind, dueOn: item.dueOn, recurrence: item.recurrence, ownerEmail: item.ownerEmail ?? '', notes: item.notes ?? '' }
    : { entity: calendarEntity.value || writable.value[0]?.key || '', title: '', kind: 'board_meeting', dueOn: cmsDateInput(30), recurrence: 'none', ownerEmail: '', notes: '' });
  itemErrors.value = {};
  itemError.value = '';
  itemOpen.value = true;
}

async function saveItem() {
  itemSaving.value = true;
  itemErrors.value = {};
  itemError.value = '';
  const body = {
    title: itemForm.title.trim(), kind: itemForm.kind, dueOn: itemForm.dueOn, recurrence: itemForm.recurrence,
    ownerEmail: itemForm.ownerEmail.trim() || null, notes: itemForm.notes.trim() || null,
  };
  try {
    if (itemEditing.value?.id) await client.corporate.updateCalendarItem(itemEditing.value.id, body);
    else await client.corporate.createCalendarItem(itemForm.entity, body);
    notice.value = itemEditing.value ? 'Calendar entry saved.' : `“${body.title}” added to the calendar.`;
    itemOpen.value = false;
    await loadCalendar();
  } catch (err) {
    itemErrors.value = cmsFieldErrors(err);
    itemError.value = errorMessage(err);
  } finally {
    itemSaving.value = false;
  }
}

const rowBusy = ref('');
async function closeItem(item: GovernanceCalendarItem, how: 'complete' | 'cancel') {
  if (!item.id) return;
  rowBusy.value = item.id;
  error.value = '';
  try {
    const done = how === 'complete' ? await client.corporate.completeCalendarItem(item.id) : await client.corporate.cancelCalendarItem(item.id);
    notice.value = how === 'cancel'
      ? `“${item.title}” cancelled.`
      : done.nextItemId ? `“${item.title}” done. The next one is in the calendar.` : `“${item.title}” done.`;
    await loadCalendar();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    rowBusy.value = '';
  }
}

// ---------------------------------------------------------------- Parties
const parties = ref<CorporatePartyList | null>(null);
const partySearch = ref('');
const partiesBusy = ref(false);
let partyTimer: ReturnType<typeof setTimeout> | undefined;
watch(partySearch, () => {
  clearTimeout(partyTimer);
  partyTimer = setTimeout(() => void loadParties(), 300);
});

async function loadParties() {
  partiesBusy.value = true;
  error.value = '';
  try {
    parties.value = await client.corporate.parties(partySearch.value.trim() || undefined);
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    partiesBusy.value = false;
  }
}

const partyOpen = ref(false);
const partyEditing = ref<CorporateParty | null>(null);
const partySaving = ref(false);
const partyErrors = ref<Record<string, string>>({});
const partyError = ref('');
const partyForm = reactive({ kind: 'person', name: '', countryCode: '', registrationNumber: '', notes: '', status: 'active' });

function openParty(p?: CorporateParty) {
  partyEditing.value = p ?? null;
  Object.assign(partyForm, p
    ? { kind: p.kind, name: p.name, countryCode: p.countryCode ?? '', registrationNumber: p.registrationNumber ?? '', notes: p.notes ?? '', status: p.status }
    : { kind: 'person', name: '', countryCode: '', registrationNumber: '', notes: '', status: 'active' });
  partyErrors.value = {};
  partyError.value = '';
  partyOpen.value = true;
}

async function saveParty() {
  partySaving.value = true;
  partyErrors.value = {};
  partyError.value = '';
  const body = {
    kind: partyForm.kind, name: partyForm.name.trim(), countryCode: partyForm.countryCode.trim() || null,
    registrationNumber: partyForm.kind === 'organization' ? partyForm.registrationNumber.trim() || null : null,
    notes: partyForm.notes.trim() || null,
  };
  try {
    if (partyEditing.value) await client.corporate.updateParty(partyEditing.value.id, { ...body, kind: undefined, status: partyForm.status });
    else await client.corporate.createParty(body);
    notice.value = `${body.name} saved.`;
    partyOpen.value = false;
    await loadParties();
  } catch (err) {
    partyErrors.value = cmsFieldErrors(err);
    partyError.value = errorMessage(err);
  } finally {
    partySaving.value = false;
  }
}

// ---------------------------------------------------------------- Loading
async function loadTab() {
  notice.value = '';
  if (tab.value === 'structure') await loadStructure();
  else if (tab.value === 'calendar') await loadCalendar();
  else await loadParties();
}

onMounted(async () => {
  await loadRegistry();
  try {
    catalog.value = await client.corporate.catalog();
  } catch {
    catalog.value = null;
  }
  await loadTab();
});
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">Corporate structure</h1>
        <p class="cms-desc">
          Who owns which company of the group, who runs and represents each one, and the dates the companies must not
          miss. You see the companies you have access to; owners you may not see show only as a percentage.
        </p>
      </div>
    </div>

    <div class="cms-tabs" role="tablist" aria-label="Corporate sections">
      <button v-for="t in tabs" v-show="t !== 'parties' || canReadParties" :key="t" type="button" role="tab" class="cms-tab"
              :class="{ active: tab === t }" :aria-selected="tab === t" @click="tab = t">
        {{ tabLabel[t] }}
      </button>
    </div>

    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-if="notice" class="cms-success">{{ notice }}</p>

    <!-- Structure -->
    <section v-if="tab === 'structure'" class="cs-section">
      <div class="cms-toolbar">
        <label class="cs-inline">
          <span class="cms-label">On</span>
          <input v-model="asOf" type="date" class="form-input cs-date" aria-label="Show the structure on this day" />
        </label>
        <button v-if="asOf !== todayInput()" type="button" class="btn btn-ghost btn-sm" @click="asOf = todayInput()">Today</button>
      </div>
      <p v-if="structureBusy && !structure" class="cms-muted">Loading…</p>
      <template v-else-if="structure">
        <p v-if="structure.someEntitiesHidden" class="cms-hint cs-note">
          Some companies of the group are not shown because you don’t have access to them.
        </p>
        <div v-if="!structure.nodes.length" class="cms-card cms-empty">
          <strong>No companies to show</strong>
          <span>Add legal entities first, then record who holds their shares.</span>
          <NuxtLink to="/legal/entities" class="btn btn-secondary">Legal entities</NuxtLink>
        </div>
        <ol class="cs-tree" :aria-busy="structureBusy" aria-label="Group structure">
          <li v-for="(row, i) in rows" :key="`${row.node.entity.key}-${i}`" class="cs-row" :style="{ '--depth': row.depth }">
            <span v-if="row.via" class="cs-via" :title="`${row.via.owner} holds ${percentText(row.via.sharesPercent)}`">
              {{ percentText(row.via.sharesPercent) }}
              <small v-if="row.via.votingPercent !== null && row.via.votingPercent !== undefined && row.via.votingPercent !== row.via.sharesPercent">
                · {{ percentText(row.via.votingPercent) }} votes
              </small>
            </span>
            <NuxtLink :to="`/legal/structure/${row.node.entity.key}`" class="cms-card cs-node" :class="{ repeated: row.repeated, off: row.node.entity.status !== 'active' }">
              <span class="cms-tile-icon"><Building2 :size="16" /></span>
              <span class="cs-node-main">
                <strong>{{ row.node.entity.name }}</strong>
                <span class="cms-muted cs-node-sub">
                  {{ countries.find((c) => c.code === row.node.entity.countryCode)?.name ?? row.node.entity.countryCode }}
                  <template v-if="row.node.legalForm"> · {{ row.node.legalForm }}</template>
                </span>
                <span class="cms-chips cs-chips">
                  <span v-if="row.node.isTopParent" class="cms-badge published">Top of the group</span>
                  <span v-if="row.repeated" class="cms-badge">Also shown above</span>
                  <span v-for="g in row.node.groupInterest" :key="g.topParent" class="cms-badge">Group interest {{ percentText(g.percent) }}</span>
                  <span v-if="row.node.ownedByPartiesPercent > 0" class="cms-badge">Outside owners {{ percentText(row.node.ownedByPartiesPercent) }}</span>
                  <span v-if="row.node.ownedByHiddenEntitiesPercent > 0" class="cms-badge changed">Not shown to you {{ percentText(row.node.ownedByHiddenEntitiesPercent) }}</span>
                  <span v-if="row.node.directors" class="cms-badge">{{ row.node.directors }} director{{ row.node.directors === 1 ? '' : 's' }}</span>
                  <span v-if="row.node.openCalendarItems" class="cms-badge changed">{{ row.node.openCalendarItems }} open date{{ row.node.openCalendarItems === 1 ? '' : 's' }}</span>
                </span>
              </span>
              <ChevronRight :size="16" class="cs-go" aria-hidden="true" />
            </NuxtLink>
          </li>
        </ol>
      </template>
    </section>

    <!-- Calendar -->
    <section v-else-if="tab === 'calendar'" class="cs-section">
      <div class="cms-toolbar">
        <select v-model="calendarEntity" class="form-input cms-select cs-filter" aria-label="Company">
          <option value="">All companies</option>
          <option v-for="r in readable" :key="r.key" :value="r.key">{{ r.name }}</option>
        </select>
        <label class="cs-inline cs-check"><input v-model="includeDone" type="checkbox" /> Show done and cancelled</label>
        <button v-if="writable.length" type="button" class="btn btn-primary cs-push" @click="openItem()"><Plus :size="16" /> New date</button>
      </div>
      <p v-if="calendarBusy && !calendar" class="cms-muted">Loading…</p>
      <template v-else-if="calendar">
        <p class="cms-hint">From {{ dayText(calendar.from) }} to {{ dayText(calendar.to) }}, with every open date that has passed.</p>
        <div v-if="!calendar.items.length" class="cms-card cms-empty">
          <strong>Nothing coming up</strong>
          <span>Add board meetings, filings, audits and licence renewals so nobody misses them.</span>
        </div>
        <div v-for="g in calendarGroups" :key="g.label" class="cs-month">
          <h2 class="cs-month-title" :class="{ overdue: g.label === 'Overdue' }">{{ g.label }}</h2>
          <ul class="cs-items">
            <li v-for="item in g.items" :key="item.id ?? `${item.entity}-${item.title}-${item.dueOn}`" class="cms-card cs-item" :class="{ closed: item.status !== 'open' }">
              <span class="cs-due">
                <strong>{{ dayText(item.dueOn) }}</strong>
                <span class="cms-muted">{{ item.status === 'open' ? dueText(item.dueOn) : item.status === 'done' ? 'Done' : 'Cancelled' }}</span>
              </span>
              <span class="cs-item-main">
                <strong>{{ item.title }}</strong>
                <span class="cms-muted">{{ item.entityName }}<template v-if="item.ownerEmail"> · {{ item.ownerEmail }}</template></span>
                <span class="cms-chips cs-chips">
                  <span class="cms-badge" :class="{ changed: item.derived }">{{ calendarKindLabel[item.kind] ?? item.kind }}</span>
                  <span v-if="item.recurrence !== 'none'" class="cms-badge">{{ calendarRecurrenceLabel[item.recurrence] ?? item.recurrence }}</span>
                  <span v-if="item.overdue && item.status === 'open'" class="cms-badge danger">Overdue</span>
                </span>
                <span v-if="item.notes" class="cms-muted cs-notes">{{ item.notes }}</span>
              </span>
              <span class="cs-actions">
                <NuxtLink v-if="item.link" :to="item.link" class="btn btn-secondary btn-sm">Open</NuxtLink>
                <template v-if="item.id && item.canUpdate && item.status === 'open'">
                  <button type="button" class="btn btn-secondary btn-sm" :disabled="rowBusy === item.id" @click="closeItem(item, 'complete')"><Check :size="14" /> Done</button>
                  <button type="button" class="cms-icon-btn" :aria-label="`Edit ${item.title}`" @click="openItem(item)"><Pencil :size="15" /></button>
                  <button type="button" class="cms-icon-btn" :aria-label="`Cancel ${item.title}`" :disabled="rowBusy === item.id" @click="closeItem(item, 'cancel')"><X :size="15" /></button>
                </template>
              </span>
            </li>
          </ul>
        </div>
      </template>
    </section>

    <!-- Parties -->
    <section v-else class="cs-section">
      <div class="cms-toolbar">
        <input v-model="partySearch" type="search" class="form-input search-input cs-filter" placeholder="Search by name or registration" aria-label="Search people and organisations" />
        <button v-if="parties?.canCreate" type="button" class="btn btn-primary cs-push" @click="openParty()"><Plus :size="16" /> Add</button>
      </div>
      <p class="cms-hint">Shareholders and officers from outside the group. Companies of the group are legal entities and are chosen from that list instead.</p>
      <p v-if="partiesBusy && !parties" class="cms-muted">Loading…</p>
      <template v-else-if="parties">
        <div v-if="!parties.items.length" class="cms-card cms-empty">
          <strong>{{ partySearch ? 'No match' : 'No people or organisations yet' }}</strong>
          <span>Add the people and companies that hold shares or offices in the group.</span>
        </div>
        <div v-else class="cms-table-wrap">
          <table class="cms-table">
            <thead><tr><th>Name</th><th>Kind</th><th>Country</th><th>Holdings</th><th>Offices</th><th><span class="sr-only">Actions</span></th></tr></thead>
            <tbody>
              <tr v-for="p in parties.items" :key="p.id" :class="{ 'cs-off': p.status !== 'active' }">
                <td>
                  <strong>{{ p.name }}</strong>
                  <span v-if="p.registrationNumber" class="cms-mono cms-muted cs-block">{{ p.registrationNumber }}</span>
                  <span v-if="p.status !== 'active'" class="cms-badge archived">Inactive</span>
                </td>
                <td><Users v-if="p.kind === 'person'" :size="14" aria-hidden="true" /><Network v-else :size="14" aria-hidden="true" /> {{ partyKindLabel[p.kind] ?? p.kind }}</td>
                <td>{{ p.countryCode ?? '—' }}</td>
                <td>{{ p.holdings }}</td>
                <td>{{ p.appointments }}</td>
                <td class="cs-cell-actions">
                  <button v-if="parties.canUpdate" type="button" class="cms-icon-btn" :aria-label="`Edit ${p.name}`" @click="openParty(p)"><Pencil :size="15" /></button>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </template>
    </section>

    <!-- Calendar entry popup -->
    <AppModal :open="itemOpen" :title="itemEditing ? 'Edit date' : 'New date'" :busy="itemSaving" @close="itemOpen = false">
      <form id="cs-item-form" class="cms-form" @submit.prevent="saveItem">
        <div v-if="!itemEditing" class="cms-field w-full" :class="{ 'has-error': itemErrors.entity }">
          <label class="cms-label" for="cs-item-entity">Company<span class="req">*</span></label>
          <select id="cs-item-entity" v-model="itemForm.entity" class="form-input cms-select" required>
            <option v-for="w in writable" :key="w.key" :value="w.key">{{ w.name }}</option>
          </select>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': itemErrors.title }">
          <label class="cms-label" for="cs-item-title">What<span class="req">*</span></label>
          <input id="cs-item-title" v-model="itemForm.title" class="form-input" placeholder="Annual general meeting" maxlength="200" required />
          <span v-if="itemErrors.title" class="cms-field-error">{{ itemErrors.title }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': itemErrors.kind }">
          <label class="cms-label" for="cs-item-kind">Kind</label>
          <select id="cs-item-kind" v-model="itemForm.kind" class="form-input cms-select">
            <option v-for="k in catalog?.calendarKinds ?? []" :key="k" :value="k">{{ calendarKindLabel[k] ?? k }}</option>
          </select>
          <span v-if="itemErrors.kind" class="cms-field-error">{{ itemErrors.kind }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': itemErrors.dueOn }">
          <label class="cms-label" for="cs-item-due">Due<span class="req">*</span></label>
          <input id="cs-item-due" v-model="itemForm.dueOn" type="date" class="form-input" required />
          <span v-if="itemErrors.dueOn" class="cms-field-error">{{ itemErrors.dueOn }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': itemErrors.recurrence }">
          <label class="cms-label" for="cs-item-rec">Repeats</label>
          <select id="cs-item-rec" v-model="itemForm.recurrence" class="form-input cms-select">
            <option v-for="r in catalog?.recurrences ?? []" :key="r" :value="r">{{ calendarRecurrenceLabel[r] ?? r }}</option>
          </select>
          <span class="cms-hint">When marked done, the next one is added.</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': itemErrors.ownerEmail }">
          <label class="cms-label" for="cs-item-owner">Responsible (email)</label>
          <input id="cs-item-owner" v-model="itemForm.ownerEmail" type="email" class="form-input" maxlength="200" />
          <span v-if="itemErrors.ownerEmail" class="cms-field-error">{{ itemErrors.ownerEmail }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': itemErrors.notes }">
          <label class="cms-label" for="cs-item-notes">Notes</label>
          <textarea id="cs-item-notes" v-model="itemForm.notes" class="form-input" rows="2" maxlength="2000" />
          <span v-if="itemErrors.notes" class="cms-field-error">{{ itemErrors.notes }}</span>
        </div>
        <p v-if="itemError && !Object.keys(itemErrors).length" class="cms-error w-full">{{ itemError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="itemSaving" @click="itemOpen = false">Cancel</button>
        <button type="submit" form="cs-item-form" class="btn btn-primary" :disabled="itemSaving || !itemForm.title.trim() || !itemForm.dueOn || (!itemEditing && !itemForm.entity)">
          <CalendarClock :size="15" /> {{ itemSaving ? 'Saving…' : 'Save' }}
        </button>
      </template>
    </AppModal>

    <!-- Party popup -->
    <AppModal :open="partyOpen" :title="partyEditing ? `Edit ${partyEditing.name}` : 'Add a person or organisation'" :busy="partySaving" @close="partyOpen = false">
      <form id="cs-party-form" class="cms-form" @submit.prevent="saveParty">
        <div class="cms-field w-full">
          <span class="cms-label">Kind</span>
          <div class="cs-segment" role="radiogroup" aria-label="Kind">
            <label v-for="k in ['person', 'organization']" :key="k" class="cs-seg" :class="{ on: partyForm.kind === k, locked: !!partyEditing }">
              <input v-model="partyForm.kind" type="radio" :value="k" :disabled="!!partyEditing" /> {{ partyKindLabel[k] }}
            </label>
          </div>
          <span v-if="partyEditing" class="cms-hint">The kind can’t change.</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': partyErrors.name }">
          <label class="cms-label" for="cs-party-name">Name<span class="req">*</span></label>
          <input id="cs-party-name" v-model="partyForm.name" class="form-input" maxlength="200" required />
          <span v-if="partyErrors.name" class="cms-field-error">{{ partyErrors.name }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': partyErrors.countryCode }">
          <label class="cms-label" for="cs-party-country">Country</label>
          <input id="cs-party-country" v-model="partyForm.countryCode" class="form-input cms-mono" list="cs-countries" maxlength="2" placeholder="AE" />
          <datalist id="cs-countries"><option v-for="c in countries" :key="c.code" :value="c.code">{{ c.name }}</option></datalist>
          <span v-if="partyErrors.countryCode" class="cms-field-error">{{ partyErrors.countryCode }}</span>
        </div>
        <div v-if="partyForm.kind === 'organization'" class="cms-field w-half" :class="{ 'has-error': partyErrors.registrationNumber }">
          <label class="cms-label" for="cs-party-reg">Registration number</label>
          <input id="cs-party-reg" v-model="partyForm.registrationNumber" class="form-input cms-mono" maxlength="100" />
          <span v-if="partyErrors.registrationNumber" class="cms-field-error">{{ partyErrors.registrationNumber }}</span>
        </div>
        <div v-if="partyEditing" class="cms-field w-half">
          <label class="cms-label" for="cs-party-status">Status</label>
          <select id="cs-party-status" v-model="partyForm.status" class="form-input cms-select">
            <option value="active">Active</option>
            <option value="inactive">Inactive</option>
          </select>
          <span class="cms-hint">Inactive ones can’t get new holdings or offices.</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': partyErrors.notes }">
          <label class="cms-label" for="cs-party-notes">Notes</label>
          <textarea id="cs-party-notes" v-model="partyForm.notes" class="form-input" rows="2" maxlength="2000" />
        </div>
        <p v-if="partyError && !Object.keys(partyErrors).length" class="cms-error w-full">{{ partyError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="partySaving" @click="partyOpen = false">Cancel</button>
        <button type="submit" form="cs-party-form" class="btn btn-primary" :disabled="partySaving || !partyForm.name.trim()">{{ partySaving ? 'Saving…' : 'Save' }}</button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.cs-section { display: flex; flex-direction: column; gap: 0.75rem; }
.cs-inline { display: inline-flex; align-items: center; gap: 0.5rem; }
.cs-check { font-size: 0.875rem; }
.cs-date { width: auto; }
.cs-filter { max-width: 18rem; }
.cs-push { margin-left: auto; }
.cs-note { margin: 0; }
.cs-tree { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 0.5rem; }
.cs-row { display: flex; align-items: center; gap: 0.5rem; padding-left: calc(var(--depth) * 1.75rem); position: relative; }
.cs-row::before { content: ''; position: absolute; left: calc(var(--depth) * 1.75rem - 1rem); top: -0.5rem; bottom: 50%; width: 0.75rem; border-left: 1px solid var(--border); border-bottom: 1px solid var(--border); border-bottom-left-radius: 6px; }
.cs-row[style*='--depth: 0']::before { display: none; }
.cs-via { flex: none; font-size: 0.75rem; font-weight: 600; color: var(--muted-foreground); min-width: 3.5rem; text-align: right; }
.cs-via small { font-weight: 400; display: block; }
.cs-node { flex: 1; min-width: 0; display: flex; flex-direction: row; align-items: flex-start; gap: 0.75rem; text-decoration: none; color: inherit; padding: 0.75rem 1rem; }
.cs-node:hover { border-color: var(--ring); }
.cs-node.repeated { opacity: 0.75; border-style: dashed; }
.cs-node.off { opacity: 0.6; }
.cs-node-main { display: flex; flex-direction: column; gap: 0.25rem; min-width: 0; flex: 1; }
.cs-node-sub { font-size: 0.8125rem; }
.cs-chips { flex-wrap: wrap; }
.cs-chips .cms-badge { white-space: normal; }
.cs-go { flex: none; color: var(--muted-foreground); align-self: center; }
.cs-month { display: flex; flex-direction: column; gap: 0.5rem; }
.cs-month-title { font-size: 0.875rem; font-weight: 600; margin: 0.5rem 0 0; }
.cs-month-title.overdue { color: var(--destructive); }
.cs-items { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 0.5rem; }
.cs-item { display: grid; grid-template-columns: 8.5rem minmax(0, 1fr) auto; gap: 0.75rem 1rem; align-items: start; padding: 0.75rem 1rem; }
.cs-item.closed { opacity: 0.65; }
.cs-due { display: flex; flex-direction: column; font-size: 0.875rem; }
.cs-due .cms-muted { font-size: 0.75rem; }
.cs-item-main { display: flex; flex-direction: column; gap: 0.25rem; min-width: 0; }
.cs-notes { font-size: 0.8125rem; white-space: pre-line; }
.cs-actions { display: flex; align-items: center; gap: 0.375rem; flex-wrap: wrap; justify-content: flex-end; }
.cs-block { display: block; font-size: 0.75rem; }
.cs-off { opacity: 0.65; }
.cs-cell-actions { text-align: right; }
.cs-segment { display: inline-flex; gap: 0.375rem; flex-wrap: wrap; }
.cs-seg { display: inline-flex; align-items: center; gap: 0.375rem; padding: 0.375rem 0.75rem; border-radius: 999px; background: var(--muted); font-size: 0.875rem; cursor: pointer; position: relative; }
.cs-seg:focus-within { outline: 2px solid var(--ring); outline-offset: 2px; }
.cs-seg.on { background: var(--primary); color: var(--primary-foreground); }
.cs-seg.locked { cursor: default; }
.cs-seg input { position: absolute; opacity: 0; pointer-events: none; }
.sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
/* Keeps the hidden column heading inside the table's scroll box, or it widens the page on phones. */
.cs-section .cms-table-wrap { position: relative; }
@media (max-width: 640px) {
  .cs-row { padding-left: calc(var(--depth) * 0.875rem); }
  .cs-row::before { left: calc(var(--depth) * 0.875rem - 0.625rem); width: 0.5rem; }
  .cs-via { min-width: 2.75rem; }
  .cs-item { grid-template-columns: minmax(0, 1fr); }
  .cs-actions { justify-content: flex-start; }
  .cs-filter { max-width: none; flex: 1; }
  .cs-push { margin-left: 0; }
}
</style>
