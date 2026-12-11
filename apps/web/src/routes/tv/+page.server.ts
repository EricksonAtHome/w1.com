import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals }) => {
  const [latest, featured] = await Promise.all([
    locals.arabicdiraco.getNews({ pageSize: 6 }).catch(() => ({ items: [] })),
    locals.arabicdiraco.getFeaturedNews().catch(() => [])
  ]);

  return {
    latest: latest.items ?? [],
    featured: featured.slice(0, 8)
  };
};
