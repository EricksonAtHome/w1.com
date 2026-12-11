<script setup lang="ts">
import { Activity, AlertTriangle, RefreshCw, RotateCcw, Search } from 'lucide-vue-next';
import type {
  PlatformDeadLetter, PlatformEventAccess, PlatformEventCatalogue, PlatformEventConsumer, PlatformEventDelivery,
  PlatformEventDetail, PlatformEventList, PlatformEventStats,
} from '@arabicdiraco/sdk';

useHead({ title: 'Event log' });

const client = useArabicDiracoClient();
const route = useRoute();
const router = useRouter();

type Tab = 'events' | 'failed' | 'catalogue' | 'consumers';
const tabs: Tab[] = ['events', 'failed', 'catalogue', 'consumers'];
const tabLabel: Record<Tab, string> = { events: 'Events', failed: 'Failed deliveries', catalogue: 'Event types', consumers: 'Consumers' };
const tab = ref<Tab>(tabs.includes(route.query.tab as Tab) ? (route.query.tab as Tab) : 'events');
watch(tab, (t) => router.replace({ query: { ...route.query, tab: t === 'events' ? undefined : t } }));

const access = ref<PlatformEventAccess | null>(null);
const stats = ref<PlatformEventStats | null>(null);
const catalogue = ref<PlatformEventCatalogue | null>(null);
const list = ref<PlatformEventList | null>(null);
const failed = ref<PlatformDeadLetter[] | null>(null);
const consumers = ref<PlatformEventConsumer[] | null>(null);
const loading = ref(true);
const error = ref('');
const notice = ref('');

const filter = reactive({ type: '', status: '', search: '', page: 1 });
const pageSize = 25;

const typeTitle = (type: string) => catalogue.value?.types.find((t) => t.type === type)?.title ?? type;
const sources = computed(() => [...new Set(catalogue.value?.types.map((t) => t.source) ?? [])].sort());

let searchTimer: ReturnType<typeof setTimeout> | undefined;
async function loadEvents() {
  error.value = '';
  const q = filter.search.trim();
  try {
    list.value = await client.events.list({
      type: filter.type || undefined,
      status: filter.status || undefined,
      eventId: q.startsWith('evt_') ? q : undefined,
      correlation: q && !q.startsWith('evt_') ? q : undefined,
      page: filter.page,
      pageSize,
    });
  } catch (err) {
    error.value = errorMessage(err);
  }
}
watch(() => [filter.type, filter.status], () => {
  filter.page = 1;
  loadEvents();
});
watch(() => filter.search, () => {
  clearTimeout(searchTimer);
  searchTimer = setTimeout(() => {
    filter.page = 1;
    loadEvents();
  }, 300);
});

async function loadFailed() {
  try {
    failed.value = await client.events.deadLetters();
  } catch (err) {
    error.value = errorMessage(err);
  }
}
async function loadConsumers() {
  try {
    consumers.value = await client.events.consumers();
  } catch (err) {
    error.value = errorMessage(err);
  }
}
async function loadStats() {
  try {
    stats.value = await client.events.stats();
  } catch (err) {
    error.value = errorMessage(err);
  }
}

watch(tab, (t) => {
  if (t === 'failed') loadFailed();
  if (t === 'consumers') loadConsumers();
});

const refreshing = ref(false);
async function refresh() {
  refreshing.value = true;
  notice.value = '';
  await Promise.all([loadStats(), loadEvents(), tab.value === 'failed' ? loadFailed() : null, tab.value === 'consumers' ? loadConsumers() : null]);
  refreshing.value = false;
}

// ---- event detail ----
const detail = ref<PlatformEventDetail | null>(null);
const detailOpen = ref(false);
const detailError = ref('');
const detailLoading = ref(false);
const replayFor = ref<PlatformEventDelivery | null>(null);
const reason = ref('');
const replaying = ref(false);
const replayError = ref('');

async function openEvent(eventId: string) {
  detailOpen.value = true;
  detailLoading.value = true;
  detailError.value = '';
  replayFor.value = null;
  detail.value = null;
  router.replace({ query: { ...route.query, event: eventId } });
  try {
    detail.value = await client.events.get(eventId);
  } catch (err) {
    detailError.value = errorMessage(err);
  } finally {
    detailLoading.value = false;
  }
}

function closeEvent() {
  if (replaying.value) return;
  detailOpen.value = false;
  router.replace({ query: { ...route.query, event: undefined } });
}

function startReplay(d: PlatformEventDelivery) {
  replayFor.value = d;
  reason.value = '';
  replayError.value = '';
}

const reasonOk = computed(() => reason.value.trim().length >= 10 && reason.value.trim().length <= 500);

async function replay() {
  if (!replayFor.value || !detail.value) return;
  replaying.value = true;
  replayError.value = '';
  try {
    if (access.value?.canReplay) {
      detail.value = await client.events.replay(replayFor.value.id, reason.value.trim());
      notice.value = `${replayFor.value.consumer} gets ${detail.value.eventId} again at the next delivery round.`;
    } else {
      const request = await client.events.requestReplay(replayFor.value.id, reason.value.trim());
      notice.value = `Replay requested: "${request.title}". Someone else has to approve it.`;
    }
    replayFor.value = null;
    await Promise.all([loadStats(), loadEvents(), failed.value ? loadFailed() : null]);
  } catch (err) {
    replayError.value = errorMessage(err);
  } finally {
    replaying.value = false;
  }
}

function showCorrelation(id: string) {
  filter.search = id;
  filter.type = '';
  filter.status = '';
  tab.value = 'events';
  closeEvent();
}

// ---- catalogue ----
const openSchema = ref<string | null>(null);

onMounted(async () => {
  loading.value = true;
  try {
    access.value = await client.events.access();
    [catalogue.value] = await Promise.all([client.events.catalogue(), loadStats(), loadEvents()]);
    if (tab.value === 'failed') await loadFailed();
    if (tab.value === 'consumers') await loadConsumers();
    if (typeof route.query.event === 'string') openEvent(route.query.event);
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
        <h1 class="cms-title">Event log</h1>
        <p class="cms-desc">
          What happened on the platform, as events that modules write together with the change itself. Each consumer
          gets each event until it succeeds once; failures are retried with growing pauses and end in Failed deliveries.
          A delivered event means a consumer handled it, never that money moved.
        </p>
      </div>
      <button type="button" class="btn btn-secondary" :disabled="refreshing || loading" @click="refresh"><RefreshCw :size="15" /> Refresh</button>
    </div>

    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-if="notice" class="cms-success">{{ notice }}</p>
    <p v-if="loading" class="cms-muted">Loading…</p>

    <template v-else-if="stats && catalogue">
      <div class="cms-grid ev-stats">
        <StatCard title="Last 24 hours" :value="stats.publishedLast24h" :subtitle="`${stats.total} events in total`" />
        <StatCard title="Waiting" :value="stats.events.pending ?? 0" :subtitle="stats.oldestPendingSeconds != null ? `Oldest ${eventAge(stats.oldestPendingSeconds)}` : 'Nothing waiting'" />
        <StatCard title="Failed deliveries" :value="stats.deliveries.dead_letter ?? 0" subtitle="Gave up; can be replayed" />
        <StatCard title="Failing now" :value="stats.failingLast24h" subtitle="Retrying after an error (24 h)" />
      </div>

      <div class="cms-tabs" role="tablist" aria-label="Event log sections">
        <button v-for="t in tabs" :key="t" type="button" role="tab" class="cms-tab" :class="{ active: tab === t }" :aria-selected="tab === t" @click="tab = t">
          {{ tabLabel[t] }}<span v-if="t === 'failed' && stats.deliveries.dead_letter" class="cms-badge danger ev-count">{{ stats.deliveries.dead_letter }}</span>
        </button>
      </div>

      <!-- Events -->
      <section v-if="tab === 'events'" class="cms-page" style="gap: 0.75rem">
        <div class="cms-toolbar ev-filters">
          <div class="ev-search">
            <Search :size="15" />
            <input v-model="filter.search" class="form-input search-input" type="search" placeholder="Event id (evt_…) or correlation id" aria-label="Find an event" />
          </div>
          <select v-model="filter.type" class="form-input cms-select" aria-label="Event type">
            <option value="">All types</option>
            <optgroup v-for="s in sources" :key="s" :label="s">
              <option v-for="t in catalogue.types.filter((x) => x.source === s)" :key="`${t.type}@${t.version}`" :value="t.type">{{ t.title }}</option>
            </optgroup>
          </select>
          <select v-model="filter.status" class="form-input cms-select" aria-label="Status">
            <option value="">All statuses</option>
            <option v-for="(label, key) in eventStatusLabel" :key="key" :value="key">{{ label }}</option>
          </select>
        </div>

        <div v-if="list && !list.items.length" class="cms-card cms-empty">
          <template v-if="filter.search || filter.type || filter.status">
            <strong>No events match</strong>
            <span>Change the search or filters.</span>
          </template>
          <template v-else>
            <strong>No events yet</strong>
            <span>Events appear here when people register, products change, entries are posted, approvals are decided or content is published.</span>
          </template>
        </div>

        <div v-else-if="list" class="ev-list">
          <button v-for="e in list.items" :key="e.id" type="button" class="cms-card ev-row" @click="openEvent(e.eventId)">
            <div class="ev-row-main">
              <span class="cms-tile-icon"><Activity :size="16" /></span>
              <div class="ev-row-text">
                <strong>{{ typeTitle(e.type) }}</strong>
                <span class="cms-muted ev-sub"><span class="cms-mono">{{ e.type }}</span> v{{ e.version }} · {{ cmsDate(e.occurredAtUtc) }}</span>
              </div>
            </div>
            <div class="cms-chips ev-chips">
              <span class="cms-badge" :class="eventStatusBadge(e.status)">{{ eventStatusLabel[e.status] ?? e.status }}</span>
              <span v-if="e.deliveryCount" class="cms-badge">{{ e.succeededCount }}/{{ e.deliveryCount }} delivered</span>
              <span class="cms-badge" :class="eventClassificationBadge(e.classification)">{{ eventClassificationLabel[e.classification] ?? e.classification }}</span>
              <span v-if="e.correlationId" class="cms-badge" :title="e.correlationId">Linked</span>
            </div>
            <span v-if="e.error" class="cms-error ev-error"><AlertTriangle :size="13" /> {{ e.error }}</span>
          </button>
        </div>
        <Pagination v-if="list && list.total > pageSize" :page="list.page" :page-size="list.pageSize" :total-count="list.total"
                    @change="(p: number) => { filter.page = p; loadEvents(); }" />
      </section>

      <!-- Failed deliveries -->
      <section v-else-if="tab === 'failed'" class="cms-page" style="gap: 0.75rem">
        <p class="cms-muted">
          Deliveries that used every attempt. Fix the cause first, then replay: the consumer gets the event again with the
          same id, so it can tell it already handled it.
        </p>
        <p v-if="!failed" class="cms-muted">Loading…</p>
        <div v-else-if="!failed.length" class="cms-card cms-empty">
          <strong>No failed deliveries</strong>
          <span>Every consumer handled every event it was given, or is still trying.</span>
        </div>
        <div v-else class="ev-list">
          <button v-for="f in failed" :key="f.deliveryId" type="button" class="cms-card ev-row" @click="openEvent(f.eventId)">
            <div class="ev-row-main">
              <span class="cms-tile-icon ev-danger"><AlertTriangle :size="16" /></span>
              <div class="ev-row-text">
                <strong>{{ typeTitle(f.type) }} → {{ f.consumer }}</strong>
                <span class="cms-muted ev-sub">Gave up {{ cmsDate(f.deadLetteredAtUtc) }} after {{ f.attempts }} attempt{{ f.attempts === 1 ? '' : 's' }}<template v-if="f.replayCount"> · replayed {{ f.replayCount }}×</template></span>
              </div>
            </div>
            <span v-if="f.lastError" class="cms-error ev-error">{{ f.lastError }}</span>
          </button>
        </div>
      </section>

      <!-- Catalogue -->
      <section v-else-if="tab === 'catalogue'" class="cms-page" style="gap: 0.75rem">
        <p class="cms-muted">
          Every event type and version the platform may publish, with the schema its data must follow. Types change with
          the code, through review: a new version is added and the old one stays until nothing uses it.
        </p>
        <div class="cms-chips ev-chips">
          <span v-for="c in catalogue.classifications" :key="c.key" class="cms-badge" :class="eventClassificationBadge(c.key)" :title="c.label">
            {{ eventClassificationLabel[c.key] ?? c.key }}: {{ c.label }}
          </span>
        </div>
        <div class="ev-list">
          <div v-for="t in catalogue.types" :key="`${t.type}@${t.version}`" class="cms-card ev-type">
            <div class="ev-row-main">
              <div class="ev-row-text">
                <strong>{{ t.title }} <span class="cms-muted ev-version">v{{ t.version }}</span></strong>
                <span class="cms-mono ev-sub">{{ t.type }}</span>
                <span class="ev-desc">{{ t.description }}</span>
              </div>
            </div>
            <div class="cms-chips ev-chips">
              <span class="cms-badge">{{ t.source }}</span>
              <span class="cms-badge" :class="eventClassificationBadge(t.classification)">{{ eventClassificationLabel[t.classification] ?? t.classification }}</span>
              <span v-if="t.deprecated" class="cms-badge archived">Deprecated</span>
              <span class="cms-badge">{{ t.count }} published</span>
              <span v-for="c in t.consumers" :key="c" class="cms-badge published">→ {{ c }}</span>
              <span v-if="!t.consumers.length" class="cms-badge archived">No consumers yet</span>
            </div>
            <button type="button" class="btn btn-ghost btn-sm ev-schema-toggle" :aria-expanded="openSchema === `${t.type}@${t.version}`"
                    @click="openSchema = openSchema === `${t.type}@${t.version}` ? null : `${t.type}@${t.version}`">
              {{ openSchema === `${t.type}@${t.version}` ? 'Hide schema' : 'Show schema' }}
            </button>
            <pre v-if="openSchema === `${t.type}@${t.version}`" class="ev-json">{{ JSON.stringify(t.schema, null, 2) }}</pre>
          </div>
        </div>
        <div v-if="catalogue.unknown.length" class="cms-card">
          <strong>Types in the log that this version doesn't describe</strong>
          <ul class="ev-unknown">
            <li v-for="u in catalogue.unknown" :key="`${u.type}@${u.version}`"><span class="cms-mono">{{ u.type }}</span> v{{ u.version }} · {{ u.count }}</li>
          </ul>
        </div>
      </section>

      <!-- Consumers -->
      <section v-else class="cms-page" style="gap: 0.75rem">
        <p class="cms-muted">The parts of DIRACO that receive events. Consumers are built into the platform; none can be added from here.</p>
        <p v-if="!consumers" class="cms-muted">Loading…</p>
        <div v-else class="ev-list">
          <div v-for="c in consumers" :key="c.name" class="cms-card ev-type">
            <div class="ev-row-text">
              <strong class="cms-mono">{{ c.name }}</strong>
              <span class="ev-desc">{{ c.description }}</span>
            </div>
            <div class="cms-chips ev-chips">
              <span v-if="!c.installed" class="cms-badge archived">Not installed</span>
              <span v-else class="cms-badge">Up to {{ c.maxAttempts }} attempts</span>
              <span class="cms-badge published">{{ c.succeeded }} succeeded</span>
              <span v-if="c.pending" class="cms-badge changed">{{ c.pending }} waiting</span>
              <span v-if="c.deadLetters" class="cms-badge danger">{{ c.deadLetters }} gave up</span>
            </div>
            <span class="cms-muted ev-sub">Receives: {{ c.types.length ? c.types.join(', ') : 'nothing in this version' }}</span>
          </div>
        </div>
      </section>
    </template>

    <AppModal :open="detailOpen" :title="detail ? typeTitle(detail.type) : 'Event'" :description="detail?.eventId" size="lg" :busy="replaying" @close="closeEvent">
      <p v-if="detailLoading" class="cms-muted">Loading…</p>
      <p v-else-if="detailError" class="cms-error">{{ detailError }}</p>
      <div v-else-if="detail" class="ev-detail">
        <div class="cms-chips">
          <span class="cms-badge" :class="eventStatusBadge(detail.status)">{{ eventStatusLabel[detail.status] ?? detail.status }}</span>
          <span class="cms-badge" :class="eventClassificationBadge(detail.classification)">{{ eventClassificationLabel[detail.classification] ?? detail.classification }}</span>
          <span class="cms-badge">{{ detail.source }}</span>
        </div>
        <dl class="ev-facts">
          <dt>Type</dt><dd class="cms-mono">{{ detail.type }} v{{ detail.version }}</dd>
          <dt>Happened</dt><dd>{{ cmsDate(detail.occurredAtUtc) }}</dd>
          <template v-if="detail.actorEmail || detail.actorUserId"><dt>By</dt><dd>{{ detail.actorEmail ?? detail.actorUserId }}</dd></template>
          <template v-if="detail.correlationId">
            <dt>Linked to</dt>
            <dd><button type="button" class="ev-link cms-mono" @click="showCorrelation(detail.correlationId!)">{{ detail.correlationId }}</button></dd>
          </template>
          <template v-if="detail.idempotencyKey"><dt>Key</dt><dd class="cms-mono">{{ detail.idempotencyKey }}</dd></template>
          <template v-if="detail.error"><dt>Problem</dt><dd class="cms-error">{{ detail.error }}</dd></template>
        </dl>

        <div>
          <h3 class="ev-h3">Data</h3>
          <p v-if="detail.dataHidden" class="cms-muted">
            This event is {{ (eventClassificationLabel[detail.classification] ?? detail.classification).toLowerCase() }}; only people who may manage events see its data.
          </p>
          <pre v-else class="ev-json">{{ JSON.stringify(detail.data, null, 2) }}</pre>
        </div>

        <div>
          <h3 class="ev-h3">Deliveries</h3>
          <p v-if="!detail.deliveries.length" class="cms-muted">
            {{ detail.status === 'no_consumers' ? 'Nothing in this version listens to this type; the event is kept as history.' : 'Not handed to any consumer yet.' }}
          </p>
          <div v-for="d in detail.deliveries" :key="d.id" class="ev-delivery">
            <div class="ev-delivery-head">
              <strong class="cms-mono">{{ d.consumer }}</strong>
              <span class="cms-badge" :class="eventStatusBadge(d.status)">{{ deliveryStatusLabel[d.status] ?? d.status }}</span>
            </div>
            <span class="cms-muted ev-sub">
              {{ d.attempts }} of {{ d.maxAttempts }} attempts<template v-if="d.lastDurationMs != null"> · {{ d.lastDurationMs }} ms</template>
              <template v-if="d.succeededAtUtc"> · succeeded {{ cmsDate(d.succeededAtUtc) }}</template>
              <template v-else-if="d.nextAttemptAtUtc"> · next try {{ cmsDate(d.nextAttemptAtUtc) }}</template>
              <template v-if="d.replayCount"> · replayed {{ d.replayCount }}×</template>
            </span>
            <span v-if="d.lastError" class="cms-error ev-error">{{ d.lastError }}</span>
            <template v-if="d.status === 'dead_letter' && (access?.canReplay || access?.canRequestReplay)">
              <button v-if="replayFor?.id !== d.id" type="button" class="btn btn-secondary btn-sm ev-replay" @click="startReplay(d)">
                <RotateCcw :size="14" /> {{ access?.canReplay ? 'Replay' : 'Ask to replay' }}
              </button>
              <form v-else class="ev-replay-form" @submit.prevent="replay">
                <label class="cms-label" :for="`ev-reason-${d.id}`">Why replay it now?</label>
                <textarea :id="`ev-reason-${d.id}`" v-model="reason" class="form-input" rows="2" maxlength="500"
                          placeholder="For example: the webhook endpoint is back up after the outage" />
                <span class="cms-hint">{{ access?.canReplay ? 'Recorded in the audit trail.' : 'Someone else has to approve the replay.' }} At least 10 characters.</span>
                <p v-if="replayError" class="cms-error">{{ replayError }}</p>
                <div class="ev-replay-actions">
                  <button type="button" class="btn btn-secondary btn-sm" :disabled="replaying" @click="replayFor = null">Cancel</button>
                  <button type="submit" class="btn btn-primary btn-sm" :disabled="replaying || !reasonOk">
                    {{ replaying ? 'Sending…' : access?.canReplay ? 'Replay now' : 'Ask for approval' }}
                  </button>
                </div>
              </form>
            </template>
          </div>
        </div>
      </div>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="replaying" @click="closeEvent">Close</button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.ev-stats { grid-template-columns: repeat(auto-fit, minmax(min(100%, 11rem), 1fr)); }
.ev-filters { flex-wrap: wrap; }
.ev-filters .cms-select { width: auto; min-width: 0; flex: 1 1 10rem; }
.ev-search { position: relative; display: flex; align-items: center; flex: 2 1 14rem; min-width: 0; }
.ev-search svg { position: absolute; left: 0.75rem; color: var(--muted-foreground); pointer-events: none; }
.ev-search input { padding-left: 2.25rem; width: 100%; }
.ev-count { margin-left: 0.375rem; }
.ev-list { display: flex; flex-direction: column; gap: 0.5rem; }
.ev-row { display: flex; flex-direction: column; gap: 0.5rem; text-align: left; color: inherit; font: inherit; cursor: pointer; min-width: 0; width: 100%; }
.ev-row:hover, .ev-row:focus-visible { border-color: var(--primary); }
.ev-type { display: flex; flex-direction: column; gap: 0.5rem; min-width: 0; }
.ev-row-main { display: flex; align-items: flex-start; gap: 0.625rem; min-width: 0; }
.ev-row-text { display: flex; flex-direction: column; gap: 0.125rem; min-width: 0; }
.ev-sub { font-size: 0.8125rem; overflow-wrap: anywhere; }
.ev-desc { font-size: 0.875rem; }
.ev-version { font-weight: 400; font-size: 0.8125rem; }
.ev-chips .cms-badge { max-width: 100%; overflow-wrap: anywhere; white-space: normal; }
.ev-error { display: flex; align-items: flex-start; gap: 0.375rem; font-size: 0.8125rem; margin: 0; overflow-wrap: anywhere; }
.ev-danger { color: var(--destructive, #b42318); }
.ev-schema-toggle { align-self: flex-start; }
.ev-json { margin: 0; padding: 0.75rem; border-radius: 0.75rem; background: var(--muted); font-size: 0.75rem; line-height: 1.5; overflow-x: auto; max-height: 22rem; white-space: pre; }
.ev-unknown { margin: 0.5rem 0 0; padding-left: 1.25rem; }
.ev-detail { display: flex; flex-direction: column; gap: 1rem; min-width: 0; }
.ev-facts { display: grid; grid-template-columns: max-content 1fr; gap: 0.375rem 1rem; margin: 0; font-size: 0.875rem; }
.ev-facts dt { color: var(--muted-foreground); }
.ev-facts dd { margin: 0; min-width: 0; overflow-wrap: anywhere; }
.ev-h3 { font-size: 0.9375rem; font-weight: 600; margin: 0 0 0.5rem; }
.ev-delivery { display: flex; flex-direction: column; gap: 0.375rem; padding: 0.75rem 0; border-top: 1px solid var(--border); }
.ev-delivery-head { display: flex; align-items: center; justify-content: space-between; gap: 0.5rem; flex-wrap: wrap; }
.ev-replay { align-self: flex-start; }
.ev-replay-form { display: flex; flex-direction: column; gap: 0.375rem; }
.ev-replay-actions { display: flex; gap: 0.5rem; justify-content: flex-end; flex-wrap: wrap; }
.ev-link { background: none; border: 0; padding: 0; color: var(--primary); cursor: pointer; text-align: left; overflow-wrap: anywhere; font-size: inherit; }
.ev-link:hover { text-decoration: underline; }
@media (max-width: 640px) {
  .ev-facts { grid-template-columns: 1fr; gap: 0.125rem; }
  .ev-facts dd { margin-bottom: 0.375rem; }
}
</style>
