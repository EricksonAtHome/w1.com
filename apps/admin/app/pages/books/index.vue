<script setup lang="ts">
const client = useArabicDiracoClient();
const books = ref<any[]>([]);

onMounted(async () => {
  try {
    const res = await client.getBooks({ page: 1, pageSize: 20 });
    books.value = res.items;
  } catch {}
});
</script>

<template>
  <div class="page-container">
    <div class="page-header">
      <div>
        <h1 class="page-title">Digital Books & E-Reader Catalog</h1>
        <p class="page-desc">Manage digital books, publications, and chapters</p>
      </div>
    </div>
    <div class="table-container">
      <table class="data-table">
        <thead>
          <tr>
            <th>Book Title</th>
            <th>Author</th>
            <th>Chapters</th>
            <th>Reading Format</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="b in books" :key="b.id">
            <td class="font-semibold">{{ b.title }}</td>
            <td>{{ b.author }}</td>
            <td>{{ b.chapterCount ?? 1 }}</td>
            <td>EPUB / HTML5</td>
          </tr>
          <tr v-if="books.length === 0">
            <td colspan="4" class="empty-cell">No books found in catalog.</td>
          </tr>
        </tbody>
      </table>
    </div>
  </div>
</template>

<style scoped>
.page-container { display: flex; flex-direction: column; gap: 1.25rem; }
.page-title { font-size: 1.5rem; font-weight: 700; color: var(--text-primary); }
.page-desc { font-size: 0.875rem; color: var(--text-muted); }
.table-container { background-color: var(--bg-card); border: 1px solid var(--border-color); border-radius: var(--radius-md); overflow: hidden; }
.data-table { width: 100%; border-collapse: collapse; font-size: 0.875rem; }
th { text-align: left; padding: 0.75rem 1.25rem; font-size: 0.75rem; text-transform: uppercase; color: var(--text-muted); border-bottom: 1px solid var(--border-color); background-color: var(--bg-secondary); }
td { padding: 0.875rem 1.25rem; border-bottom: 1px solid var(--border-color); color: var(--text-secondary); }
.font-semibold { font-weight: 600; color: var(--text-primary); }
.empty-cell { text-align: center; padding: 3rem 0; color: var(--text-muted); }
</style>
