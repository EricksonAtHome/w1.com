import { error, redirect } from '@sveltejs/kit';
import type { PageServerLoad } from './$types';
import { PRACTICE_SYMBOL, practiceError } from '$lib/server/invest/practice';
import { catalogEntry } from '$lib/markets/catalog';

export const load: PageServerLoad = async ({ params, url, locals, depends, setHeaders }) => {
  depends('invest:instrument');
  setHeaders({ 'cache-control': 'private, no-store' });
  const symbol = params.symbol.toUpperCase();
  if (symbol !== params.symbol) throw redirect(301, `/invest/${encodeURIComponent(symbol)}${url.search}`);
  if (!PRACTICE_SYMBOL.test(symbol)) throw error(404, 'This instrument is not in the practice market.');

  let detail;
  try {
    detail = await locals.arabicdiraco.brokerage.instrument(symbol, 265);
  } catch (err) {
    practiceError(err);
  }
  return {
    symbol,
    detail,
    // a link to the real market page, only for symbols the real-data pages know
    realMarket: catalogEntry(symbol) ? `/markets/stocks/${encodeURIComponent(symbol)}` : null
  };
};
