import type { PageServerLoad } from './$types';
import { cmsClient, rethrow, SITE_KEY } from '$lib/server/cms';

export const load: PageServerLoad = async ({ fetch, params, locals }) => {
  const client = cmsClient(fetch);
  try {
    const [entry, divisions] = await Promise.all([
      client.getSiteEntry(SITE_KEY, 'divisions', params.slug, { lang: locals.lang }),
      client.getSiteEntries(SITE_KEY, { collection: 'divisions', lang: locals.lang })
    ]);
    return { entry, others: divisions.filter((d) => d.id !== entry.id) };
  } catch (err) {
    rethrow(err, 'Activity');
  }
};
