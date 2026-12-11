import { ArabicDiracoClient, ArabicDiracoApiError, type SiteBlock, type SiteEntry, type SitePage } from '@arabicdiraco/sdk';
import type { Language } from '$lib/language';
import { error } from '@sveltejs/kit';

/** All content of this website comes from the ArabicDiraco CMS (Admin > Websites). */
export const SITE_KEY = process.env.DIRACO_SITE_KEY || 'diraco';

export function cmsClient(fetchImpl: typeof fetch): ArabicDiracoClient {
  const baseUrl = process.env.INTERNAL_ARABICDIRACO_API_URL || process.env.PUBLIC_ARABICDIRACO_API_URL || 'http://localhost:5000';
  return new ArabicDiracoClient({ baseUrl, customFetch: fetchImpl });
}

export function siteUrl(): string {
  return (process.env.PUBLIC_SITE_URL || '').replace(/\/$/, '');
}

export function isNotFound(err: unknown): boolean {
  return err instanceof ArabicDiracoApiError && err.statusCode === 404;
}

/** Throws a SvelteKit 404 for a missing item and a 503 when the CMS cannot be reached. */
export function rethrow(err: unknown, what: string): never {
  if (isNotFound(err)) error(404, `${what} not found`);
  console.error(`[diraco] Could not load ${what}:`, err);
  error(503, 'The website content is temporarily unavailable.');
}

/** Key of the entry list a collection block needs; blocks with the same query share it. */
export function collectionKey(block: SiteBlock): string {
  return [block.collection, block.featuredOnly ? 'featured' : 'all', block.limit || 0].join(':');
}

/** Loads the entries for every collection block of a page, in parallel. */
export async function loadCollections(client: ArabicDiracoClient, page: SitePage, lang: Language = 'en'): Promise<Record<string, SiteEntry[]>> {
  const blocks = page.sections.filter((b) => b.type === 'collection' && b.collection);
  const keys = [...new Set(blocks.map(collectionKey))];
  const lists = await Promise.all(
    keys.map((key) => {
      const block = blocks.find((b) => collectionKey(b) === key)!;
      return client
        .getSiteEntries(SITE_KEY, { collection: block.collection, featured: block.featuredOnly, limit: block.limit, lang })
        .catch((err) => {
          console.error(`[diraco] Could not load collection ${block.collection}:`, err);
          return [] as SiteEntry[];
        });
    })
  );
  return Object.fromEntries(keys.map((key, i) => [key, lists[i]]));
}

/** A page and the collections it shows, in the visitor's language (English where not translated). */
export async function loadPage(fetchImpl: typeof fetch, slug: string, lang: Language = 'en') {
  const client = cmsClient(fetchImpl);
  let page: SitePage;
  try {
    page = await client.getSitePage(SITE_KEY, slug, { lang });
  } catch (err) {
    rethrow(err, 'Page');
  }
  const collections = await loadCollections(client, page, lang);
  return { page, collections };
}
