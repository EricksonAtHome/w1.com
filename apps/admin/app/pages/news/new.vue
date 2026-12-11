<script setup lang="ts">
const client = useArabicDiracoClient();

const title = ref('');
const summary = ref('');
const content = ref('');
const isSubmitting = ref(false);

const handleSave = async (status: number) => {
  if (!title.value.trim()) return;
  isSubmitting.value = true;
  try {
    await client.createArticle({
      title: title.value,
      summary: summary.value,
      content: content.value,
      status,
      isProfessionalNews: true
    });
    await navigateTo('/news');
  } catch (err: any) {
    alert('Failed to save article: ' + err.message);
  } finally {
    isSubmitting.value = false;
  }
};
</script>

<template>
  <div class="editor-page">
    <div class="page-header">
      <div>
        <h1 class="page-title">Create News Article</h1>
        <p class="page-desc">Draft or publish a professional editorial piece</p>
      </div>
      <div class="header-actions">
        <button class="btn btn-secondary" :disabled="isSubmitting" @click="handleSave(0)">Save Draft</button>
        <button class="btn btn-primary" :disabled="isSubmitting" @click="handleSave(4)">Publish Now</button>
      </div>
    </div>

    <div class="editor-card">
      <div class="form-group">
        <label class="form-label">Article Headline</label>
        <input v-model="title" type="text" class="form-input" placeholder="Compelling story headline..." />
      </div>

      <div class="form-group">
        <label class="form-label">Subheadline / Executive Summary</label>
        <textarea v-model="summary" rows="2" class="form-input" placeholder="Brief summary of the article..."></textarea>
      </div>

      <div class="form-group">
        <label class="form-label">Story Body Content (Markdown supported)</label>
        <textarea v-model="content" rows="12" class="form-input font-mono" placeholder="Write full article body here..."></textarea>
      </div>
    </div>
  </div>
</template>

<style scoped>
.editor-page { display: flex; flex-direction: column; gap: 1.5rem; }
.page-header { display: flex; align-items: center; justify-content: space-between; }
.page-title { font-size: 1.5rem; font-weight: 700; color: var(--text-primary); }
.page-desc { font-size: 0.875rem; color: var(--text-muted); }
.header-actions { display: flex; gap: 0.75rem; }
.editor-card { background-color: var(--bg-card); border: 1px solid var(--border-color); border-radius: var(--radius-md); padding: 1.5rem; display: flex; flex-direction: column; gap: 1.25rem; }
.form-group { display: flex; flex-direction: column; gap: 0.35rem; }
.form-label { font-size: 0.8125rem; font-weight: 500; color: var(--text-secondary); }
.form-input { padding: 0.65rem 0.875rem; background-color: var(--bg-secondary); border: 1px solid var(--border-color); border-radius: var(--radius-md); color: var(--text-primary); font-size: 0.875rem; outline: none; }
.form-input:focus { border-color: var(--accent-primary); }
.font-mono { font-family: var(--font-mono); }
.btn { padding: 0.5rem 1rem; border-radius: var(--radius-md); font-size: 0.875rem; font-weight: 500; }
.btn-primary { background-color: var(--accent-primary); color: var(--primary-foreground); }
.btn-secondary { background-color: var(--bg-tertiary); color: var(--text-primary); border: 1px solid var(--border-color); }
</style>
