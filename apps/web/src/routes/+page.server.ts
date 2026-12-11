import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals }) => {
  const [homeFeed, breakingNews, featuredNews, trending, radioStations] = await Promise.all([
    locals.arabicdiraco.getHomeFeed().catch(() => null),
    locals.arabicdiraco.getBreakingNews(5).catch(() => []),
    locals.arabicdiraco.getFeaturedNews().catch(() => []),
    locals.arabicdiraco.getTrending().catch(() => []),
    locals.arabicdiraco.getRadioStations().catch(() => [])
  ]);

  return {
    homeFeed,
    breakingNews,
    featuredNews,
    trending,
    radioStations
  };
};
