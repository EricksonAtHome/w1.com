import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals }) => {
  const [discoveryFeed, trending] = await Promise.all([
    locals.arabicdiraco.getDiscoveryFeed().catch(() => null),
    locals.arabicdiraco.getTrending().catch(() => [])
  ]);

  return {
    discoveryFeed,
    trending
  };
};
