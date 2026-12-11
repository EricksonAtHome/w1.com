import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals, url }) => {
  const page = parseInt(url.searchParams.get('page') || '1', 10);
  const genre = url.searchParams.get('genre') || undefined;
  const query = url.searchParams.get('q') || undefined;

  const tracksRes = await locals.arabicdiraco.getAudioTracks({
    page,
    pageSize: 20,
    genre,
    query
  }).catch(() => ({ items: [], totalCount: 0 }));

  return {
    tracks: tracksRes.items,
    totalCount: tracksRes.totalCount,
    currentPage: page,
    pageSize: 20,
    selectedGenre: genre,
    searchQuery: query
  };
};
