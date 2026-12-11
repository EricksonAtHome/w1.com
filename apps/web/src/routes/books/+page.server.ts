import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals, url }) => {
  const page = parseInt(url.searchParams.get('page') || '1', 10);
  const genre = url.searchParams.get('genre') || undefined;
  const query = url.searchParams.get('q') || undefined;

  const booksRes = await locals.arabicdiraco.getBooks({
    page,
    pageSize: 18,
    genre,
    query
  }).catch(() => ({ items: [], totalCount: 0 }));

  return {
    books: booksRes.items,
    totalCount: booksRes.totalCount,
    currentPage: page,
    pageSize: 18,
    selectedGenre: genre,
    searchQuery: query
  };
};
