import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals, url }) => {
  const page = parseInt(url.searchParams.get('page') || '1', 10);
  const category = url.searchParams.get('category') || undefined;
  const query = url.searchParams.get('q') || undefined;

  const podcastsRes = await locals.arabicdiraco.getPodcasts({
    page,
    pageSize: 18,
    category,
    query
  }).catch(() => ({ items: [], totalCount: 0, page: 1, pageSize: 18 }));

  return {
    podcasts: podcastsRes.items,
    totalCount: podcastsRes.totalCount,
    currentPage: page,
    pageSize: 18,
    selectedCategory: category,
    searchQuery: query
  };
};
