import { describe, expect, it, vi } from 'vitest';
import { createResolver, isLocalHost, normalizeHost, RegistryUnavailable } from './products';

const product = (key: string) => ({
  host: `${key}.diraco.com`,
  primaryHost: `${key}.diraco.com`,
  redirect: false,
  product: { key, name: key, description: null, status: 'active', maintenanceMessage: null },
  settings: {},
  modules: []
});

const ok = (body: unknown) => new Response(JSON.stringify(body), { status: 200, headers: { 'content-type': 'application/json' } });

describe('normalizeHost', () => {
  it.each([
    ['Insure.Diraco.com', 'insure.diraco.com'],
    ['insure.diraco.com:443', 'insure.diraco.com'],
    ['insure.diraco.com.', 'insure.diraco.com'],
    ['car.localhost:3002', 'car.localhost']
  ])('%s → %s', (input, expected) => expect(normalizeHost(input)).toBe(expected));

  it.each([null, '', 'localhost', '[::1]:3002', 'bad host.com', 'a/b.com', 'x'.repeat(250) + '.com'])('refuses %s', (input) =>
    expect(normalizeHost(input as string | null)).toBeNull()
  );
});

describe('createResolver', () => {
  it('asks the registry once per host and period, and again after it', async () => {
    let t = 0;
    const fetch = vi.fn<typeof globalThis.fetch>(async () => ok(product('insure')));
    const r = createResolver({ apiUrl: 'http://api/', fetch, ttlMs: 1000, now: () => t });
    expect((await r.resolve('insure.diraco.com')).kind).toBe('product');
    await r.resolve('INSURE.diraco.com:443');
    expect(fetch).toHaveBeenCalledTimes(1);
    expect(fetch.mock.calls[0][0]).toBe('http://api/api/v1/products/resolve?host=insure.diraco.com');
    t = 1001;
    await r.resolve('insure.diraco.com');
    expect(fetch).toHaveBeenCalledTimes(2);
  });

  it('remembers unknown hosts too', async () => {
    const fetch = vi.fn(async () => new Response('{}', { status: 404 }));
    const r = createResolver({ apiUrl: 'http://api', fetch });
    expect(await r.resolve('nope.diraco.com')).toEqual({ kind: 'none' });
    expect(await r.resolve('nope.diraco.com')).toEqual({ kind: 'none' });
    expect(fetch).toHaveBeenCalledTimes(1);
  });

  it('never asks for host names that are not plain names', async () => {
    const fetch = vi.fn();
    const r = createResolver({ apiUrl: 'http://api', fetch });
    expect(await r.resolve('localhost')).toEqual({ kind: 'none' });
    expect(await r.resolve('[::1]')).toEqual({ kind: 'none' });
    expect(fetch).not.toHaveBeenCalled();
  });

  it('reports an unreachable or failing registry without remembering it', async () => {
    const fetch = vi
      .fn()
      .mockRejectedValueOnce(new Error('ECONNREFUSED'))
      .mockResolvedValueOnce(new Response('', { status: 502 }))
      .mockResolvedValueOnce(ok(product('car')));
    const r = createResolver({ apiUrl: 'http://api', fetch });
    await expect(r.resolve('car.diraco.com')).rejects.toBeInstanceOf(RegistryUnavailable);
    await expect(r.resolve('car.diraco.com')).rejects.toBeInstanceOf(RegistryUnavailable);
    expect((await r.resolve('car.diraco.com')).kind).toBe('product');
    expect(fetch).toHaveBeenCalledTimes(3);
  });

  it('makes one lookup for requests that arrive together', async () => {
    let release!: () => void;
    const gate = new Promise<void>((r) => (release = r));
    const fetch = vi.fn(async () => {
      await gate;
      return ok(product('invest'));
    });
    const r = createResolver({ apiUrl: 'http://api', fetch });
    const all = Promise.all([r.resolve('invest.diraco.com'), r.resolve('invest.diraco.com'), r.resolve('invest.diraco.com')]);
    release();
    const results = await all;
    expect(fetch).toHaveBeenCalledTimes(1);
    expect(results.every((x) => x.kind === 'product')).toBe(true);
  });
});

describe('isLocalHost', () => {
  it.each(['insure.localhost', 'localhost', 'car.test'])('%s is local', (h) => expect(isLocalHost(h)).toBe(true));
  it.each(['insure.diraco.com', 'localhost.diraco.com', 'test.diraco.com', null])('%s is not', (h) => expect(isLocalHost(h)).toBe(false));
});
