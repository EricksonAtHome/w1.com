import { env } from '$env/dynamic/private';
import type { Site, SiteBlock, SiteEntry, SitePage } from '@arabicdiraco/sdk';
import { createNavigation } from './navigation';
import { createResolver } from './products';

/** The API, reached server to server. Browsers never call it from the portal. */
export const apiUrl = (env.ARABICDIRACO_API_URL || 'http://localhost:5000').replace(/\/$/, '');

export const products = createResolver({ apiUrl });

/** Menu bar and footer shared by every DIRACO website, as the API gives them for one product. */
export const navigation = createNavigation({ apiUrl });

async function get<T>(path: string, fetchImpl: typeof fetch): Promise<T | null> {
  const res = await fetchImpl(`${apiUrl}${path}`, { headers: { accept: 'application/json' }, signal: AbortSignal.timeout(8000) });
  if (res.status === 404) return null;
  if (!res.ok) throw new Error(`The API answered ${res.status} for ${path}.`);
  return (await res.json()) as T;
}

const enc = encodeURIComponent;

export const content = {
  site: (key: string, lang: string, f: typeof fetch) => get<Site>(`/api/v1/sites/${enc(key)}?lang=${lang}`, f),
  page: (key: string, slug: string, lang: string, f: typeof fetch) =>
    get<SitePage>(`/api/v1/sites/${enc(key)}/pages/${slug.split('/').map(enc).join('/')}?lang=${lang}`, f),
  entries: (key: string, block: SiteBlock, lang: string, f: typeof fetch) =>
    get<SiteEntry[]>(
      `/api/v1/sites/${enc(key)}/entries?collection=${enc(block.collection ?? '')}&featured=${!!block.featuredOnly}&limit=${block.limit ?? 0}&lang=${lang}`,
      f
    )
};

/** The website (from the website content) the product's content module shows, if it uses one. */
export function siteKeyOf(product: App.Locals['product']): string | null {
  const module = product.modules.find((m) => m.key === 'content');
  const key = module?.settings?.siteKey;
  return typeof key === 'string' && key ? key : null;
}
