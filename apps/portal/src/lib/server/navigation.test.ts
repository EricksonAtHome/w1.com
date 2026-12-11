import { describe, expect, it, vi } from 'vitest';
import { createNavigation } from './navigation';

const nav = (label: string) => ({ site: 'insure', header: [{ label, href: '/claims', external: false }], footer: [], mainSiteUrl: 'https://diraco.com' });
const ok = (body: unknown) => new Response(JSON.stringify(body), { status: 200, headers: { 'content-type': 'application/json' } });

describe('createNavigation', () => {
  it('asks the API once per site, language and period', async () => {
    let t = 0;
    const fetch = vi.fn<typeof globalThis.fetch>(async () => ok(nav('Claims')));
    const n = createNavigation({ apiUrl: 'http://api/', fetch, ttlMs: 1000, now: () => t });
    expect((await n.forSite('insure', 'en'))?.header[0].label).toBe('Claims');
    await n.forSite('insure', 'en');
    expect(fetch).toHaveBeenCalledTimes(1);
    expect(fetch.mock.calls[0][0]).toBe('http://api/api/v1/navigation/public?site=insure&lang=en');
    await n.forSite('insure', 'ar');
    expect(fetch).toHaveBeenCalledTimes(2);
  });

  it('shares one request between visitors arriving together', async () => {
    const fetch = vi.fn<typeof globalThis.fetch>(async () => ok(nav('Claims')));
    const n = createNavigation({ apiUrl: 'http://api', fetch });
    const [a, b] = await Promise.all([n.forSite('insure', 'en'), n.forSite('insure', 'en')]);
    expect(a).toEqual(b);
    expect(fetch).toHaveBeenCalledTimes(1);
  });

  it('keeps the last answer when the API fails, and is null before any answer', async () => {
    let t = 0;
    const errors = vi.spyOn(console, 'error').mockImplementation(() => {});
    const fetch = vi.fn<typeof globalThis.fetch>(async () => ok(nav('Claims')));
    const n = createNavigation({ apiUrl: 'http://api', fetch, ttlMs: 1000, now: () => t });
    await n.forSite('insure', 'en');

    fetch.mockImplementation(async () => new Response('down', { status: 503 }));
    t = 1001;
    expect((await n.forSite('insure', 'en'))?.header[0].label).toBe('Claims');
    await Promise.resolve();
    t = 1500;
    expect((await n.forSite('insure', 'en'))?.header[0].label).toBe('Claims');

    fetch.mockImplementation(async () => { throw new Error('refused'); });
    expect(await n.forSite('car', 'en')).toBeNull();
    errors.mockRestore();
  });

  it('ignores an answer that is not a navigation', async () => {
    const fetch = vi.fn<typeof globalThis.fetch>(async () => ok({ header: 'x' }));
    expect(await createNavigation({ apiUrl: 'http://api', fetch }).forSite('insure', 'en')).toBeNull();
  });
});
