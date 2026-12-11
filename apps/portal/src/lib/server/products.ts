import type { ResolvedProduct } from '@arabicdiraco/sdk';

/**
 * Finds the product behind a host name in the product registry (the API), and remembers answers for a short time:
 * every page view resolves its host. Unknown hosts are remembered too, so a flood of made-up host names costs one
 * API call per name per period. Nothing about products is hard-coded here.
 */

export class RegistryUnavailable extends Error {}

export type Resolution =
  | { kind: 'product'; product: ResolvedProduct }
  | { kind: 'none' };

export interface ResolverOptions {
  apiUrl: string;
  fetch?: typeof fetch;
  ttlMs?: number;
  maxEntries?: number;
  now?: () => number;
}

/** Lower case, without port or trailing dot; null for anything that isn't a plain host name. */
export function normalizeHost(input: string | null | undefined): string | null {
  if (!input) return null;
  let host = input.trim().toLowerCase();
  if (host.startsWith('[')) return null; // IPv6 literal
  const colon = host.lastIndexOf(':');
  if (colon >= 0) host = host.slice(0, colon);
  host = host.replace(/\.$/, '');
  if (!host || host.length > 253 || !/^[a-z0-9.-]+$/.test(host) || !host.includes('.')) return null;
  return host;
}

/** Hosts that only exist on a developer's machine: *.localhost and *.test. */
export const isLocalHost = (host: string | null | undefined) => !!host && /(^|\.)(localhost|test)$/.test(host);

export function createResolver(options: ResolverOptions) {
  const ttl = options.ttlMs ?? 30_000;
  const max = options.maxEntries ?? 2000;
  const now = options.now ?? Date.now;
  const doFetch = options.fetch ?? fetch;
  const base = options.apiUrl.replace(/\/$/, '');
  const cache = new Map<string, { at: number; value: Resolution }>();
  const pending = new Map<string, Promise<Resolution>>();

  async function lookup(host: string): Promise<Resolution> {
    let res: Response;
    try {
      res = await doFetch(`${base}/api/v1/products/resolve?host=${encodeURIComponent(host)}`, {
        headers: { accept: 'application/json' },
        signal: AbortSignal.timeout(5000)
      });
    } catch (err) {
      throw new RegistryUnavailable(`The product registry could not be reached: ${(err as Error).message}`);
    }
    if (res.status === 404) return { kind: 'none' };
    if (!res.ok) throw new RegistryUnavailable(`The product registry answered ${res.status}.`);
    return { kind: 'product', product: (await res.json()) as ResolvedProduct };
  }

  /** The product for a host; throws RegistryUnavailable when the API can't answer (nothing is cached then). */
  async function resolve(input: string | null | undefined): Promise<Resolution> {
    const host = normalizeHost(input);
    if (!host) return { kind: 'none' };
    const hit = cache.get(host);
    if (hit && now() - hit.at < ttl) return hit.value;
    // One lookup per host at a time, however many requests arrive together.
    let running = pending.get(host);
    if (!running) {
      running = lookup(host).finally(() => pending.delete(host));
      pending.set(host, running);
    }
    const value = await running;
    if (cache.size >= max) cache.clear();
    cache.set(host, { at: now(), value });
    return value;
  }

  return { resolve, clear: () => cache.clear() };
}
