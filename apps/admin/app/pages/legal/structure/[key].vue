<script setup lang="ts">
import { ArrowLeft, Building2, Check, FileSignature, Pencil, Plus, Send, Square, Undo2, X } from 'lucide-vue-next';
import type {
  BoardResolution, CorporateAppointment, CorporateCatalog, CorporateEntityRecord, CorporateOwnership, CorporateParty, GovernanceCalendarItem,
} from '@arabicdiraco/sdk';

const client = useArabicDiracoClient();
const { registry, load: loadRegistry } = useCmsRegistry();
const route = useRoute();
const router = useRouter();
const entityKey = computed(() => String(route.params.key));

const record = ref<CorporateEntityRecord | null>(null);
const catalog = ref<CorporateCatalog | null>(null);
const parties = ref<CorporateParty[]>([]);
const loading = ref(true);
const error = ref('');
const notice = ref('');
const countries = countryOptions();

useHead(() => ({ title: record.value ? `${record.value.entity.name} · Corporate record` : 'Corporate record' }));

type Tab = 'owners' | 'officers' | 'resolutions' | 'calendar' | 'profile';
const tabs: Tab[] = ['owners', 'officers', 'resolutions', 'calendar', 'profile'];
const tabLabel: Record<Tab, string> = { owners: 'Owners and holdings', officers: 'Officers', resolutions: 'Resolutions', calendar: 'Calendar', profile: 'Profile' };
const tab = ref<Tab>(tabs.includes(route.query.tab as Tab) ? (route.query.tab as Tab) : 'owners');
watch(tab, (t) => router.replace({ query: { ...route.query, tab: t } }));

const access = computed(() => record.value?.access);
/** Other entities of the group the user may read: possible owners or office holders. */
const otherEntities = computed(() =>
  (registry.value?.resources ?? [])
    .filter((r) => r.key.startsWith('corporate:') && r.key !== 'corporate:*' && r.key !== `corporate:${entityKey.value}` && r.allowedActions.includes('read'))
    .map((r) => ({ key: r.key.slice('corporate:'.length), name: r.label.replace(/^Corporate record:\s*/, '') })),
);
const activeParties = computed(() => parties.value.filter((p) => p.status === 'active'));

async function load() {
  loading.value = true;
  error.value = '';
  try {
    record.value = await client.corporate.entity(entityKey.value);
    if (record.value.access.canReadParties) {
      try {
        parties.value = (await client.corporate.parties()).items;
      } catch {
        parties.value = [];
      }
    }
  } catch (err) {
    error.value = errorMessage(err);
    record.value = null;
  } finally {
    loading.value = false;
  }
}

const ownerName = (o: CorporateOwnership) => o.ownerHidden ? 'A group company you can’t see' : o.ownerEntity?.name ?? o.ownerParty?.name ?? '—';
const holderName = (a: CorporateAppointment) => a.holderHidden ? 'A group company you can’t see' : a.holderEntity?.name ?? a.party?.name ?? '—';
const currentOwners = computed(() => record.value?.owners.filter((o) => o.current) ?? []);
const pastOwners = computed(() => record.value?.owners.filter((o) => !o.current) ?? []);
const unallocated = computed(() => Math.max(0, 100 - (record.value?.currentSharesPercent ?? 0)));

// ---------------------------------------------------------------- Holdings
const holdingOpen = ref(false);
const holdingEditing = ref<CorporateOwnership | null>(null);
const holdingSaving = ref(false);
const holdingErrors = ref<Record<string, string>>({});
const holdingError = ref('');
const holdingForm = reactive({
  ownerType: 'entity' as 'entity' | 'party', ownerEntity: '', ownerPartyId: '', sharesPercent: '' as string | number,
  votingPercent: '' as string | number, shareClass: '', effectiveFrom: '', evidenceReference: '',
});

function openHolding(o?: CorporateOwnership) {
  holdingEditing.value = o ?? null;
  Object.assign(holdingForm, o
    ? {
        ownerType: o.ownerType === 'party' ? 'party' : 'entity', ownerEntity: o.ownerEntity?.key ?? '', ownerPartyId: o.ownerParty?.id ?? '',
        sharesPercent: o.sharesPercent, votingPercent: o.votingPercent ?? '', shareClass: o.shareClass ?? '', effectiveFrom: o.effectiveFrom,
        evidenceReference: o.evidenceReference ?? '',
      }
    : {
        ownerType: otherEntities.value.length ? 'entity' : 'party', ownerEntity: otherEntities.value[0]?.key ?? '', ownerPartyId: activeParties.value[0]?.id ?? '',
        sharesPercent: unallocated.value || '', votingPercent: '', shareClass: '', effectiveFrom: todayInput(), evidenceReference: '',
      });
  holdingErrors.value = {};
  holdingError.value = '';
  holdingOpen.value = true;
}

const num = (v: string | number) => (v === '' || v === null ? null : Number(v));

async function saveHolding() {
  holdingSaving.value = true;
  holdingErrors.value = {};
  holdingError.value = '';
  const voting = num(holdingForm.votingPercent);
  const common = {
    sharesPercent: num(holdingForm.sharesPercent) ?? undefined, votingPercent: voting, clearVotingPercent: voting === null ? true : undefined,
    shareClass: holdingForm.shareClass.trim() || null, effectiveFrom: holdingForm.effectiveFrom || undefined,
    evidenceReference: holdingForm.evidenceReference.trim() || null,
  };
  try {
    if (holdingEditing.value) {
      await client.corporate.updateOwnership(entityKey.value, holdingEditing.value.id, common);
      notice.value = 'Shareholding saved.';
    } else {
      await client.corporate.addOwnership(entityKey.value, {
        ...common, clearVotingPercent: undefined,
        ownerEntity: holdingForm.ownerType === 'entity' ? holdingForm.ownerEntity : null,
        ownerPartyId: holdingForm.ownerType === 'party' ? holdingForm.ownerPartyId : null,
      });
      notice.value = 'Shareholding added.';
    }
    holdingOpen.value = false;
    await load();
  } catch (err) {
    holdingErrors.value = cmsFieldErrors(err);
    holdingError.value = errorMessage(err);
  } finally {
    holdingSaving.value = false;
  }
}

// ---------------------------------------------------------------- Ending a holding or an office
const ending = ref<{ kind: 'holding' | 'office'; id: string; label: string; startsOn: string } | null>(null);
const endForm = reactive({ endsOn: '', evidenceReference: '' });
const endSaving = ref(false);
const endErrors = ref<Record<string, string>>({});
const endError = ref('');

function openEnd(kind: 'holding' | 'office', id: string, label: string, startsOn: string) {
  ending.value = { kind, id, label, startsOn };
  Object.assign(endForm, { endsOn: todayInput(), evidenceReference: '' });
  endErrors.value = {};
  endError.value = '';
}

async function saveEnd() {
  if (!ending.value) return;
  endSaving.value = true;
  endErrors.value = {};
  endError.value = '';
  const body = { endsOn: endForm.endsOn || undefined, evidenceReference: endForm.evidenceReference.trim() || null };
  try {
    if (ending.value.kind === 'holding') await client.corporate.endOwnership(entityKey.value, ending.value.id, body);
    else await client.corporate.endAppointment(entityKey.value, ending.value.id, body);
    notice.value = `${ending.value.label} ends on ${dayText(endForm.endsOn)}. It stays in the history.`;
    ending.value = null;
    await load();
  } catch (err) {
    endErrors.value = cmsFieldErrors(err);
    endError.value = errorMessage(err);
  } finally {
    endSaving.value = false;
  }
}

// ---------------------------------------------------------------- Officers
const officeOpen = ref(false);
const officeEditing = ref<CorporateAppointment | null>(null);
const officeSaving = ref(false);
const officeErrors = ref<Record<string, string>>({});
const officeError = ref('');
const officeForm = reactive({
  holderType: 'party' as 'party' | 'entity', partyId: '', holderEntity: '', role: 'director', title: '', signingAuthority: 'none',
  startsOn: '', responsibilities: '', evidenceReference: '',
});

function openOffice(a?: CorporateAppointment) {
  officeEditing.value = a ?? null;
  Object.assign(officeForm, a
    ? {
        holderType: a.holderEntity || a.holderHidden ? 'entity' : 'party', partyId: a.party?.id ?? '', holderEntity: a.holderEntity?.key ?? '',
        role: a.role, title: a.title ?? '', signingAuthority: a.signingAuthority, startsOn: a.startsOn, responsibilities: a.responsibilities ?? '',
        evidenceReference: a.evidenceReference ?? '',
      }
    : {
        holderType: activeParties.value.length ? 'party' : 'entity', partyId: activeParties.value[0]?.id ?? '', holderEntity: otherEntities.value[0]?.key ?? '',
        role: 'director', title: '', signingAuthority: 'none', startsOn: todayInput(), responsibilities: '', evidenceReference: '',
      });
  officeErrors.value = {};
  officeError.value = '';
  officeOpen.value = true;
}

async function saveOffice() {
  officeSaving.value = true;
  officeErrors.value = {};
  officeError.value = '';
  const common = {
    role: officeForm.role, title: officeForm.title.trim() || null, signingAuthority: officeForm.role === 'auditor' ? 'none' : officeForm.signingAuthority,
    startsOn: officeForm.startsOn || undefined, responsibilities: officeForm.responsibilities.trim() || null,
    evidenceReference: officeForm.evidenceReference.trim() || null,
  };
  try {
    if (officeEditing.value) {
      await client.corporate.updateAppointment(entityKey.value, officeEditing.value.id, common);
      notice.value = 'Office saved.';
    } else {
      await client.corporate.addAppointment(entityKey.value, {
        ...common,
        partyId: officeForm.holderType === 'party' ? officeForm.partyId : null,
        holderEntity: officeForm.holderType === 'entity' ? officeForm.holderEntity : null,
      });
      notice.value = 'Office added.';
    }
    officeOpen.value = false;
    await load();
  } catch (err) {
    officeErrors.value = cmsFieldErrors(err);
    officeError.value = errorMessage(err);
  } finally {
    officeSaving.value = false;
  }
}

// ---------------------------------------------------------------- Resolutions
const resolutionOpen = ref(false);
const resolutionEditing = ref<BoardResolution | null>(null);
const resolutionSaving = ref(false);
const resolutionErrors = ref<Record<string, string>>({});
const resolutionError = ref('');
const resolutionForm = reactive({ body: 'board', title: '', text: '', meetingOn: '', effectiveOn: '' });
const viewing = ref<BoardResolution | null>(null);

function openResolution(r?: BoardResolution) {
  resolutionEditing.value = r ?? null;
  Object.assign(resolutionForm, r
    ? { body: r.body, title: r.title, text: r.text, meetingOn: r.meetingOn ?? '', effectiveOn: r.effectiveOn ?? '' }
    : { body: 'board', title: '', text: '', meetingOn: '', effectiveOn: '' });
  resolutionErrors.value = {};
  resolutionError.value = '';
  viewing.value = null;
  resolutionOpen.value = true;
}

async function saveResolution() {
  resolutionSaving.value = true;
  resolutionErrors.value = {};
  resolutionError.value = '';
  const body = {
    body: resolutionForm.body, title: resolutionForm.title.trim(), text: resolutionForm.text.trim(),
    meetingOn: resolutionForm.meetingOn || null, clearMeetingOn: !resolutionForm.meetingOn || undefined,
    effectiveOn: resolutionForm.effectiveOn || null, clearEffectiveOn: !resolutionForm.effectiveOn || undefined,
  };
  try {
    if (resolutionEditing.value) await client.corporate.updateResolution(entityKey.value, resolutionEditing.value.id, body);
    else await client.corporate.createResolution(entityKey.value, { ...body, clearMeetingOn: undefined, clearEffectiveOn: undefined });
    notice.value = resolutionEditing.value ? 'Draft saved.' : 'Draft resolution created. When it has been decided, ask for it to be recorded as adopted.';
    resolutionOpen.value = false;
    await load();
  } catch (err) {
    resolutionErrors.value = cmsFieldErrors(err);
    resolutionError.value = errorMessage(err);
  } finally {
    resolutionSaving.value = false;
  }
}

const asking = ref<BoardResolution | null>(null);
const askReason = ref('');
const askBusy = ref(false);
const askError = ref('');
function openAsk(r: BoardResolution) {
  asking.value = r;
  askReason.value = '';
  askError.value = '';
}
async function sendAsk() {
  if (!asking.value) return;
  askBusy.value = true;
  askError.value = '';
  try {
    await client.corporate.requestAdoption(entityKey.value, asking.value.id, askReason.value.trim() || undefined);
    notice.value = `“${asking.value.title}” was sent for approval. It is recorded as adopted, with the next number, when someone else approves it.`;
    asking.value = null;
    viewing.value = null;
    await load();
  } catch (err) {
    askError.value = errorMessage(err);
  } finally {
    askBusy.value = false;
  }
}

const withdrawing = ref<BoardResolution | null>(null);
async function withdraw() {
  if (!withdrawing.value) return;
  const r = withdrawing.value;
  withdrawing.value = null;
  error.value = '';
  try {
    await client.corporate.withdrawResolution(entityKey.value, r.id);
    notice.value = `“${r.title}” withdrawn.`;
    viewing.value = null;
    await load();
  } catch (err) {
    error.value = errorMessage(err);
  }
}

// ---------------------------------------------------------------- Profile
const profileOpen = ref(false);
const profileSaving = ref(false);
const profileErrors = ref<Record<string, string>>({});
const profileError = ref('');
const profileForm = reactive({ legalForm: '', incorporatedOn: '', shareCapital: '', shareCapitalCurrency: '', purpose: '' });

function openProfile() {
  const p = record.value?.profile;
  Object.assign(profileForm, {
    legalForm: p?.legalForm ?? '', incorporatedOn: p?.incorporatedOn ?? '', shareCapital: p?.shareCapital ?? '',
    shareCapitalCurrency: p?.shareCapitalCurrency ?? '', purpose: p?.purpose ?? '',
  });
  profileErrors.value = {};
  profileError.value = '';
  profileOpen.value = true;
}

async function saveProfile() {
  profileSaving.value = true;
  profileErrors.value = {};
  profileError.value = '';
  try {
    await client.corporate.updateProfile(entityKey.value, {
      legalForm: profileForm.legalForm.trim() || null,
      incorporatedOn: profileForm.incorporatedOn || null, clearIncorporatedOn: !profileForm.incorporatedOn || undefined,
      shareCapital: profileForm.shareCapital.trim() || null, shareCapitalCurrency: profileForm.shareCapitalCurrency.trim() || null,
      clearShareCapital: !profileForm.shareCapital.trim() || undefined,
      purpose: profileForm.purpose.trim() || null,
    });
    notice.value = 'Profile saved.';
    profileOpen.value = false;
    await load();
  } catch (err) {
    profileErrors.value = cmsFieldErrors(err);
    profileError.value = errorMessage(err);
  } finally {
    profileSaving.value = false;
  }
}

// ---------------------------------------------------------------- Calendar
const itemOpen = ref(false);
const itemEditing = ref<GovernanceCalendarItem | null>(null);
const itemSaving = ref(false);
const itemErrors = ref<Record<string, string>>({});
const itemError = ref('');
const itemForm = reactive({ title: '', kind: 'board_meeting', dueOn: '', recurrence: 'none', ownerEmail: '', notes: '' });
const rowBusy = ref('');

function openItem(item?: GovernanceCalendarItem) {
  itemEditing.value = item ?? null;
  Object.assign(itemForm, item
    ? { title: item.title, kind: item.kind, dueOn: item.dueOn, recurrence: item.recurrence, ownerEmail: item.ownerEmail ?? '', notes: item.notes ?? '' }
    : { title: '', kind: 'board_meeting', dueOn: cmsDateInput(30), recurrence: 'none', ownerEmail: '', notes: '' });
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
    else await client.corporate.createCalendarItem(entityKey.value, body);
    notice.value = 'Calendar saved.';
    itemOpen.value = false;
    await load();
  } catch (err) {
    itemErrors.value = cmsFieldErrors(err);
    itemError.value = errorMessage(err);
  } finally {
    itemSaving.value = false;
  }
}

async function closeItem(item: GovernanceCalendarItem, how: 'complete' | 'cancel') {
  if (!item.id) return;
  rowBusy.value = item.id;
  error.value = '';
  try {
    const done = how === 'complete' ? await client.corporate.completeCalendarItem(item.id) : await client.corporate.cancelCalendarItem(item.id);
    notice.value = how === 'cancel' ? `“${item.title}” cancelled.` : done.nextItemId ? `“${item.title}” done. The next one is in the calendar.` : `“${item.title}” done.`;
    await load();
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    rowBusy.value = '';
  }
}

onMounted(async () => {
  await loadRegistry();
  try {
    catalog.value = await client.corporate.catalog();
  } catch {
    catalog.value = null;
  }
  await load();
});
</script>

<template>
  <div class="cms-page">
    <NuxtLink to="/legal/structure" class="cms-back"><ArrowLeft :size="15" /> Corporate structure</NuxtLink>
    <p v-if="loading" class="cms-muted">Loading…</p>
    <p v-if="error" class="cms-error">{{ error }}</p>

    <template v-if="record">
      <div class="cms-head">
        <div>
          <h1 class="cms-title cr-title"><span class="cms-tile-icon"><Building2 :size="18" /></span> {{ record.entity.name }}</h1>
          <p class="cms-desc">
            {{ record.legalName }}
            <template v-if="record.registrationNumber"> · <span class="cms-mono">{{ record.registrationNumber }}</span></template>
            · {{ countries.find((c) => c.code === record!.entity.countryCode)?.name ?? record.entity.countryCode }}
            <template v-if="record.profile.legalForm"> · {{ record.profile.legalForm }}</template>
          </p>
        </div>
      </div>
      <p v-if="notice" class="cms-success">{{ notice }}</p>

      <div class="cms-tabs" role="tablist" aria-label="Corporate record sections">
        <button v-for="t in tabs" :key="t" type="button" role="tab" class="cms-tab" :class="{ active: tab === t }" :aria-selected="tab === t" @click="tab = t">
          {{ tabLabel[t] }}
          <span v-if="t === 'resolutions' && record.resolutions.some((r) => r.status === 'draft')" class="cms-badge changed">
            {{ record.resolutions.filter((r) => r.status === 'draft').length }}
          </span>
        </button>
      </div>

      <!-- Owners and holdings -->
      <section v-if="tab === 'owners'" class="cr-section">
        <div class="cr-sub-head">
          <h2 class="cr-h2">Who holds the shares</h2>
          <button v-if="access?.canUpdate" type="button" class="btn btn-primary btn-sm" @click="openHolding()"><Plus :size="15" /> Add shareholder</button>
        </div>
        <div class="cr-meter" role="img" :aria-label="`${percentText(record.currentSharesPercent)} of the shares are recorded`">
          <span v-for="o in currentOwners" :key="o.id" class="cr-meter-part" :class="{ hidden: o.ownerHidden, party: o.ownerType === 'party' }" :style="{ width: `${o.sharesPercent}%` }" />
        </div>
        <p class="cms-hint">
          {{ percentText(record.currentSharesPercent) }} of the shares are recorded today<template v-if="unallocated > 0">; {{ percentText(unallocated) }} are not.</template>
        </p>
        <div v-if="!record.owners.length" class="cms-card cms-empty">
          <strong>No shareholders recorded</strong>
          <span>Record who holds the shares, from which day, and the document that shows it.</span>
        </div>
        <ul class="cr-list">
          <li v-for="o in [...currentOwners, ...pastOwners]" :key="o.id" class="cms-card cr-item" :class="{ past: !o.current }">
            <span class="cr-pct">{{ percentText(o.sharesPercent) }}</span>
            <span class="cr-main">
              <NuxtLink v-if="o.ownerEntity" :to="`/legal/structure/${o.ownerEntity.key}`"><strong>{{ ownerName(o) }}</strong></NuxtLink>
              <strong v-else>{{ ownerName(o) }}</strong>
              <span class="cms-muted cr-sub">
                {{ o.ownerType === 'party' ? partyKindLabel[o.ownerParty?.kind ?? ''] ?? 'Outside owner' : 'Group company' }}
                · from {{ dayText(o.effectiveFrom) }}<template v-if="o.effectiveTo"> until {{ dayText(o.effectiveTo) }}</template>
                <template v-if="o.votingPercent !== null && o.votingPercent !== undefined"> · {{ percentText(o.votingPercent) }} of the votes</template>
                <template v-if="o.shareClass"> · class {{ o.shareClass }}</template>
              </span>
              <span v-if="o.evidenceReference" class="cms-muted cr-sub">Evidence: {{ o.evidenceReference }}</span>
            </span>
            <span class="cr-actions">
              <span v-if="!o.current && o.effectiveTo" class="cms-badge archived">Ended</span>
              <span v-else-if="!o.current" class="cms-badge changed">Starts later</span>
              <template v-if="access?.canUpdate && !o.effectiveTo">
                <button type="button" class="cms-icon-btn" :aria-label="`Edit the holding of ${ownerName(o)}`" @click="openHolding(o)"><Pencil :size="15" /></button>
                <button type="button" class="btn btn-secondary btn-sm" @click="openEnd('holding', o.id, `The holding of ${ownerName(o)}`, o.effectiveFrom)">End</button>
              </template>
            </span>
          </li>
        </ul>

        <h2 class="cr-h2">What {{ record.entity.name }} holds</h2>
        <p v-if="!record.holdings.length" class="cms-muted">No holdings in other companies you can see.</p>
        <ul v-else class="cr-list">
          <li v-for="h in record.holdings" :key="h.id" class="cms-card cr-item" :class="{ past: !h.current }">
            <span class="cr-pct">{{ percentText(h.sharesPercent) }}</span>
            <span class="cr-main">
              <NuxtLink :to="`/legal/structure/${h.heldEntity}`"><strong>{{ otherEntities.find((e) => e.key === h.heldEntity)?.name ?? h.heldEntity }}</strong></NuxtLink>
              <span class="cms-muted cr-sub">from {{ dayText(h.effectiveFrom) }}<template v-if="h.effectiveTo"> until {{ dayText(h.effectiveTo) }}</template></span>
            </span>
          </li>
        </ul>
      </section>

      <!-- Officers -->
      <section v-else-if="tab === 'officers'" class="cr-section">
        <div class="cr-sub-head">
          <h2 class="cr-h2">Directors, officers and representatives</h2>
          <button v-if="access?.canUpdate" type="button" class="btn btn-primary btn-sm" @click="openOffice()"><Plus :size="15" /> Add office</button>
        </div>
        <div v-if="!record.appointments.length" class="cms-card cms-empty">
          <strong>No officers recorded</strong>
          <span>Record the directors, the managing director and who may sign for the company.</span>
        </div>
        <ul class="cr-list">
          <li v-for="a in record.appointments" :key="a.id" class="cms-card cr-item" :class="{ past: !a.current }">
            <span class="cr-main">
              <strong>{{ holderName(a) }}</strong>
              <span class="cms-muted cr-sub">
                {{ corporateRoleLabel[a.role] ?? a.role }}<template v-if="a.title"> · {{ a.title }}</template>
                · from {{ dayText(a.startsOn) }}<template v-if="a.endsOn"> until {{ dayText(a.endsOn) }}</template>
              </span>
              <span v-if="a.responsibilities" class="cms-muted cr-sub">{{ a.responsibilities }}</span>
            </span>
            <span class="cr-actions">
              <span class="cms-badge" :class="{ published: a.signingAuthority === 'sole', changed: a.signingAuthority === 'joint' }">
                {{ corporateSigningLabel[a.signingAuthority] ?? a.signingAuthority }}
              </span>
              <span v-if="!a.current && a.endsOn" class="cms-badge archived">Ended</span>
              <template v-if="access?.canUpdate && !a.endsOn">
                <button type="button" class="cms-icon-btn" :aria-label="`Edit the office of ${holderName(a)}`" @click="openOffice(a)"><Pencil :size="15" /></button>
                <button type="button" class="btn btn-secondary btn-sm" @click="openEnd('office', a.id, `The office of ${holderName(a)}`, a.startsOn)">End</button>
              </template>
            </span>
          </li>
        </ul>
      </section>

      <!-- Resolutions -->
      <section v-else-if="tab === 'resolutions'" class="cr-section">
        <div class="cr-sub-head">
          <h2 class="cr-h2">Board and shareholders’ resolutions</h2>
          <button v-if="access?.canUpdate" type="button" class="btn btn-primary btn-sm" @click="openResolution()"><Plus :size="15" /> New draft</button>
        </div>
        <p class="cms-hint">
          A resolution is recorded as adopted only when someone other than the person asking approves it. It then gets
          the company’s next number and can’t be changed. To change it, draft a new resolution that amends it.
        </p>
        <div v-if="!record.resolutions.length" class="cms-card cms-empty">
          <strong>No resolutions yet</strong>
          <span>Write the decision as a draft, then ask for it to be recorded once the board or shareholders have taken it.</span>
        </div>
        <ul class="cr-list">
          <li v-for="r in record.resolutions" :key="r.id" class="cms-card cr-item cr-res" :class="{ past: r.status === 'withdrawn' }">
            <span class="cr-pct cms-mono">{{ r.number ? `#${r.number}` : '—' }}</span>
            <button type="button" class="cr-main cr-open" @click="viewing = r">
              <strong>{{ r.title }}</strong>
              <span class="cms-muted cr-sub">
                {{ resolutionBodyLabel[r.body] ?? r.body }}
                <template v-if="r.meetingOn"> · meeting of {{ dayText(r.meetingOn) }}</template>
                <template v-if="r.adoptedAtUtc"> · recorded {{ cmsDate(r.adoptedAtUtc) }}</template>
              </span>
            </button>
            <span class="cr-actions">
              <span class="cms-badge" :class="resolutionStatusBadge(r.status)">{{ resolutionStatusLabel[r.status] ?? r.status }}</span>
              <span v-if="r.pendingApprovalId" class="cms-badge changed">Waiting for approval</span>
              <button v-if="r.access.canRequestAdoption" type="button" class="btn btn-secondary btn-sm" @click="openAsk(r)"><Send :size="14" /> Ask to record</button>
            </span>
          </li>
        </ul>
      </section>

      <!-- Calendar -->
      <section v-else-if="tab === 'calendar'" class="cr-section">
        <div class="cr-sub-head">
          <h2 class="cr-h2">Dates not to miss</h2>
          <button v-if="access?.canUpdate" type="button" class="btn btn-primary btn-sm" @click="openItem()"><Plus :size="15" /> New date</button>
        </div>
        <p v-if="!record.calendar.length" class="cms-muted">Nothing coming up in the next six months.</p>
        <ul class="cr-list">
          <li v-for="item in record.calendar" :key="item.id ?? `${item.title}-${item.dueOn}`" class="cms-card cr-item">
            <span class="cr-due">
              <strong>{{ dayText(item.dueOn) }}</strong>
              <span class="cms-muted">{{ dueText(item.dueOn) }}</span>
            </span>
            <span class="cr-main">
              <strong>{{ item.title }}</strong>
              <span class="cms-chips cr-chips">
                <span class="cms-badge" :class="{ changed: item.derived }">{{ calendarKindLabel[item.kind] ?? item.kind }}</span>
                <span v-if="item.recurrence !== 'none'" class="cms-badge">{{ calendarRecurrenceLabel[item.recurrence] ?? item.recurrence }}</span>
                <span v-if="item.overdue" class="cms-badge danger">Overdue</span>
              </span>
            </span>
            <span class="cr-actions">
              <NuxtLink v-if="item.link" :to="item.link" class="btn btn-secondary btn-sm">Open</NuxtLink>
              <template v-if="item.id && item.canUpdate">
                <button type="button" class="btn btn-secondary btn-sm" :disabled="rowBusy === item.id" @click="closeItem(item, 'complete')"><Check :size="14" /> Done</button>
                <button type="button" class="cms-icon-btn" :aria-label="`Edit ${item.title}`" @click="openItem(item)"><Pencil :size="15" /></button>
                <button type="button" class="cms-icon-btn" :aria-label="`Cancel ${item.title}`" :disabled="rowBusy === item.id" @click="closeItem(item, 'cancel')"><X :size="15" /></button>
              </template>
            </span>
          </li>
        </ul>
      </section>

      <!-- Profile -->
      <section v-else class="cr-section">
        <div class="cr-sub-head">
          <h2 class="cr-h2">Company profile</h2>
          <button v-if="access?.canUpdate" type="button" class="btn btn-secondary btn-sm" @click="openProfile"><Pencil :size="15" /> Edit</button>
        </div>
        <dl class="cms-card cr-facts">
          <div><dt>Legal form</dt><dd>{{ record.profile.legalForm ?? '—' }}</dd></div>
          <div><dt>Incorporated</dt><dd>{{ dayText(record.profile.incorporatedOn) }}</dd></div>
          <div><dt>Issued share capital</dt><dd>{{ record.profile.shareCapital ? `${groupDigits(record.profile.shareCapital)} ${record.profile.shareCapitalCurrency ?? ''}` : '—' }}</dd></div>
          <div class="wide"><dt>Purpose</dt><dd class="cr-pre">{{ record.profile.purpose ?? '—' }}</dd></div>
        </dl>
        <p class="cms-hint">Name, registration, country and currency are kept on <NuxtLink to="/legal/entities">Legal entities</NuxtLink>.</p>
      </section>
    </template>

    <!-- Shareholding popup -->
    <AppModal :open="holdingOpen" :title="holdingEditing ? 'Edit shareholding' : 'Add shareholder'" :busy="holdingSaving"
              :description="holdingEditing ? 'The owner can’t change. To record a sale, end this holding and add the buyer.' : 'At most 100 % of the shares can be held on any day.'"
              @close="holdingOpen = false">
      <form id="cr-holding-form" class="cms-form" @submit.prevent="saveHolding">
        <template v-if="!holdingEditing">
          <div class="cms-field w-full">
            <span class="cms-label">Owner</span>
            <div class="cr-segment" role="radiogroup" aria-label="Owner type">
              <label class="cr-seg" :class="{ on: holdingForm.ownerType === 'entity' }"><input v-model="holdingForm.ownerType" type="radio" value="entity" :disabled="!otherEntities.length" /> Group company</label>
              <label class="cr-seg" :class="{ on: holdingForm.ownerType === 'party' }"><input v-model="holdingForm.ownerType" type="radio" value="party" :disabled="!access?.canReadParties" /> Person or organisation</label>
            </div>
          </div>
          <div v-if="holdingForm.ownerType === 'entity'" class="cms-field w-full" :class="{ 'has-error': holdingErrors.ownerEntity || holdingErrors.owner }">
            <label class="cms-label" for="cr-owner-entity">Group company<span class="req">*</span></label>
            <select id="cr-owner-entity" v-model="holdingForm.ownerEntity" class="form-input cms-select">
              <option v-for="e in otherEntities" :key="e.key" :value="e.key">{{ e.name }}</option>
            </select>
            <span v-if="holdingErrors.ownerEntity || holdingErrors.owner" class="cms-field-error">{{ holdingErrors.ownerEntity || holdingErrors.owner }}</span>
          </div>
          <div v-else class="cms-field w-full" :class="{ 'has-error': holdingErrors.ownerPartyId || holdingErrors.owner }">
            <label class="cms-label" for="cr-owner-party">Person or organisation<span class="req">*</span></label>
            <select id="cr-owner-party" v-model="holdingForm.ownerPartyId" class="form-input cms-select">
              <option v-for="p in activeParties" :key="p.id" :value="p.id">{{ p.name }}</option>
            </select>
            <span v-if="!activeParties.length" class="cms-hint">Add them first under Corporate structure → People and organisations.</span>
            <span v-if="holdingErrors.ownerPartyId || holdingErrors.owner" class="cms-field-error">{{ holdingErrors.ownerPartyId || holdingErrors.owner }}</span>
          </div>
        </template>
        <div class="cms-field w-third" :class="{ 'has-error': holdingErrors.sharesPercent }">
          <label class="cms-label" for="cr-shares">Shares %<span class="req">*</span></label>
          <input id="cr-shares" v-model="holdingForm.sharesPercent" type="number" step="0.0001" min="0.0001" max="100" class="form-input" required />
          <span v-if="holdingErrors.sharesPercent" class="cms-field-error">{{ holdingErrors.sharesPercent }}</span>
        </div>
        <div class="cms-field w-third" :class="{ 'has-error': holdingErrors.votingPercent }">
          <label class="cms-label" for="cr-votes">Votes %</label>
          <input id="cr-votes" v-model="holdingForm.votingPercent" type="number" step="0.0001" min="0" max="100" class="form-input" placeholder="Same as shares" />
          <span v-if="holdingErrors.votingPercent" class="cms-field-error">{{ holdingErrors.votingPercent }}</span>
        </div>
        <div class="cms-field w-third" :class="{ 'has-error': holdingErrors.shareClass }">
          <label class="cms-label" for="cr-class">Share class</label>
          <input id="cr-class" v-model="holdingForm.shareClass" class="form-input" maxlength="40" placeholder="Ordinary" />
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': holdingErrors.effectiveFrom }">
          <label class="cms-label" for="cr-from">Held from</label>
          <input id="cr-from" v-model="holdingForm.effectiveFrom" type="date" class="form-input" />
          <span v-if="holdingErrors.effectiveFrom" class="cms-field-error">{{ holdingErrors.effectiveFrom }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': holdingErrors.evidenceReference }">
          <label class="cms-label" for="cr-evidence">Evidence</label>
          <input id="cr-evidence" v-model="holdingForm.evidenceReference" class="form-input" maxlength="200" placeholder="Share register, page 4" />
        </div>
        <p v-if="holdingError && !Object.keys(holdingErrors).length" class="cms-error w-full">{{ holdingError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="holdingSaving" @click="holdingOpen = false">Cancel</button>
        <button type="submit" form="cr-holding-form" class="btn btn-primary" :disabled="holdingSaving || holdingForm.sharesPercent === ''">{{ holdingSaving ? 'Saving…' : 'Save' }}</button>
      </template>
    </AppModal>

    <!-- End popup -->
    <AppModal :open="!!ending" :title="ending ? `End: ${ending.label}` : ''" description="It stays in the history. The end date is the first day it no longer applies."
              :busy="endSaving" size="sm" @close="ending = null">
      <form id="cr-end-form" class="cms-form" @submit.prevent="saveEnd">
        <div class="cms-field w-full" :class="{ 'has-error': endErrors.endsOn }">
          <label class="cms-label" for="cr-ends">No longer applies from<span class="req">*</span></label>
          <input id="cr-ends" v-model="endForm.endsOn" type="date" class="form-input" :min="ending?.startsOn" required />
          <span v-if="endErrors.endsOn" class="cms-field-error">{{ endErrors.endsOn }}</span>
        </div>
        <div class="cms-field w-full">
          <label class="cms-label" for="cr-end-evidence">Evidence</label>
          <input id="cr-end-evidence" v-model="endForm.evidenceReference" class="form-input" maxlength="200" placeholder="Share transfer agreement" />
        </div>
        <p v-if="endError && !Object.keys(endErrors).length" class="cms-error w-full">{{ endError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="endSaving" @click="ending = null">Cancel</button>
        <button type="submit" form="cr-end-form" class="btn btn-primary" :disabled="endSaving || !endForm.endsOn"><Square :size="14" /> {{ endSaving ? 'Saving…' : 'End' }}</button>
      </template>
    </AppModal>

    <!-- Office popup -->
    <AppModal :open="officeOpen" :title="officeEditing ? 'Edit office' : 'Add office'" :busy="officeSaving"
              :description="officeEditing ? 'Who holds the office can’t change. End it and add a new appointment instead.' : undefined" @close="officeOpen = false">
      <form id="cr-office-form" class="cms-form" @submit.prevent="saveOffice">
        <template v-if="!officeEditing">
          <div class="cms-field w-full">
            <span class="cms-label">Held by</span>
            <div class="cr-segment" role="radiogroup" aria-label="Held by">
              <label class="cr-seg" :class="{ on: officeForm.holderType === 'party' }"><input v-model="officeForm.holderType" type="radio" value="party" :disabled="!access?.canReadParties" /> Person or organisation</label>
              <label class="cr-seg" :class="{ on: officeForm.holderType === 'entity' }"><input v-model="officeForm.holderType" type="radio" value="entity" :disabled="!otherEntities.length" /> Group company</label>
            </div>
          </div>
          <div v-if="officeForm.holderType === 'party'" class="cms-field w-full" :class="{ 'has-error': officeErrors.partyId || officeErrors.holder }">
            <label class="cms-label" for="cr-office-party">Person or organisation<span class="req">*</span></label>
            <select id="cr-office-party" v-model="officeForm.partyId" class="form-input cms-select">
              <option v-for="p in activeParties" :key="p.id" :value="p.id">{{ p.name }}</option>
            </select>
            <span v-if="officeErrors.partyId || officeErrors.holder" class="cms-field-error">{{ officeErrors.partyId || officeErrors.holder }}</span>
          </div>
          <div v-else class="cms-field w-full" :class="{ 'has-error': officeErrors.holderEntity || officeErrors.holder }">
            <label class="cms-label" for="cr-office-entity">Group company<span class="req">*</span></label>
            <select id="cr-office-entity" v-model="officeForm.holderEntity" class="form-input cms-select">
              <option v-for="e in otherEntities" :key="e.key" :value="e.key">{{ e.name }}</option>
            </select>
            <span v-if="officeErrors.holderEntity || officeErrors.holder" class="cms-field-error">{{ officeErrors.holderEntity || officeErrors.holder }}</span>
          </div>
        </template>
        <div class="cms-field w-half" :class="{ 'has-error': officeErrors.role }">
          <label class="cms-label" for="cr-role">Role<span class="req">*</span></label>
          <select id="cr-role" v-model="officeForm.role" class="form-input cms-select">
            <option v-for="r in catalog?.roles ?? []" :key="r" :value="r">{{ corporateRoleLabel[r] ?? r }}</option>
          </select>
          <span v-if="officeErrors.role" class="cms-field-error">{{ officeErrors.role }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': officeErrors.signingAuthority }">
          <label class="cms-label" for="cr-signing">May sign</label>
          <select id="cr-signing" v-model="officeForm.signingAuthority" class="form-input cms-select" :disabled="officeForm.role === 'auditor'">
            <option v-for="s in catalog?.signing ?? []" :key="s" :value="s">{{ corporateSigningLabel[s] ?? s }}</option>
          </select>
          <span v-if="officeForm.role === 'auditor'" class="cms-hint">An auditor can’t sign for the company.</span>
          <span v-if="officeErrors.signingAuthority" class="cms-field-error">{{ officeErrors.signingAuthority }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': officeErrors.title }">
          <label class="cms-label" for="cr-otitle">Title</label>
          <input id="cr-otitle" v-model="officeForm.title" class="form-input" maxlength="120" placeholder="Chief Executive Officer" />
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': officeErrors.startsOn }">
          <label class="cms-label" for="cr-ostart">From</label>
          <input id="cr-ostart" v-model="officeForm.startsOn" type="date" class="form-input" />
          <span v-if="officeErrors.startsOn" class="cms-field-error">{{ officeErrors.startsOn }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': officeErrors.responsibilities }">
          <label class="cms-label" for="cr-oresp">Responsibilities</label>
          <textarea id="cr-oresp" v-model="officeForm.responsibilities" class="form-input" rows="2" maxlength="2000" />
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': officeErrors.evidenceReference }">
          <label class="cms-label" for="cr-oevidence">Evidence</label>
          <input id="cr-oevidence" v-model="officeForm.evidenceReference" class="form-input" maxlength="200" placeholder="Board resolution #3" />
        </div>
        <p v-if="officeError && !Object.keys(officeErrors).length" class="cms-error w-full">{{ officeError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="officeSaving" @click="officeOpen = false">Cancel</button>
        <button type="submit" form="cr-office-form" class="btn btn-primary" :disabled="officeSaving">{{ officeSaving ? 'Saving…' : 'Save' }}</button>
      </template>
    </AppModal>

    <!-- Resolution draft popup -->
    <AppModal :open="resolutionOpen" :title="resolutionEditing ? 'Edit draft resolution' : 'New draft resolution'" size="lg" :busy="resolutionSaving" @close="resolutionOpen = false">
      <form id="cr-res-form" class="cms-form" @submit.prevent="saveResolution">
        <div class="cms-field w-third" :class="{ 'has-error': resolutionErrors.body }">
          <label class="cms-label" for="cr-body">Decided by</label>
          <select id="cr-body" v-model="resolutionForm.body" class="form-input cms-select">
            <option v-for="b in catalog?.bodies ?? ['board', 'shareholders']" :key="b" :value="b">{{ resolutionBodyLabel[b] ?? b }}</option>
          </select>
        </div>
        <div class="cms-field w-third" :class="{ 'has-error': resolutionErrors.meetingOn }">
          <label class="cms-label" for="cr-meeting">Meeting</label>
          <input id="cr-meeting" v-model="resolutionForm.meetingOn" type="date" class="form-input" />
        </div>
        <div class="cms-field w-third" :class="{ 'has-error': resolutionErrors.effectiveOn }">
          <label class="cms-label" for="cr-effective">Takes effect</label>
          <input id="cr-effective" v-model="resolutionForm.effectiveOn" type="date" class="form-input" :min="resolutionForm.meetingOn || undefined" />
          <span v-if="resolutionErrors.effectiveOn" class="cms-field-error">{{ resolutionErrors.effectiveOn }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': resolutionErrors.title }">
          <label class="cms-label" for="cr-rtitle">Title<span class="req">*</span></label>
          <input id="cr-rtitle" v-model="resolutionForm.title" class="form-input" maxlength="200" placeholder="Appointment of the auditor for 2027" required />
          <span v-if="resolutionErrors.title" class="cms-field-error">{{ resolutionErrors.title }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': resolutionErrors.text }">
          <label class="cms-label" for="cr-rtext">Text of the resolution<span class="req">*</span></label>
          <textarea id="cr-rtext" v-model="resolutionForm.text" class="form-input cr-text" rows="10" maxlength="20000" required />
          <span v-if="resolutionErrors.text" class="cms-field-error">{{ resolutionErrors.text }}</span>
        </div>
        <p v-if="resolutionError && !Object.keys(resolutionErrors).length" class="cms-error w-full">{{ resolutionError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="resolutionSaving" @click="resolutionOpen = false">Cancel</button>
        <button type="submit" form="cr-res-form" class="btn btn-primary" :disabled="resolutionSaving || !resolutionForm.title.trim() || !resolutionForm.text.trim()">{{ resolutionSaving ? 'Saving…' : 'Save draft' }}</button>
      </template>
    </AppModal>

    <!-- Resolution view -->
    <AppModal :open="!!viewing" :title="viewing ? (viewing.number ? `Resolution #${viewing.number}: ${viewing.title}` : viewing.title) : ''" size="lg" @close="viewing = null">
      <template v-if="viewing">
        <dl class="cr-facts cr-facts-plain">
          <div><dt>Status</dt><dd><span class="cms-badge" :class="resolutionStatusBadge(viewing.status)">{{ resolutionStatusLabel[viewing.status] ?? viewing.status }}</span></dd></div>
          <div><dt>Decided by</dt><dd>{{ resolutionBodyLabel[viewing.body] ?? viewing.body }}</dd></div>
          <div><dt>Meeting</dt><dd>{{ dayText(viewing.meetingOn) }}</dd></div>
          <div><dt>Takes effect</dt><dd>{{ dayText(viewing.effectiveOn) }}</dd></div>
          <div v-if="viewing.adoptedAtUtc"><dt>Recorded</dt><dd>{{ cmsDate(viewing.adoptedAtUtc) }}</dd></div>
          <div v-if="viewing.adoptedApprovalId || viewing.pendingApprovalId"><dt>Approval</dt>
            <dd><NuxtLink :to="`/security/approvals?scope=all`">{{ viewing.pendingApprovalId ? 'Waiting' : 'Approved' }}</NuxtLink></dd></div>
        </dl>
        <div class="cr-pre cr-resolution-text">{{ viewing.text }}</div>
        <p v-if="viewing.access.adoptionBlockedBecause" class="cms-hint">{{ viewing.access.adoptionBlockedBecause }}</p>
      </template>
      <template #footer>
        <template v-if="viewing?.status === 'draft' && viewing.access.canEdit">
          <button type="button" class="btn btn-ghost" @click="withdrawing = viewing"><Undo2 :size="14" /> Withdraw</button>
          <button type="button" class="btn btn-secondary" @click="openResolution(viewing)"><Pencil :size="14" /> Edit</button>
        </template>
        <button v-if="viewing?.access.canRequestAdoption" type="button" class="btn btn-primary" @click="openAsk(viewing)"><FileSignature :size="15" /> Ask to record as adopted</button>
        <button v-else type="button" class="btn btn-secondary" @click="viewing = null">Close</button>
      </template>
    </AppModal>

    <!-- Ask for adoption -->
    <AppModal :open="!!asking" :title="asking ? `Record “${asking.title}” as adopted` : ''" size="sm" :busy="askBusy"
              description="Someone other than you approves the request. Then the resolution gets the next number and can’t be changed. Editing the draft is locked until it is decided."
              @close="asking = null">
      <form id="cr-ask-form" class="cms-form" @submit.prevent="sendAsk">
        <div class="cms-field w-full">
          <label class="cms-label" for="cr-ask-reason">Note for the approver</label>
          <textarea id="cr-ask-reason" v-model="askReason" class="form-input" rows="3" maxlength="1000" placeholder="Minutes of the meeting signed on…" />
        </div>
        <p v-if="askError" class="cms-error w-full">{{ askError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="askBusy" @click="asking = null">Cancel</button>
        <button type="submit" form="cr-ask-form" class="btn btn-primary" :disabled="askBusy"><Send :size="14" /> {{ askBusy ? 'Sending…' : 'Send for approval' }}</button>
      </template>
    </AppModal>

    <ConfirmDialog :is-open="!!withdrawing" title="Withdraw this draft?" :message="`“${withdrawing?.title ?? ''}” stays in the list as withdrawn and can’t be adopted.`"
                   confirm-label="Withdraw" danger @confirm="withdraw" @cancel="withdrawing = null" />

    <!-- Calendar popup -->
    <AppModal :open="itemOpen" :title="itemEditing ? 'Edit date' : 'New date'" :busy="itemSaving" @close="itemOpen = false">
      <form id="cr-item-form" class="cms-form" @submit.prevent="saveItem">
        <div class="cms-field w-full" :class="{ 'has-error': itemErrors.title }">
          <label class="cms-label" for="cr-item-title">What<span class="req">*</span></label>
          <input id="cr-item-title" v-model="itemForm.title" class="form-input" maxlength="200" required />
          <span v-if="itemErrors.title" class="cms-field-error">{{ itemErrors.title }}</span>
        </div>
        <div class="cms-field w-half">
          <label class="cms-label" for="cr-item-kind">Kind</label>
          <select id="cr-item-kind" v-model="itemForm.kind" class="form-input cms-select">
            <option v-for="k in catalog?.calendarKinds ?? []" :key="k" :value="k">{{ calendarKindLabel[k] ?? k }}</option>
          </select>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': itemErrors.dueOn }">
          <label class="cms-label" for="cr-item-due">Due<span class="req">*</span></label>
          <input id="cr-item-due" v-model="itemForm.dueOn" type="date" class="form-input" required />
          <span v-if="itemErrors.dueOn" class="cms-field-error">{{ itemErrors.dueOn }}</span>
        </div>
        <div class="cms-field w-half">
          <label class="cms-label" for="cr-item-rec">Repeats</label>
          <select id="cr-item-rec" v-model="itemForm.recurrence" class="form-input cms-select">
            <option v-for="r in catalog?.recurrences ?? []" :key="r" :value="r">{{ calendarRecurrenceLabel[r] ?? r }}</option>
          </select>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': itemErrors.ownerEmail }">
          <label class="cms-label" for="cr-item-owner">Responsible (email)</label>
          <input id="cr-item-owner" v-model="itemForm.ownerEmail" type="email" class="form-input" maxlength="200" />
          <span v-if="itemErrors.ownerEmail" class="cms-field-error">{{ itemErrors.ownerEmail }}</span>
        </div>
        <div class="cms-field w-full">
          <label class="cms-label" for="cr-item-notes">Notes</label>
          <textarea id="cr-item-notes" v-model="itemForm.notes" class="form-input" rows="2" maxlength="2000" />
        </div>
        <p v-if="itemError && !Object.keys(itemErrors).length" class="cms-error w-full">{{ itemError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="itemSaving" @click="itemOpen = false">Cancel</button>
        <button type="submit" form="cr-item-form" class="btn btn-primary" :disabled="itemSaving || !itemForm.title.trim() || !itemForm.dueOn">{{ itemSaving ? 'Saving…' : 'Save' }}</button>
      </template>
    </AppModal>

    <!-- Profile popup -->
    <AppModal :open="profileOpen" title="Edit company profile" :busy="profileSaving" @close="profileOpen = false">
      <form id="cr-profile-form" class="cms-form" @submit.prevent="saveProfile">
        <div class="cms-field w-half" :class="{ 'has-error': profileErrors.legalForm }">
          <label class="cms-label" for="cr-form">Legal form</label>
          <input id="cr-form" v-model="profileForm.legalForm" class="form-input" maxlength="80" placeholder="FZ-LLC" />
          <span v-if="profileErrors.legalForm" class="cms-field-error">{{ profileErrors.legalForm }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': profileErrors.incorporatedOn }">
          <label class="cms-label" for="cr-inc">Incorporated</label>
          <input id="cr-inc" v-model="profileForm.incorporatedOn" type="date" class="form-input" />
          <span v-if="profileErrors.incorporatedOn" class="cms-field-error">{{ profileErrors.incorporatedOn }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': profileErrors.shareCapital }">
          <label class="cms-label" for="cr-cap">Issued share capital</label>
          <input id="cr-cap" v-model="profileForm.shareCapital" class="form-input cms-mono" inputmode="decimal" placeholder="100000.00" />
          <span v-if="profileErrors.shareCapital" class="cms-field-error">{{ profileErrors.shareCapital }}</span>
        </div>
        <div class="cms-field w-half" :class="{ 'has-error': profileErrors.shareCapitalCurrency }">
          <label class="cms-label" for="cr-cap-cur">Currency</label>
          <input id="cr-cap-cur" v-model="profileForm.shareCapitalCurrency" class="form-input cms-mono" maxlength="3" placeholder="AED" />
          <span v-if="profileErrors.shareCapitalCurrency" class="cms-field-error">{{ profileErrors.shareCapitalCurrency }}</span>
        </div>
        <div class="cms-field w-full" :class="{ 'has-error': profileErrors.purpose }">
          <label class="cms-label" for="cr-purpose">Purpose</label>
          <textarea id="cr-purpose" v-model="profileForm.purpose" class="form-input" rows="3" maxlength="2000" />
          <span v-if="profileErrors.purpose" class="cms-field-error">{{ profileErrors.purpose }}</span>
        </div>
        <p v-if="profileError && !Object.keys(profileErrors).length" class="cms-error w-full">{{ profileError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="profileSaving" @click="profileOpen = false">Cancel</button>
        <button type="submit" form="cr-profile-form" class="btn btn-primary" :disabled="profileSaving">{{ profileSaving ? 'Saving…' : 'Save' }}</button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.cms-back { display: inline-flex; align-items: center; gap: 0.375rem; font-size: 0.875rem; color: var(--muted-foreground); text-decoration: none; margin-bottom: 0.5rem; }
.cms-back:hover { color: var(--foreground); }
.cr-title { display: flex; align-items: center; gap: 0.625rem; }
.cr-section { display: flex; flex-direction: column; gap: 0.75rem; }
.cr-sub-head { display: flex; align-items: center; justify-content: space-between; gap: 0.75rem; flex-wrap: wrap; }
.cr-h2 { font-size: 1rem; font-weight: 600; margin: 0.5rem 0 0; }
.cr-meter { display: flex; height: 0.625rem; border-radius: 999px; background: var(--muted); overflow: hidden; gap: 2px; }
.cr-meter-part { background: var(--primary); }
.cr-meter-part.party { background: color-mix(in srgb, var(--primary) 55%, var(--muted)); }
.cr-meter-part.hidden { background: var(--muted-foreground); }
.cr-list { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 0.5rem; }
.cr-item { display: grid; grid-template-columns: 5rem minmax(0, 1fr) auto; gap: 0.5rem 1rem; align-items: center; padding: 0.75rem 1rem; }
.cr-item.past { opacity: 0.65; }
.cr-pct { font-weight: 600; font-size: 0.9375rem; }
.cr-main { display: flex; flex-direction: column; gap: 0.2rem; min-width: 0; }
.cr-main a { color: inherit; }
.cr-open { text-align: left; background: none; border: 0; padding: 0; font: inherit; color: inherit; cursor: pointer; }
.cr-open:hover strong { text-decoration: underline; }
.cr-sub { font-size: 0.8125rem; overflow-wrap: anywhere; }
.cr-actions { display: flex; align-items: center; gap: 0.375rem; flex-wrap: wrap; justify-content: flex-end; }
.cr-due { display: flex; flex-direction: column; font-size: 0.875rem; }
.cr-due .cms-muted { font-size: 0.75rem; }
.cr-chips { flex-wrap: wrap; }
.cr-chips .cms-badge { white-space: normal; }
.cr-facts { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 0.75rem 1.25rem; margin: 0; padding: 1rem; font-size: 0.875rem; }
.cr-facts .wide { grid-column: 1 / -1; }
.cr-facts dt { color: var(--muted-foreground); font-size: 0.75rem; }
.cr-facts dd { margin: 0; overflow-wrap: anywhere; }
.cr-facts-plain { padding: 0 0 1rem; }
.cr-pre { white-space: pre-line; }
.cr-resolution-text { background: var(--muted); border-radius: var(--radius-lg); padding: 1rem; font-size: 0.9375rem; line-height: 1.55; max-height: 50vh; overflow: auto; }
.cr-text { font-family: inherit; line-height: 1.5; }
.cr-segment { display: inline-flex; gap: 0.375rem; flex-wrap: wrap; }
.cr-seg { display: inline-flex; align-items: center; gap: 0.375rem; padding: 0.375rem 0.75rem; border-radius: 999px; background: var(--muted); font-size: 0.875rem; cursor: pointer; position: relative; }
.cr-seg.on { background: var(--primary); color: var(--primary-foreground); }
.cr-seg input { position: absolute; opacity: 0; pointer-events: none; }
.cr-seg:has(input:disabled) { opacity: 0.5; cursor: not-allowed; }
.cr-seg:focus-within { outline: 2px solid var(--ring); outline-offset: 2px; }
@media (max-width: 640px) {
  .cr-item { grid-template-columns: minmax(0, 1fr); }
  .cr-actions { justify-content: flex-start; }
  .cr-facts { grid-template-columns: minmax(0, 1fr); }
  .cms-form > .w-half, .cms-form > .w-third { grid-column: span 6; }
}
</style>
