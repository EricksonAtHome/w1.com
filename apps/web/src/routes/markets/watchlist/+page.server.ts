import { redirect } from '@sveltejs/kit';
import type { PageServerLoad } from './$types';
import { getWatchlist, watchlistAvailable } from '$lib/server/markets/watchlist';
import { watchlistRows } from '$lib/server/markets/rows';

export const load: PageServerLoad = async ({ locals, depends }) => {
  if (!locals.user) throw redirect(303, '/login?redirectTo=/markets/watchlist');
  depends('markets:watchlist');
  const items = await getWatchlist(locals.user.id).catch(() => []);
  const rows = await watchlistRows(items);
  return {
    available: watchlistAvailable(),
    stocks: rows.filter((r) => r.kind === 'stock'),
    coins: rows.filter((r) => r.kind === 'crypto')
  };
};
