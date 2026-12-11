import type { PageServerLoad } from './$types';
import { SECTORS } from '$lib/markets/catalog';
import { getCatalogQuotes, getStockQuotes, searchStocks, stocksAvailable } from '$lib/server/markets/stocks';
import { getWatchlist } from '$lib/server/markets/watchlist';
import { stockRow, watchedSet } from '$lib/server/markets/rows';
import { assetHref, type AssetRow } from '$lib/markets/types';

export const load: PageServerLoad = async ({ url, locals, depends }) => {
  depends('markets:watchlist');
  const q = (url.searchParams.get('q') ?? '').trim().slice(0, 40);
  const sector = url.searchParams.get('sector') ?? '';
  const watched = watchedSet(locals.user ? await getWatchlist(locals.user.id).catch(() => []) : []);

  if (!stocksAvailable()) return { q, sector, sectors: SECTORS, rows: [] as AssetRow[], asOf: null, failed: true };

  try {
    if (q) {
      const hits = await searchStocks(q);
      const quotes = new Map((await getStockQuotes(hits.map((h) => h.symbol)).catch(() => [])).map((x) => [x.symbol, x]));
      const rows: AssetRow[] = hits.map((h) => {
        const quote = quotes.get(h.symbol);
        return quote
          ? { ...stockRow(quote, watched), name: h.name }
          : { kind: 'stock', id: h.symbol, ticker: h.symbol, name: h.name, image: null, price: null, changePercent: null, href: assetHref('stock', h.symbol), watched: watched.has(`stock:${h.symbol}`) };
      });
      return { q, sector, sectors: SECTORS, rows, asOf: [...quotes.values()][0]?.asOf ?? null, failed: false };
    }
    const quotes = await getCatalogQuotes();
    const rows = quotes.filter((x) => !sector || x.sector === sector).map((x) => stockRow(x, watched));
    return { q, sector, sectors: SECTORS, rows, asOf: quotes[0]?.asOf ?? null, failed: false };
  } catch {
    return { q, sector, sectors: SECTORS, rows: [] as AssetRow[], asOf: null, failed: true };
  }
};
