import type { PageServerLoad } from './$types';
import { getFeedNews, mixedPage } from '$lib/server/news/rss';

export const load: PageServerLoad = async ({ locals, params, url }) => {
  const category = params.category;
  const page = Math.max(1, parseInt(url.searchParams.get('page') || '1', 10) || 1);
  const query = url.searchParams.get('q')?.trim() || undefined;
  const pageSize = 12;

  const feed = await getFeedNews({ category, query });

  const [articlesRes, featured] = await Promise.all([
    mixedPage((count) => locals.arabicdiraco.getNews({ category, page: 1, pageSize: count, query }), feed, page, pageSize),
    locals.arabicdiraco.getNews({ category, featuredOnly: true, pageSize: 8 }).catch(() => ({ items: [] }))
  ]);

  return {
    category,
    articles: articlesRes.items,
    featured: featured.items ?? [],
    totalCount: articlesRes.totalCount,
    currentPage: page,
    pageSize,
    query: query ?? ''
  };
};
