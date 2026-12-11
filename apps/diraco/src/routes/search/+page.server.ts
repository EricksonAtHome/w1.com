import type { PageServerLoad } from './$types';
import { cmsClient, rethrow, SITE_KEY } from '$lib/server/cms';
import { searchArea, searchSite } from '$lib/search';

export const load: PageServerLoad = async ({ url, fetch, locals }) => {
  const query = (url.searchParams.get('q') ?? '').trim().slice(0, 100);
  const area = searchArea(url.searchParams.get('in'));
  if (!query) return { query, area, results: [] };

  try {
    const client = cmsClient(fetch);
    const [pages, entries] = await Promise.all([client.getSitePages(SITE_KEY, { lang: locals.lang }), client.getSiteEntries(SITE_KEY, { lang: locals.lang })]);
    return { query, area, results: searchSite(query, pages, entries, area) };
  } catch (err) {
    rethrow(err, 'Search');
  }
};
