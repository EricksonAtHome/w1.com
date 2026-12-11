import type { PageServerLoad } from './$types';
import { assetSuggestions } from '$lib/server/search/suggest';
import { getFeedNews } from '$lib/server/news/rss';
import { listMeetings } from '$lib/server/meetings/store';
import { isUpcoming } from '$lib/meetings/types';
import { norm } from '$lib/search/types';

export const load: PageServerLoad = async ({ locals, url }) => {
  const query = url.searchParams.get('q')?.trim().slice(0, 100) || '';
  const type = url.searchParams.get('type') || undefined;
  const page = parseInt(url.searchParams.get('page') || '1', 10);

  if (!query) {
    return { query: '', type, results: null, assets: [], feed: [], meetings: [] };
  }

  const nq = norm(query);
  const [results, assets, feed, meetings] = await Promise.all([
    locals.arabicdiraco.search(query, type, page).catch(() => ({
      query,
      articles: [],
      podcasts: [],
      episodes: [],
      audio: [],
      books: [],
      creators: [],
      radio: []
    })),
    type ? [] : assetSuggestions(query, 8, 4000),
    type && type !== 'Article' ? [] : getFeedNews({ query }).then((l) => l.slice(0, 9)).catch(() => []),
    type
      ? []
      : listMeetings()
          .then((all) => all.filter((m) => norm(`${m.name} ${m.city ?? ''} ${m.venue ?? ''} ${m.organizer ?? ''}`).includes(nq)))
          .then((l) => l.sort((a, b) => Number(isUpcoming(b)) - Number(isUpcoming(a))).slice(0, 6))
          .catch(() => [])
  ]);

  return { query, type, results, assets, feed, meetings };
};
