import type { PublicNavigation } from '@arabicdiraco/sdk';

/**
 * The menu bar and footer this website shows, from the navigation shared by every DIRACO website (admin: Menu &
 * footer). Answers are kept for 30 seconds, so a saved change shows within that time. When the API cannot be reached
 * the last answer stays in use; before any answer the header and footer show their built-in links (the same links
 * the API starts with).
 */
const TTL_MS = 30_000;
const TIMEOUT_MS = 1_500;

const cache = new Map<string, { at: number; value: PublicNavigation | null }>();
const pending = new Map<string, Promise<PublicNavigation | null>>();

function apiUrl(): string {
  return (process.env.INTERNAL_ARABICDIRACO_API_URL || process.env.PUBLIC_ARABICDIRACO_API_URL || 'http://localhost:5000').replace(/\/$/, '');
}

async function load(site: string, lang: string, last: PublicNavigation | null): Promise<PublicNavigation | null> {
  try {
    const res = await fetch(`${apiUrl()}/api/v1/navigation/public?site=${encodeURIComponent(site)}&lang=${encodeURIComponent(lang)}`, {
      headers: { accept: 'application/json' },
      signal: AbortSignal.timeout(TIMEOUT_MS)
    });
    if (!res.ok) throw new Error(`the API answered ${res.status}`);
    const body = (await res.json()) as PublicNavigation;
    return Array.isArray(body?.header) && Array.isArray(body?.footer) ? body : last;
  } catch (err) {
    console.error(`Navigation could not be loaded: ${(err as Error).message}`);
    return last;
  }
}

/** The shared navigation for this site, or null when the API has never answered. Never throws. */
export function siteNavigation(site = 'main', lang = 'en'): Promise<PublicNavigation | null> {
  const key = `${site}|${lang}`;
  const hit = cache.get(key);
  if (hit && Date.now() - hit.at < TTL_MS) return Promise.resolve(hit.value);
  // One request at a time, however many visitors arrive together.
  let running = pending.get(key);
  if (!running) {
    running = load(site, lang, hit?.value ?? null)
      .then((value) => {
        cache.set(key, { at: Date.now(), value });
        return value;
      })
      .finally(() => pending.delete(key));
    pending.set(key, running);
  }
  return running;
}
