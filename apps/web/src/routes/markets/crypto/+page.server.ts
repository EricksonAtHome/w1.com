import type { PageServerLoad } from './$types';
import { getCoins, getTopCoins, searchCoins } from '$lib/server/markets/crypto';
import { getWatchlist } from '$lib/server/markets/watchlist';
import { coinRow, watchedSet } from '$lib/server/markets/rows';
import { assetHref, type AssetRow } from '$lib/markets/types';

export const load: PageServerLoad = async ({ url, locals, depends }) => {
  depends('markets:watchlist');
  const q = (url.searchParams.get('q') ?? '').trim().slice(0, 40);
  const watched = watchedSet(locals.user ? await getWatchlist(locals.user.id).catch(() => []) : []);

  try {
    if (q) {
      const hits = await searchCoins(q);
      const coins = new Map((await getCoins(hits.map((h) => h.id)).catch(() => [])).map((c) => [c.id, c]));
      const rows: AssetRow[] = hits.map((h) => {
        const c = coins.get(h.id);
        return c
          ? coinRow(c, watched)
          : { kind: 'crypto', id: h.id, ticker: h.symbol, name: h.name, image: h.image ?? null, price: null, changePercent: null, href: assetHref('crypto', h.id), watched: watched.has(`crypto:${h.id}`) };
      });
      return { q, rows, failed: false };
    }
    return { q, rows: (await getTopCoins()).map((c) => coinRow(c, watched)), failed: false };
  } catch {
    return { q, rows: [] as AssetRow[], failed: true };
  }
};
