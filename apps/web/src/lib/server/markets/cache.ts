/**
 * Small in-memory cache for market data. The providers' free plans allow only a few
 * requests per minute, so every answer is kept for a while, concurrent requests for the
 * same key share one fetch, and when a refresh fails the last good answer is served.
 */

export class MarketError extends Error {
  constructor(
    message = 'Market data is not available right now.',
    public readonly status = 503
  ) {
    super(message);
  }
}

interface Entry {
  value: unknown;
  freshUntil: number;
  keepUntil: number;
}

const store = new Map<string, Entry>();
const inflight = new Map<string, Promise<unknown>>();
const MAX_ENTRIES = 500;

export async function cached<T>(key: string, ttlMs: number, load: () => Promise<T>, staleMs = 12 * 3_600_000): Promise<T> {
  const now = Date.now();
  const hit = store.get(key);
  if (hit && hit.freshUntil > now) return hit.value as T;

  const running = inflight.get(key);
  if (running) return running as Promise<T>;

  const task = (async () => {
    try {
      const value = await load();
      if (store.size >= MAX_ENTRIES) store.delete(store.keys().next().value as string);
      store.set(key, { value, freshUntil: Date.now() + ttlMs, keepUntil: Date.now() + ttlMs + staleMs });
      return value;
    } catch (err) {
      // provider down or rate limited: fall back to the last good answer
      if (hit && hit.keepUntil > Date.now()) return hit.value as T;
      throw err;
    } finally {
      inflight.delete(key);
    }
  })();
  inflight.set(key, task);
  return task;
}

/** For tests. */
export function clearMarketCache() {
  store.clear();
  inflight.clear();
}

export async function getJson(url: string, headers: Record<string, string> = {}): Promise<any> {
  let res: Response;
  try {
    res = await fetch(url, { headers: { accept: 'application/json', ...headers }, signal: AbortSignal.timeout(12_000) });
  } catch {
    throw new MarketError();
  }
  if (res.status === 404) throw new MarketError('Not found.', 404);
  if (!res.ok) throw new MarketError();
  return res.json();
}
