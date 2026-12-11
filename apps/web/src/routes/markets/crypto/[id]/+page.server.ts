import { error } from '@sveltejs/kit';
import type { PageServerLoad } from './$types';
import { COIN_ID, CRYPTO_RANGES, type CryptoRange } from '$lib/markets/types';
import { getCoin, getCoinChart } from '$lib/server/markets/crypto';
import { isWatched } from '$lib/server/markets/watchlist';

export const load: PageServerLoad = async ({ params, url, locals, depends }) => {
  depends('markets:watchlist');
  const id = params.id.toLowerCase();
  if (!COIN_ID.test(id)) throw error(404, 'This coin does not exist.');

  const asked = (url.searchParams.get('range') ?? '7D').toUpperCase();
  const range: CryptoRange = (CRYPTO_RANGES as readonly string[]).includes(asked) ? (asked as CryptoRange) : '7D';

  let coin;
  try {
    coin = await getCoin(id);
  } catch {
    throw error(503, 'Crypto data is not available right now.');
  }
  if (!coin) throw error(404, 'This coin does not exist.');

  const [chart, watched] = await Promise.allSettled([
    getCoinChart(id, range),
    locals.user ? isWatched(locals.user.id, 'crypto', id) : Promise.resolve(false)
  ]);

  return {
    coin,
    range,
    chart: chart.status === 'fulfilled' ? chart.value : [],
    watched: watched.status === 'fulfilled' ? watched.value : false
  };
};
