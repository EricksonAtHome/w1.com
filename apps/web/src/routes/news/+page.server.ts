import type { PageServerLoad } from './$types';
import { getFeedNews, mixedPage } from '$lib/server/news/rss';

export const load: PageServerLoad = async ({ locals, url }) => {
  const page = Math.max(1, parseInt(url.searchParams.get('page') || '1', 10) || 1);
  const tag = url.searchParams.get('tag') || undefined;
  const query = url.searchParams.get('q')?.trim() || undefined;
  const pageSize = 12;

  // outside stories join the mix, except when filtering by one of our tags
  const feed = tag ? [] : await getFeedNews({ query });

  const [articlesRes, featured, breaking] = await Promise.all([
    mixedPage((count) => locals.arabicdiraco.getNews({ page: 1, pageSize: count, tag, query }), feed, page, pageSize),
    locals.arabicdiraco.getFeaturedNews().catch(() => []),
    locals.arabicdiraco.getBreakingNews(5).catch(() => [])
  ]);

  return {
    articles: articlesRes.items,
    totalCount: articlesRes.totalCount,
    currentPage: page,
    pageSize,
    selectedTag: tag,
    query: query ?? '',
    featured,
    breaking
  };
};
