<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import NewsFront from '$components/news/NewsFront.svelte';

  export let data;
</script>

<SeoHead
  title="News & Editorial Reporting — Arabic Diraco"
  description="Independent global journalism, investigative reporting, deep analysis, and breaking world events."
/>

<NewsFront
  title={data.selectedTag ? `#${data.selectedTag}` : 'News'}
  articles={data.articles}
  featured={data.featured}
  breaking={data.breaking}
  totalCount={data.totalCount}
  currentPage={data.currentPage}
  pageSize={data.pageSize}
  query={data.query}
/>
