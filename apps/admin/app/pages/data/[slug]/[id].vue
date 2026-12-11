<script setup lang="ts">
import { Archive, ArchiveRestore, Copy, EyeOff, GitCompare, History, Lock, RotateCcw, Send, Trash2 } from 'lucide-vue-next';
import type { CmsActivity, CmsCollection, CmsCompare, CmsData, CmsRecord, CmsVersion } from '@arabicdiraco/sdk';

const client = useArabicDiracoClient();
const route = useRoute();
const router = useRouter();
const slug = computed(() => String(route.params.slug));
const id = computed(() => String(route.params.id));
const isNew = computed(() => id.value === 'new');

const collection = ref<CmsCollection | null>(null);
const record = ref<CmsRecord | null>(null);
const form = ref<CmsData>({});
const saved = ref('');
const loading = ref(true);
const busy = ref(false);
const error = ref('');
const errorCode = ref('');
const notice = ref('');
const errors = ref<Record<string, string>>({});

useHead({ title: () => (isNew.value ? `New ${collection.value?.name ?? 'record'}` : record.value?.title ?? 'Record') });

const access = computed(() => record.value?.access);
const lockedByOther = computed(() => !!record.value?.lock && !record.value.lock.isMine);
const canEdit = computed(() =>
  isNew.value ? !!collection.value?.allowedActions.includes('create') : !!access.value?.canUpdate && !lockedByOther.value,
);
const canPublish = computed(() => (isNew.value ? !!collection.value?.allowedActions.includes('publish') : !!access.value?.canPublish));
const drafts = computed(() => collection.value?.settings.drafts !== false);
const dirty = computed(() => JSON.stringify(form.value) !== saved.value);
const visibleFields = computed(() =>
  (collection.value?.fields ?? []).filter((f) => !access.value?.hiddenFields.includes(f.name) && cmsFieldVisible(f, form.value)),
);
const readOnly = (name: string) => !canEdit.value || !!access.value?.readOnlyFields.includes(name);

function applyRecord(r: CmsRecord) {
  record.value = r;
  form.value = cmsClone(r.data);
  saved.value = JSON.stringify(form.value);
  scheduleText.value = toLocal(r.scheduledPublishAtUtc);
  expiryText.value = toLocal(r.expiresAtUtc);
}

async function load() {
  loading.value = true;
  error.value = '';
  try {
    collection.value = await client.cms.collection(slug.value);
    if (isNew.value) {
      const data: CmsData = {};
      for (const f of collection.value.fields) data[f.name] = cmsEmptyValue(f);
      form.value = data;
      saved.value = JSON.stringify(data);
    } else {
      applyRecord(await client.cms.record(slug.value, id.value));
      await Promise.all([loadVersions(), loadActivity(), takeLock()]);
    }
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

// ---- saving ----
function fail(err: unknown, attempted?: ApprovalAction) {
  errors.value = cmsFieldErrors(err);
  errorCode.value = cmsErrorCode(err) ?? '';
  error.value = errorMessage(err);
  // A role allows this only after someone approves it: offer to ask instead.
  if (errorCode.value === 'APPROVAL_REQUIRED' && attempted) openAsk(attempted);
}

// ---- asking for approval (where a role needs someone's yes for deleting or publishing) ----
type ApprovalAction = 'delete' | 'publish' | 'unpublish' | 'archive' | 'unarchive';
const approvalLabels: Record<ApprovalAction, string> = {
  delete: 'Ask to delete', publish: 'Ask to publish', unpublish: 'Ask to unpublish', archive: 'Ask to archive', unarchive: 'Ask to restore',
};
const needsApproval = (action: string) => !!access.value?.needsApproval?.includes(action);
const asking = ref<ApprovalAction | null>(null);
const askReason = ref('');
const askError = ref('');
function openAsk(action: ApprovalAction) {
  asking.value = action;
  askReason.value = '';
  askError.value = '';
}
async function sendAsk() {
  if (!asking.value) return;
  busy.value = true;
  askError.value = '';
  try {
    await client.cms.requestApproval({
      operation: `cms.record.${asking.value}`,
      input: { collection: slug.value, id: id.value },
      reason: askReason.value.trim() || null,
    });
    asking.value = null;
    error.value = '';
    errorCode.value = '';
    notice.value = 'Sent for approval. It is carried out as soon as someone approves it.';
    await loadActivity();
  } catch (err) {
    askError.value = errorMessage(err);
  } finally {
    busy.value = false;
  }
}

async function save(publish = false) {
  if (busy.value) return;
  busy.value = true;
  error.value = '';
  errorCode.value = '';
  notice.value = '';
  errors.value = {};
  try {
    if (isNew.value) {
      const created = await client.cms.createRecord(slug.value, { data: form.value, publish });
      saved.value = JSON.stringify(form.value); // let the route change go through without the unsaved warning
      await router.replace(`/data/${slug.value}/${created.id}`);
      return;
    }
    const r = await client.cms.updateRecord(slug.value, id.value, { data: form.value, publish, baseRevision: record.value?.revision });
    applyRecord(r);
    notice.value = publish ? 'Published.' : drafts.value ? 'Draft saved. The website shows the published version until you publish.' : 'Saved.';
    await Promise.all([loadVersions(), loadActivity()]);
  } catch (err) {
    fail(err);
  } finally {
    busy.value = false;
  }
}

async function act(fn: () => Promise<CmsRecord>, message: string, attempted?: ApprovalAction) {
  busy.value = true;
  error.value = '';
  notice.value = '';
  try {
    applyRecord(await fn());
    notice.value = message;
    await Promise.all([loadVersions(), loadActivity()]);
  } catch (err) {
    fail(err, attempted);
  } finally {
    busy.value = false;
  }
}
const publishNow = () => (dirty.value ? save(true) : act(() => client.cms.publishRecord(slug.value, id.value), 'Published.', 'publish'));
const unpublish = () => act(() => client.cms.unpublishRecord(slug.value, id.value), 'Taken off the website. It is a draft again.', 'unpublish');
const archive = () => act(() => client.cms.archiveRecord(slug.value, id.value), 'Archived and taken off the website.', 'archive');
const unarchive = () => act(() => client.cms.unarchiveRecord(slug.value, id.value), 'Restored as a draft.', 'unarchive');

async function duplicate() {
  busy.value = true;
  try {
    const copy = await client.cms.duplicateRecord(slug.value, id.value);
    await router.push(`/data/${slug.value}/${copy.id}`);
  } catch (err) {
    fail(err);
  } finally {
    busy.value = false;
  }
}

const confirmDelete = ref(false);
async function remove() {
  confirmDelete.value = false;
  busy.value = true;
  try {
    await client.cms.deleteRecord(slug.value, id.value);
    saved.value = JSON.stringify(form.value);
    await router.push(`/data/${slug.value}`);
  } catch (err) {
    fail(err, 'delete');
  } finally {
    busy.value = false;
  }
}

// ---- schedule and expiry ----
const toLocal = (iso?: string | null) => {
  if (!iso) return '';
  const d = new Date(iso);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
};
const scheduleText = ref('');
const expiryText = ref('');
async function saveSchedule() {
  await act(
    () => client.cms.updateRecordMeta(slug.value, id.value, {
      scheduledPublishAt: scheduleText.value ? new Date(scheduleText.value).toISOString() : null,
      clearSchedule: !scheduleText.value,
      expiresAt: expiryText.value ? new Date(expiryText.value).toISOString() : null,
      clearExpiry: !expiryText.value,
    }),
    'Schedule saved.',
  );
}

// ---- versions, compare, activity ----
const versions = ref<CmsVersion[]>([]);
const activity = ref<CmsActivity[]>([]);
async function loadVersions() {
  versions.value = await client.cms.recordVersions(slug.value, id.value).catch(() => []);
}
async function loadActivity() {
  activity.value = await client.cms.activity(slug.value, id.value).catch(() => []);
}
const comparison = ref<CmsCompare | null>(null);
const compareTitle = ref('');
async function compare(from: string | number, to: string | number, title: string) {
  try {
    comparison.value = await client.cms.compare(slug.value, id.value, from, to);
    compareTitle.value = title;
  } catch (err) {
    fail(err);
  }
}
const confirmRestore = ref<CmsVersion | null>(null);
async function restore() {
  const v = confirmRestore.value;
  confirmRestore.value = null;
  if (v) await act(() => client.cms.restoreVersion(slug.value, id.value, v.number), `Version ${v.number} restored as a draft. Publish to put it on the website.`);
}
const kindLabel: Record<string, string> = { create: 'Created', save: 'Saved', publish: 'Published', restore: 'Restored', autosave: 'Autosaved' };
const actionLabel = (a: string) => a.replace(/^cms\.record\./, '').replace(/_/g, ' ');
const pretty = (v: unknown) => (v === undefined ? '—' : typeof v === 'string' ? v : JSON.stringify(v, null, 2));

// ---- editing lock: kept while the page is open ----
let heartbeat: ReturnType<typeof setInterval> | undefined;
async function takeLock(force = false) {
  if (isNew.value || !record.value?.access?.canUpdate) return;
  try {
    const lock = await client.cms.lock(slug.value, id.value, force);
    if (record.value) record.value.lock = lock;
    if (force) notice.value = 'You took over editing.';
  } catch (err) {
    if (cmsErrorCode(err) === 'LOCKED' && record.value) {
      const fresh = await client.cms.record(slug.value, id.value).catch(() => null);
      if (fresh) record.value.lock = fresh.lock;
    } else if (force) fail(err);
  }
}

// ---- leaving with unsaved changes, and Ctrl/Cmd+S ----
onBeforeRouteLeave(() => {
  if (dirty.value && canEdit.value && !window.confirm('You have unsaved changes. Leave without saving?')) return false;
});
const beforeUnload = (e: BeforeUnloadEvent) => {
  if (dirty.value && canEdit.value) e.preventDefault();
};
const onKey = (e: KeyboardEvent) => {
  if ((e.key === 's' || e.key === 'S') && (e.metaKey || e.ctrlKey)) {
    e.preventDefault();
    if (canEdit.value) save(false);
  }
};

onMounted(async () => {
  await load();
  heartbeat = setInterval(() => {
    if (record.value?.lock?.isMine) takeLock();
  }, 45_000);
  window.addEventListener('beforeunload', beforeUnload);
  window.addEventListener('keydown', onKey);
});
onBeforeUnmount(() => {
  clearInterval(heartbeat);
  window.removeEventListener('beforeunload', beforeUnload);
  window.removeEventListener('keydown', onKey);
  if (record.value?.lock?.isMine) client.cms.unlock(slug.value, id.value).catch(() => {});
});
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <div class="cms-crumbs">
          <NuxtLink to="/data">Collections</NuxtLink><span>/</span>
          <NuxtLink :to="`/data/${slug}`">{{ collection?.pluralName ?? slug }}</NuxtLink><span>/</span>
        </div>
        <h1 class="cms-title">{{ isNew ? `New ${collection?.name.toLowerCase() ?? 'record'}` : record?.title ?? '…' }}</h1>
        <div v-if="record" class="cms-chips" style="margin-top: 0.375rem">
          <span class="cms-badge" :class="record.status">{{ cmsStatusLabel[record.status] }}</span>
          <span v-if="record.scheduledPublishAtUtc" class="cms-badge">Publishes {{ cmsDate(record.scheduledPublishAtUtc) }}</span>
          <span v-if="record.isExpired" class="cms-badge danger">Expired</span>
          <span v-if="dirty && canEdit" class="cms-badge changed">Unsaved changes</span>
        </div>
      </div>
      <div v-if="record && !isNew" class="cms-actions">
        <button v-if="access?.canCreate" type="button" class="btn btn-secondary btn-sm" :disabled="busy" @click="duplicate"><Copy :size="15" /> Duplicate</button>
        <button v-if="canPublish && record.publishedAtUtc && record.status !== 'archived' && record.status !== 'draft'" type="button" class="btn btn-secondary btn-sm" :disabled="busy" @click="unpublish"><EyeOff :size="15" /> Unpublish</button>
        <button v-if="access?.canUpdate && record.status !== 'archived'" type="button" class="btn btn-secondary btn-sm" :disabled="busy" @click="archive"><Archive :size="15" /> Archive</button>
        <button v-if="access?.canUpdate && record.status === 'archived'" type="button" class="btn btn-secondary btn-sm" :disabled="busy" @click="unarchive"><ArchiveRestore :size="15" /> Restore</button>
        <button v-if="needsApproval('publish') && record.status !== 'published'" type="button" class="btn btn-secondary btn-sm" :disabled="busy || dirty" :title="dirty ? 'Save your draft first' : undefined" @click="openAsk('publish')"><Send :size="15" /> Ask to publish</button>
        <button v-if="access?.canDelete" type="button" class="btn btn-ghost btn-sm" :disabled="busy" aria-label="Delete" @click="confirmDelete = true"><Trash2 :size="15" /></button>
        <button v-else-if="needsApproval('delete')" type="button" class="btn btn-ghost btn-sm" :disabled="busy" @click="openAsk('delete')"><Trash2 :size="15" /> Ask to delete</button>
      </div>
    </div>

    <div v-if="lockedByOther" class="cms-warning" role="status">
      <span><Lock :size="15" style="vertical-align: -2px" /> {{ record?.lock?.userEmail ?? 'Someone' }} is editing this record. You can read it, but not change it until they finish.</span>
      <button v-if="access?.canPublish" type="button" class="btn btn-secondary btn-sm" @click="takeLock(true)">Take over</button>
    </div>
    <p v-if="notice" class="cms-success" role="status">{{ notice }}</p>
    <div v-if="error" class="cms-error" role="alert">
      {{ error }}
      <button v-if="errorCode === 'REVISION_CONFLICT'" type="button" class="btn btn-secondary btn-sm" style="margin-left: 0.5rem" @click="load">Load their version</button>
    </div>

    <p v-if="loading" class="cms-muted">Loading…</p>
    <div v-else-if="collection" class="cms-editor">
      <form class="cms-card" @submit.prevent="save(false)">
        <div class="cms-form">
          <CmsFieldInput
            v-for="f in visibleFields"
            :key="f.name"
            v-model="form[f.name]"
            :class="`w-${f.width || 'full'}`"
            :field="f"
            :path="f.name"
            :errors="errors"
            :disabled="readOnly(f.name)"
            :relations="record?.relations"
          />
        </div>
        <div v-if="canEdit" class="cms-savebar">
          <span class="cms-muted">{{ dirty ? 'Unsaved changes' : isNew ? 'Not saved yet' : `Saved · revision ${record?.revision}` }} · Ctrl/⌘ S saves</span>
          <div class="cms-actions">
            <button v-if="drafts" type="submit" class="btn btn-secondary" :disabled="busy || (!dirty && !isNew)">{{ busy ? 'Saving…' : 'Save draft' }}</button>
            <button
              v-if="canPublish"
              type="button"
              class="btn btn-primary"
              :disabled="busy || (!isNew && !dirty && record?.status === 'published')"
              @click="isNew ? save(true) : publishNow()"
            >
              {{ drafts ? 'Publish' : 'Save' }}
            </button>
            <button v-else-if="!drafts" type="submit" class="btn btn-primary" :disabled="busy">Save</button>
          </div>
        </div>
      </form>

      <aside v-if="record && !isNew" class="cms-side">
        <section class="cms-card">
          <h2 class="cms-card-title">Details</h2>
          <dl class="cms-meta">
            <dt>Created</dt><dd>{{ cmsDate(record.createdAtUtc) }}</dd>
            <dt>Updated</dt><dd>{{ cmsDate(record.updatedAtUtc) }}</dd>
            <dt>Published</dt><dd>{{ cmsDate(record.publishedAtUtc) }}</dd>
            <dt>Revision</dt><dd>{{ record.revision }}</dd>
            <dt v-if="record.slug">Slug</dt><dd v-if="record.slug" class="cms-mono">{{ record.slug }}</dd>
            <dt>Id</dt><dd class="cms-mono">{{ record.id }}</dd>
          </dl>
          <button v-if="record.publishedData && record.status === 'changed'" type="button" class="btn btn-secondary btn-sm" @click="compare('published', 'current', 'Website version → your draft')">
            <GitCompare :size="15" /> Compare with the website
          </button>
        </section>

        <section v-if="canPublish && record.status !== 'archived'" class="cms-card">
          <h2 class="cms-card-title">Schedule</h2>
          <div class="cms-field">
            <label class="cms-label" for="sched">Publish at</label>
            <input id="sched" v-model="scheduleText" type="datetime-local" class="form-input" />
          </div>
          <div class="cms-field">
            <label class="cms-label" for="expiry">Take off the website at</label>
            <input id="expiry" v-model="expiryText" type="datetime-local" class="form-input" />
          </div>
          <button type="button" class="btn btn-secondary btn-sm" :disabled="busy" @click="saveSchedule">Save schedule</button>
        </section>

        <section class="cms-card">
          <h2 class="cms-card-title"><span><History :size="15" style="vertical-align: -2px" /> Versions</span><span class="cms-muted">{{ versions.length }}</span></h2>
          <div class="cms-list">
            <div v-for="v in versions.slice(0, 12)" :key="v.number" class="cms-list-item">
              <div class="grow">
                <strong>#{{ v.number }} {{ kindLabel[v.kind] ?? v.kind }}</strong>
                <div class="cms-muted">{{ v.authorEmail ?? 'System' }} · {{ cmsDate(v.createdAtUtc) }}</div>
                <div v-if="v.note" class="cms-muted">“{{ v.note }}”</div>
              </div>
              <button type="button" class="cms-icon-btn" :aria-label="`Compare version ${v.number} with the current version`" title="Compare with current" @click="compare(v.number, 'current', `Version ${v.number} → current`)"><GitCompare :size="15" /></button>
              <button v-if="canEdit" type="button" class="cms-icon-btn" :aria-label="`Restore version ${v.number}`" title="Restore" @click="confirmRestore = v"><RotateCcw :size="15" /></button>
            </div>
            <p v-if="!versions.length" class="cms-muted">No versions yet.</p>
          </div>
        </section>

        <section class="cms-card">
          <h2 class="cms-card-title">Activity</h2>
          <div class="cms-list">
            <div v-for="(a, i) in activity.slice(0, 15)" :key="i" class="cms-list-item">
              <div class="grow">
                <strong style="text-transform: capitalize">{{ actionLabel(a.action) }}</strong>
                <div class="cms-muted">{{ a.userEmail }} · {{ cmsDate(a.timestampUtc) }}</div>
              </div>
            </div>
            <p v-if="!activity.length" class="cms-muted">Nothing yet.</p>
          </div>
        </section>
      </aside>
    </div>

    <AppModal :open="!!comparison" :title="compareTitle" description="What changes between the two versions." size="lg" @close="comparison = null">
      <div class="cms-diff">
        <p v-if="!comparison?.changes.length" class="cms-muted">The two versions are the same.</p>
        <div v-for="c in comparison?.changes ?? []" :key="c.path" class="cms-diff-item">
          <div class="cms-diff-path"><span>{{ c.path }}</span><span class="cms-muted">{{ c.change }}</span></div>
          <div v-if="c.change !== 'added'" class="cms-diff-before">− {{ pretty(c.before) }}</div>
          <div v-if="c.change !== 'removed'" class="cms-diff-after">+ {{ pretty(c.after) }}</div>
        </div>
      </div>
    </AppModal>

    <ConfirmDialog
      :is-open="!!confirmRestore"
      title="Restore version"
      :message="`Replace your working copy with version ${confirmRestore?.number}? The website keeps the published version until you publish.`"
      confirm-label="Restore"
      @confirm="restore"
      @cancel="confirmRestore = null"
    />
    <AppModal
      :open="!!asking"
      :title="asking ? approvalLabels[asking] : ''"
      description="Your role needs someone's approval for this. They see the request in Approvals; it is carried out as soon as they approve."
      :busy="busy"
      @close="asking = null"
    >
      <form id="ask-approval" class="cms-form" @submit.prevent="sendAsk">
        <div class="cms-field w-full">
          <label class="cms-label" for="ask-why">Why <span class="cms-muted">(optional)</span></label>
          <textarea id="ask-why" v-model="askReason" class="form-input" rows="3" maxlength="1000" />
        </div>
        <p v-if="asking === 'publish'" class="cms-hint w-full">The saved draft is what gets published.</p>
        <p v-if="askError" class="cms-error w-full">{{ askError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="busy" @click="asking = null">Cancel</button>
        <button type="submit" form="ask-approval" class="btn btn-primary" :disabled="busy"><Send :size="15" /> {{ busy ? 'Sending…' : 'Send request' }}</button>
      </template>
    </AppModal>
    <ConfirmDialog
      :is-open="confirmDelete"
      title="Delete record"
      :message="`Delete “${record?.title}”? It disappears from the admin and from the website.`"
      confirm-label="Delete"
      danger
      @confirm="remove"
      @cancel="confirmDelete = false"
    />
  </div>
</template>
