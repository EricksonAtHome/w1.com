<script lang="ts">
  import SeoHead from '$components/common/SeoHead.svelte';
  import NewsFront from '$components/news/NewsFront.svelte';
  import { newsCategories } from '$lib/news/articleView';

  export let data;

  $: known = newsCategories.find((c) => c.slug === data.category);
  $: categoryName = known?.name ?? data.category.charAt(0).toUpperCase() + data.category.slice(1).replace(/-/g, ' ');
</script>

<SeoHead
  title="{categoryName} News & Analysis — Arabic Diraco"
  description="The latest {categoryName} news, in-depth reports, investigative features, and editorial perspectives from Arabic Diraco."
/>

<NewsFront
  title={categoryName}
  category={data.category}
  articles={data.articles}
  featured={data.featured}
  totalCount={data.totalCount}
  currentPage={data.currentPage}
  pageSize={data.pageSize}
  query={data.query}
/>
