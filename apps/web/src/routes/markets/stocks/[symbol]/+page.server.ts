import { error, redirect } from '@sveltejs/kit';
import type { PageServerLoad } from './$types';
import { catalogEntry } from '$lib/markets/catalog';
import { STOCK_RANGES, STOCK_SYMBOL, type StockRange } from '$lib/markets/types';
import { getStockChart, getStockProfile, getStockQuote, stocksAvailable } from '$lib/server/markets/stocks';
import { isWatched } from '$lib/server/markets/watchlist';

export const load: PageServerLoad = async ({ params, url, locals, depends }) => {
  depends('markets:watchlist');
  const symbol = params.symbol.toUpperCase();
  if (symbol !== params.symbol) throw redirect(301, `/markets/stocks/${encodeURIComponent(symbol)}${url.search}`);
  if (!STOCK_SYMBOL.test(symbol)) throw error(404, 'This stock does not exist.');
  if (!stocksAvailable()) throw error(503, 'Stock data is not available right now.');

  const asked = (url.searchParams.get('range') ?? '3M').toUpperCase();
  const range: StockRange = (STOCK_RANGES as readonly string[]).includes(asked) ? (asked as StockRange) : '3M';

  const [quote, profile, chart, watched] = await Promise.allSettled([
    getStockQuote(symbol),
    getStockProfile(symbol),
    getStockChart(symbol, range),
    locals.user ? isWatched(locals.user.id, 'stock', symbol) : Promise.resolve(false)
  ]);

  const q = quote.status === 'fulfilled' ? quote.value : null;
  const p = profile.status === 'fulfilled' ? profile.value : null;
  if (!q && !p) {
    // nothing came back: either the ticker is unknown or the provider is down
    if (quote.status === 'rejected' && profile.status === 'rejected') throw error(503, 'Stock data is not available right now.');
    throw error(404, 'This stock does not exist.');
  }

  return {
    symbol,
    name: p?.name ?? catalogEntry(symbol)?.name ?? symbol,
    quote: q,
    profile: p,
    range,
    chart: chart.status === 'fulfilled' ? chart.value : [],
    watched: watched.status === 'fulfilled' ? watched.value : false
  };
};
