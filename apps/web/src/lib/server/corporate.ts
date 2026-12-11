import { error, type RequestEvent } from '@sveltejs/kit';
import { ArabicDiracoApiError, type ArabicDiracoClient, type Site, type SiteEntry, type SitePage } from '@arabicdiraco/sdk';
import { collectionKey } from '$lib/corporate/content';

/** CMS site that holds the DIRACO corporate content (Admin > Websites). */
export const CORPORATE_SITE_KEY = process.env.DIRACO_SITE_KEY || 'diraco';

function client(event: RequestEvent): ArabicDiracoClient {
  return event.locals.arabicdiraco;
}

/** A 404 for a missing page or entry, a 503 when the CMS cannot be reached. */
function rethrow(err: unknown, what: string): never {
  if (err instanceof ArabicDiracoApiError && err.statusCode === 404) error(404, `${what} not found`);
  console.error(`[corporate] Could not load ${what}:`, err);
  error(503, 'This page is temporarily unavailable.');
}

async function loadSite(event: RequestEvent): Promise<Site | null> {
  try {
    return await client(event).getSite(CORPORATE_SITE_KEY);
  } catch (err) {
    console.error('[corporate] Could not load the site settings:', err);
    return null;
  }
}

/** A corporate page with the entries of its collection blocks and the site's contact details. */
export async function loadCorporatePage(event: RequestEvent, slug: string) {
  const api = client(event);
  let page: SitePage;
  try {
    page = await api.getSitePage(CORPORATE_SITE_KEY, slug);
  } catch (err) {
    rethrow(err, 'Page');
  }

  const blocks = page.sections.filter((b) => b.type === 'collection' && b.collection);
  const keys = [...new Set(blocks.map(collectionKey))];
  const [site, ...lists] = await Promise.all([
    loadSite(event),
    ...keys.map((key) => {
      const block = blocks.find((b) => collectionKey(b) === key)!;
      return api
        .getSiteEntries(CORPORATE_SITE_KEY, { collection: block.collection, featured: block.featuredOnly, limit: block.limit })
        .catch((err) => {
          console.error(`[corporate] Could not load collection ${block.collection}:`, err);
          return [] as SiteEntry[];
        });
    })
  ]);

  return { page, site, collections: Object.fromEntries(keys.map((key, i) => [key, lists[i] as SiteEntry[]])) };
}

/** A business activity and the other activities. */
export async function loadActivity(event: RequestEvent, slug: string) {
  const api = client(event);
  try {
    const [entry, divisions] = await Promise.all([
      api.getSiteEntry(CORPORATE_SITE_KEY, 'divisions', slug),
      api.getSiteEntries(CORPORATE_SITE_KEY, { collection: 'divisions' })
    ]);
    return { entry, others: divisions.filter((d) => d.id !== entry.id) };
  } catch (err) {
    rethrow(err, 'Activity');
  }
}
