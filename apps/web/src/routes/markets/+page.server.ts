import type { PageServerLoad } from './$types';
import { INDEX_FUNDS } from '$lib/markets/catalog';
import { getTopCoins } from '$lib/server/markets/crypto';
import { getCatalogQuotes, getStockQuotes, stocksAvailable } from '$lib/server/markets/stocks';
import { getWatchlist } from '$lib/server/markets/watchlist';
import { coinRow, stockRow, watchedSet, watchlistRows } from '$lib/server/markets/rows';
import type { WatchItem } from '$lib/markets/types';

const settled = <T>(r: PromiseSettledResult<T>, fallback: T) => (r.status === 'fulfilled' ? r.value : fallback);

export const load: PageServerLoad = async ({ locals, depends }) => {
  depends('markets:watchlist');
  const items: WatchItem[] = locals.user ? await getWatchlist(locals.user.id).catch(() => []) : [];
  const watched = watchedSet(items);

  const [indices, stocks, coins, mine] = await Promise.allSettled([
    stocksAvailable() ? getStockQuotes(INDEX_FUNDS.map((f) => f.symbol)) : Promise.reject(new Error('off')),
    stocksAvailable() ? getCatalogQuotes() : Promise.reject(new Error('off')),
    getTopCoins(),
    watchlistRows(items)
  ]);

  const quotes = settled(stocks, []);
  const sorted = [...quotes].filter((q) => q.changePercent !== null).sort((a, b) => b.changePercent! - a.changePercent!);

  return {
    indices: settled(indices, []).map((q) => ({ ...q, label: INDEX_FUNDS.find((f) => f.symbol === q.symbol)!.name })),
    asOf: quotes[0]?.asOf ?? null,
    gainers: sorted.slice(0, 4).map((q) => stockRow(q, watched)),
    losers: sorted.slice(-4).reverse().map((q) => stockRow(q, watched)),
    coins: settled(coins, []).slice(0, 8).map((c) => coinRow(c, watched)),
    watchlist: settled(mine, []),
    stocksOk: stocks.status === 'fulfilled' && quotes.length > 0,
    cryptoOk: coins.status === 'fulfilled'
  };
};
