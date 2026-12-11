<script setup lang="ts">
const client = useArabicDiracoClient();

const articles = ref<any[]>([]);
const totalCount = ref(0);
const page = ref(1);
const pageSize = 15;
const route = useRoute();
const searchQuery = ref(typeof route.query.q === 'string' ? route.query.q : '');
const statusFilter = ref<string>('');
const isLoading = ref(true);

const loadArticles = async () => {
  isLoading.value = true;
  try {
    const res = await client.getNews({
      page: page.value,
      pageSize,
      query: searchQuery.value || undefined,
    });
    articles.value = res.items;
    totalCount.value = res.totalCount;
  } finally {
    isLoading.value = false;
  }
};

// ---- quick edit popup ----
const { saveArticle } = useArticleSave();
const editing = ref<any | null>(null);
const form = reactive({ title: '', summary: '', isBreakingNews: false, isFeatured: false });
const saving = ref(false);
const saveError = ref('');
const notice = ref('');

const openEdit = (article: any) => {
  editing.value = article;
  form.title = article.title || '';
  form.summary = article.summary || '';
  form.isBreakingNews = !!article.isBreakingNews;
  form.isFeatured = !!article.isFeatured;
  saveError.value = '';
};

const submitEdit = async () => {
  if (!editing.value || !form.title.trim()) return;
  saving.value = true;
  saveError.value = '';
  try {
    await saveArticle(editing.value.id, {
      title: form.title.trim(),
      summary: form.summary.trim(),
      isBreakingNews: form.isBreakingNews,
      isFeatured: form.isFeatured,
    });
    notice.value = `Saved “${form.title.trim()}”.`;
    editing.value = null;
    await loadArticles();
  } catch (err: any) {
    saveError.value = err?.message || 'Could not save the article.';
  } finally {
    saving.value = false;
  }
};

const handlePageChange = (newPage: number) => {
  page.value = newPage;
  loadArticles();
};

onMounted(() => {
  loadArticles();
});
</script>

<template>
  <div class="news-page">
    <div class="page-header">
      <div>
        <h1 class="page-title">Editorial News Articles</h1>
        <p class="page-desc">Manage editorial workflow, review drafts, and publish stories</p>
      </div>
      <NuxtLink to="/news/new" class="btn btn-primary">+ Create Article</NuxtLink>
    </div>

    <FilterBar v-model="searchQuery" placeholder="Filter articles by title or keyword..." @search="loadArticles" />

    <p v-if="notice" class="notice" role="status">{{ notice }}</p>

    <div class="table-container">
      <table class="data-table">
        <thead>
          <tr>
            <th>Title</th>
            <th>Author</th>
            <th>Status</th>
            <th>Published Date</th>
            <th class="text-right">Actions</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="article in articles" :key="article.id">
            <td class="cell-title">
              <span class="title-text">{{ article.title }}</span>
              <span v-if="article.isBreakingNews" class="badge-breaking">Breaking</span>
            </td>
            <td>{{ article.creator?.displayName || article.creator?.username || 'Editorial' }}</td>
            <td>
              <StatusBadge :status="article.status" />
            </td>
            <td>{{ new Date(article.publishedAtUtc || article.createdAtUtc).toLocaleDateString() }}</td>
            <td class="text-right">
              <button type="button" class="action-btn" @click="openEdit(article)">Quick edit</button>
            </td>
          </tr>
          <tr v-if="articles.length === 0 && !isLoading">
            <td colspan="5" class="empty-cell">No articles found matching criteria.</td>
          </tr>
        </tbody>
      </table>
      <Pagination
        :page="page"
        :page-size="pageSize"
        :total-count="totalCount"
        @change="handlePageChange"
      />
    </div>

    <AppModal
      :open="!!editing"
      title="Quick edit"
      description="Change the headline, summary and where the story appears."
      :busy="saving"
      @close="editing = null"
    >
      <form id="quick-edit" class="qe" @submit.prevent="submitEdit">
        <label class="qe-field">
          <span>Headline</span>
          <input v-model="form.title" class="form-input" required maxlength="300" />
        </label>
        <label class="qe-field">
          <span>Summary</span>
          <textarea v-model="form.summary" class="form-input" rows="3" maxlength="1000"></textarea>
        </label>
        <label class="qe-check">
          <input v-model="form.isBreakingNews" type="checkbox" />
          <span><strong>Breaking news</strong> — show it in the red ticker on the website</span>
        </label>
        <label class="qe-check">
          <input v-model="form.isFeatured" type="checkbox" />
          <span><strong>Featured</strong> — highlight it on the home page</span>
        </label>
        <p v-if="saveError" class="qe-error" role="alert">{{ saveError }}</p>
      </form>
      <template #footer>
        <button type="button" class="btn btn-secondary" :disabled="saving" @click="editing = null">Cancel</button>
        <button type="submit" form="quick-edit" class="btn btn-primary" :disabled="saving || !form.title.trim()">
          {{ saving ? 'Saving…' : 'Save changes' }}
        </button>
      </template>
    </AppModal>
  </div>
</template>

<style scoped>
.notice { padding: 0.625rem 0.875rem; border-radius: var(--radius-md); background: var(--success-bg); color: var(--success); font-size: 0.8125rem; }
.qe { display: flex; flex-direction: column; gap: 0.875rem; }
.qe-field { display: flex; flex-direction: column; gap: 0.375rem; font-size: 0.8125rem; font-weight: 500; }
.qe-check { display: flex; align-items: flex-start; gap: 0.5rem; font-size: 0.8125rem; color: var(--muted-foreground); cursor: pointer; }
.qe-check input { margin-top: 0.2rem; accent-color: var(--primary); }
.qe-check strong { color: var(--foreground); font-weight: 500; }
.qe-error { color: var(--destructive); font-size: 0.8125rem; }
.news-page {
  display: flex;
  flex-direction: column;
  gap: 1.25rem;
}
.page-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
}
.page-title {
  font-size: 1.5rem;
  font-weight: 700;
  color: var(--text-primary);
}
.page-desc {
  font-size: 0.875rem;
  color: var(--text-muted);
}
.btn-primary {
  padding: 0.5rem 1rem;
  background-color: var(--accent-primary);
  color: var(--primary-foreground);
  border-radius: var(--radius-md);
  font-size: 0.875rem;
  font-weight: 500;
}
.table-container {
  background-color: var(--bg-card);
  border: 1px solid var(--border-color);
  border-radius: var(--radius-md);
  overflow: hidden;
}
.data-table {
  width: 100%;
  border-collapse: collapse;
  font-size: 0.875rem;
}
th {
  text-align: left;
  padding: 0.75rem 1.25rem;
  font-size: 0.75rem;
  text-transform: uppercase;
  letter-spacing: 0.05em;
  color: var(--text-muted);
  border-bottom: 1px solid var(--border-color);
  background-color: var(--bg-secondary);
}
td {
  padding: 0.875rem 1.25rem;
  border-bottom: 1px solid var(--border-color);
  color: var(--text-secondary);
}
.cell-title {
  color: var(--text-primary);
  font-weight: 500;
  display: flex;
  align-items: center;
  gap: 0.5rem;
}
.badge-breaking {
  background-color: var(--danger-bg);
  color: var(--danger);
  font-size: 0.6875rem;
  padding: 0.15rem 0.4rem;
  border-radius: var(--radius-sm);
  font-weight: 700;
}
.text-right {
  text-align: right;
}
.action-btn {
  color: var(--accent-primary);
  font-weight: 500;
  padding: 0.25rem 0.5rem;
  border-radius: var(--radius-sm);
}
.action-btn:hover {
  background-color: var(--bg-tertiary);
}
.empty-cell {
  text-align: center;
  padding: 3rem 0;
  color: var(--text-muted);
}
</style>
