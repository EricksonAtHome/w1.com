import type { PublicNavigation } from '@arabicdiraco/sdk';

/**
 * The menu bar and footer of a product site: the navigation shared by every DIRACO website, as the API gives it for
 * this product (links an administrator hid on it are left out by the server). Answers are kept for 30 seconds, so
 * a saved change shows within that time; when the API can't be reached the last answer stays in use, and before any
 * answer there is none (null).
 */

export interface NavigationOptions {
  apiUrl: string;
  fetch?: typeof fetch;
  ttlMs?: number;
  timeoutMs?: number;
  now?: () => number;
}

function valid(body: unknown): body is PublicNavigation {
  const b = body as PublicNavigation | null;
  return !!b && Array.isArray(b.header) && Array.isArray(b.footer);
}

export function createNavigation(options: NavigationOptions) {
  const ttl = options.ttlMs ?? 30_000;
  const timeout = options.timeoutMs ?? 2_000;
  const now = options.now ?? Date.now;
  const doFetch = options.fetch ?? fetch;
  const base = options.apiUrl.replace(/\/$/, '');
  const cache = new Map<string, { at: number; value: PublicNavigation | null }>();
  const pending = new Map<string, Promise<PublicNavigation | null>>();

  async function load(site: string, lang: string, last: PublicNavigation | null): Promise<PublicNavigation | null> {
    try {
      const res = await doFetch(`${base}/api/v1/navigation/public?site=${encodeURIComponent(site)}&lang=${encodeURIComponent(lang)}`, {
        headers: { accept: 'application/json' },
        signal: AbortSignal.timeout(timeout)
      });
      if (!res.ok) throw new Error(`The API answered ${res.status}.`);
      const body = await res.json();
      return valid(body) ? body : last;
    } catch (err) {
      console.error(`Navigation for "${site}" could not be loaded: ${(err as Error).message}`);
      return last;
    }
  }

  /** The navigation for a site key and language; never throws. */
  async function forSite(site: string, lang: string): Promise<PublicNavigation | null> {
    const key = `${site}|${lang}`;
    const hit = cache.get(key);
    if (hit && now() - hit.at < ttl) return hit.value;
    let running = pending.get(key);
    if (!running) {
      running = load(site, lang, hit?.value ?? null).then((value) => {
        cache.set(key, { at: now(), value });
        return value;
      }).finally(() => pending.delete(key));
      pending.set(key, running);
    }
    return running;
  }

  return { forSite, clear: () => cache.clear() };
}
