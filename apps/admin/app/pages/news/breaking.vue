<script setup lang="ts">
import { Plus, Zap, X, Search, Check } from 'lucide-vue-next';

const client = useArabicDiracoClient();
const route = useRoute();
const router = useRouter();
const { saveArticle } = useArticleSave();

const breakingNews = ref<any[]>([]);
const isLoading = ref(true);
const notice = ref('');
const error = ref('');

const loadBreaking = async () => {
  isLoading.value = true;
  try {
    breakingNews.value = await client.getBreakingNews(20);
  } catch {
    breakingNews.value = [];
  } finally {
    isLoading.value = false;
  }
};

// ---- remove from the ticker (asks first) ----
const removing = ref<any | null>(null);
const busyId = ref('');

const confirmRemove = async () => {
  const item = removing.value;
  removing.value = null;
  if (!item) return;
  busyId.value = item.id;
  error.value = '';
  try {
    await saveArticle(item.id, { isBreakingNews: false });
    notice.value = `“${item.title}” is no longer in the ticker.`;
    await loadBreaking();
  } catch (err: any) {
    error.value = err?.message || 'Could not remove the story from the ticker.';
  } finally {
    busyId.value = '';
  }
};

// ---- add to the ticker: popup with an article picker ----
const pickerOpen = ref(false);
const pickerQuery = ref('');
const candidates = ref<any[]>([]);
const pickerLoading = ref(false);
const adding = ref('');

const loadCandidates = async () => {
  pickerLoading.value = true;
  try {
    const res = await client.getNews({ page: 1, pageSize: 20, query: pickerQuery.value.trim() || undefined });
    candidates.value = res.items ?? [];
  } catch {
    candidates.value = [];
  } finally {
    pickerLoading.value = false;
  }
};

let pickTimer: ReturnType<typeof setTimeout> | undefined;
watch(pickerQuery, () => {
  clearTimeout(pickTimer);
  pickTimer = setTimeout(loadCandidates, 250);
});

const openPicker = () => {
  pickerOpen.value = true;
  pickerQuery.value = '';
  loadCandidates();
};

const closePicker = () => {
  pickerOpen.value = false;
  // drop ?new=1 so a refresh does not reopen the popup
  if (route.query.new) router.replace({ query: { ...route.query, new: undefined } });
};

const addToTicker = async (article: any) => {
  adding.value = article.id;
  error.value = '';
  try {
    await saveArticle(article.id, { isBreakingNews: true });
    notice.value = `“${article.title}” is now in the breaking-news ticker.`;
    closePicker();
    await loadBreaking();
  } catch (err: any) {
    error.value = err?.message || 'Could not add the story to the ticker.';
  } finally {
    adding.value = '';
  }
};

const timeAgo = (iso?: string) => {
  if (!iso) return '';
  const mins = Math.round((Date.now() - new Date(iso).getTime()) / 60000);
  if (mins < 1) return 'just now';
  if (mins < 60) return `${mins} min ago`;
  const hours = Math.round(mins / 60);
  if (hours < 24) return `${hours} h ago`;
  return new Date(iso).toLocaleDateString();
};

onMounted(async () => {
  await loadBreaking();
  if (route.query.new) openPicker();
});

// "+ New → Breaking news" while already on this page
watch(
  () => route.query.new,
  (v) => {
    if (v && !pickerOpen.value) openPicker();
  },
);
</script>

<template>
  <div class="breaking-page">
    <div class="page-header">
      <div>
        <h1 class="page-title">Breaking News</h1>
        <p class="page-desc">The stories in the red ticker at the top of the website.</p>
      </div>
      <button type="button" class="btn btn-primary" @click="openPicker">
        <Plus :size="16" /> Add to ticker
      </button>
    </div>

    <p v-if="notice" class="notice" role="status">{{ notice }}</p>
    <p v-if="error" class="error" role="alert">{{ error }}</p>

    <div class="card">
      <div class="card-head">
        <h2 class="card-title">In the ticker now</h2>
        <span class="count">{{ breakingNews.length }}</span>
      </div>

      <ul v-if="breakingNews.length" class="headlines">
        <li v-for="item in breakingNews" :key="item.id" class="headline">
          <span class="badge-breaking"><Zap :size="12" /> Breaking</span>
          <span class="headline-main">
            <span class="headline-text">{{ item.title }}</span>
            <span class="headline-meta">{{ timeAgo(item.publishedAtUtc || item.createdAtUtc) }}</span>
          </span>
          <button
            type="button"
            class="btn btn-secondary btn-sm"
            :disabled="busyId === item.id"
            @click="removing = item"
          >
            <X :size="14" /> {{ busyId === item.id ? 'Removing…' : 'Remove' }}
          </button>
        </li>
      </ul>
      <div v-else-if="!isLoading" class="empty">
        <Zap :size="22" />
        <p>No breaking news right now. The ticker is hidden on the website until you add a story.</p>
        <button type="button" class="btn btn-secondary" @click="openPicker"><Plus :size="16" /> Add a story</button>
      </div>
    </div>

    <!-- add popup -->
    <AppModal
      :open="pickerOpen"
      title="Add to the breaking-news ticker"
      description="Pick a published article. It appears in the red ticker on the website right away."
      size="lg"
      :busy="!!adding"
      @close="closePicker"
    >
      <label class="picker-search">
        <Search :size="16" aria-hidden="true" />
        <input v-model="pickerQuery" type="search" placeholder="Search articles by headline…" aria-label="Search articles" autofocus />
      </label>
      <ul class="picker-list">
        <li v-for="a in candidates" :key="a.id">
          <button
            type="button"
            class="picker-row"
            :disabled="a.isBreakingNews || !!adding"
            @click="addToTicker(a)"
          >
            <span class="picker-main">
              <span class="picker-title">{{ a.title }}</span>
              <span class="picker-meta">{{ a.authorName || a.publisher || 'Editorial' }} · {{ timeAgo(a.publishedAtUtc || a.createdAtUtc) }}</span>
            </span>
            <span v-if="a.isBreakingNews" class="picker-state"><Check :size="14" /> In ticker</span>
            <span v-else class="picker-add">{{ adding === a.id ? 'Adding…' : 'Add' }}</span>
          </button>
        </li>
      </ul>
      <p v-if="!pickerLoading && !candidates.length" class="picker-empty">No articles found.</p>
    </AppModal>

    <!-- remove confirmation -->
    <AppModal :open="!!removing" title="Remove from the ticker?" size="sm" @close="removing = null">
      <p class="confirm-text">“{{ removing?.title }}” stays published as a normal article; it only leaves the red ticker.</p>
      <template #footer>
        <button type="button" class="btn btn-secondary" @click="removing = null">Cancel</button>
        <button type="button" class="btn btn-danger" @click="confirmRemove">Remove</button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.breaking-page { display: flex; flex-direction: column; gap: 1.25rem; }
.page-header { display: flex; align-items: center; justify-content: space-between; gap: 1rem; flex-wrap: wrap; }
.page-title { font-size: 1.5rem; font-weight: 700; }
.page-desc { font-size: 0.875rem; color: var(--muted-foreground); }
.notice { padding: 0.625rem 0.875rem; border-radius: var(--radius-md); background: var(--success-bg); color: var(--success); font-size: 0.8125rem; }
.error { padding: 0.625rem 0.875rem; border-radius: var(--radius-md); background: var(--danger-bg); color: var(--destructive); font-size: 0.8125rem; }

.card { background: var(--card); border: 1px solid var(--border); border-radius: var(--radius-lg); padding: 1.25rem; }
.card-head { display: flex; align-items: center; gap: 0.5rem; margin-bottom: 0.75rem; }
.card-title { font-size: 1rem; font-weight: 600; }
.count { min-width: 1.5rem; padding: 0 0.4rem; border-radius: 999px; background: var(--muted); font-size: 0.75rem; font-weight: 600; text-align: center; }

.headlines { list-style: none; }
.headline { display: flex; align-items: center; gap: 0.75rem; padding: 0.75rem 0; border-top: 1px solid var(--border); }
.badge-breaking {
  display: inline-flex; align-items: center; gap: 0.25rem; flex-shrink: 0;
  padding: 0.2rem 0.45rem; border-radius: var(--radius-sm);
  background: var(--danger-bg); color: var(--destructive);
  font-size: 0.6875rem; font-weight: 700; text-transform: uppercase; letter-spacing: 0.03em;
}
.headline-main { flex: 1; min-width: 0; display: flex; flex-direction: column; }
.headline-text { font-weight: 500; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.headline-meta { font-size: 0.75rem; color: var(--muted-foreground); }
.btn-sm { height: 2rem; padding: 0 0.75rem; font-size: 0.8125rem; gap: 0.25rem; }

.empty { display: flex; flex-direction: column; align-items: center; gap: 0.75rem; padding: 2rem 1rem; text-align: center; color: var(--muted-foreground); }

.picker-search {
  display: flex; align-items: center; gap: 0.5rem;
  height: 2.5rem; padding: 0 0.75rem; margin-bottom: 0.75rem;
  border: 1px solid var(--input); border-radius: var(--radius-md); color: var(--muted-foreground);
}
.picker-search:focus-within { border-color: var(--ring); box-shadow: 0 0 0 3px var(--accent-focus); }
.picker-search input { flex: 1; min-width: 0; height: 100%; border: 0; outline: none; background: transparent; color: var(--foreground); }
.picker-list { list-style: none; display: flex; flex-direction: column; gap: 2px; }
.picker-row {
  display: flex; align-items: center; gap: 0.75rem; width: 100%;
  padding: 0.625rem 0.75rem; border-radius: var(--radius-md); text-align: left;
}
.picker-row:hover:not(:disabled) { background: var(--accent); }
.picker-row:disabled { cursor: default; }
.picker-main { flex: 1; min-width: 0; display: flex; flex-direction: column; }
.picker-title { font-weight: 500; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.picker-meta { font-size: 0.75rem; color: var(--muted-foreground); }
.picker-add { flex-shrink: 0; padding: 0.25rem 0.625rem; border-radius: var(--radius-md); background: var(--primary); color: var(--primary-foreground); font-size: 0.75rem; font-weight: 500; }
.picker-state { flex-shrink: 0; display: inline-flex; align-items: center; gap: 0.25rem; font-size: 0.75rem; color: var(--success); }
.picker-empty { padding: 1.5rem 0; text-align: center; color: var(--muted-foreground); }
.confirm-text { color: var(--muted-foreground); font-size: 0.875rem; }

@media (max-width: 640px) {
  .page-header .btn { width: 100%; }
  .headline { flex-wrap: wrap; }
  .headline-main { flex-basis: calc(100% - 7rem); }
}
</style>
