import type { LayoutServerLoad } from './$types';
import { cmsClient, rethrow, SITE_KEY, siteUrl } from '$lib/server/cms';

export const load: LayoutServerLoad = async ({ fetch, setHeaders, locals }) => {
  try {
    const site = await cmsClient(fetch).getSite(SITE_KEY, { lang: locals.lang });
    // Pages show the signed-in user in the header, so they are only cached for anonymous visitors.
    setHeaders({ 'cache-control': locals.user ? 'private, no-store' : 'public, max-age=60', vary: 'cookie' });
    const user = locals.user ? { displayName: locals.user.displayName } : null;
    return { site, siteUrl: siteUrl(), user, lang: locals.lang };
  } catch (err) {
    rethrow(err, 'Site');
  }
};
