import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals, url }) => {
  const page = parseInt(url.searchParams.get('page') || '1', 10);
  const query = url.searchParams.get('q') || undefined;

  const creatorsRes = await locals.arabicdiraco.getCreators({
    page,
    pageSize: 24,
    query
  }).catch(() => ({ items: [], totalCount: 0 }));

  return {
    creators: creatorsRes.items,
    totalCount: creatorsRes.totalCount,
    currentPage: page,
    pageSize: 24,
    searchQuery: query
  };
};
