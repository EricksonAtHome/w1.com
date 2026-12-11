import type { CryptoCoin, CryptoRange, PricePoint, SearchHit } from '$lib/markets/types';
import { MarketError, cached, getJson } from './cache';

/**
 * Crypto prices from CoinGecko. Works without a key; with COINGECKO_API_KEY (a free demo key)
 * the rate limit is higher. The key stays on the server.
 */

const BASE = 'https://api.coingecko.com/api/v3';
const MIN = 60_000;

function call(path: string): Promise<any> {
  const key = process.env.COINGECKO_API_KEY;
  return getJson(`${BASE}${path}`, key ? { 'x-cg-demo-api-key': key } : {});
}

const num = (v: unknown) => (typeof v === 'number' && Number.isFinite(v) ? v : null);

function toCoin(r: any): CryptoCoin {
  return {
    id: String(r.id),
    symbol: String(r.symbol ?? '').toUpperCase(),
    name: String(r.name ?? r.id),
    image: typeof r.image === 'string' && r.image.startsWith('https://') ? r.image : null,
    price: num(r.current_price) ?? 0,
    change24h: num(r.price_change_percentage_24h_in_currency) ?? num(r.price_change_percentage_24h),
    change7d: num(r.price_change_percentage_7d_in_currency),
    marketCap: num(r.market_cap),
    rank: num(r.market_cap_rank),
    volume24h: num(r.total_volume),
    high24h: num(r.high_24h),
    low24h: num(r.low_24h),
    circulatingSupply: num(r.circulating_supply),
    maxSupply: num(r.max_supply),
    ath: num(r.ath),
    athDate: typeof r.ath_date === 'string' ? r.ath_date : null,
    // every 4th hourly point is plenty for a small sparkline
    sparkline: Array.isArray(r.sparkline_in_7d?.price) ? r.sparkline_in_7d.price.filter((_: number, i: number) => i % 4 === 0) : [],
    updatedAt: typeof r.last_updated === 'string' ? r.last_updated : null
  };
}

/** The top coins by market cap, with a 7-day sparkline. */
export function getTopCoins(): Promise<CryptoCoin[]> {
  return cached('crypto:top', 2 * MIN, async () => {
    const rows = await call('/coins/markets?vs_currency=usd&order=market_cap_desc&per_page=50&page=1&sparkline=true&price_change_percentage=24h,7d');
    if (!Array.isArray(rows)) throw new MarketError();
    return rows.map(toCoin);
  });
}

export async function getCoins(ids: string[]): Promise<CryptoCoin[]> {
  if (!ids.length) return [];
  // most coins people follow are in the top list already: no extra request for those
  const top = await getTopCoins().catch(() => [] as CryptoCoin[]);
  const found = new Map(top.filter((c) => ids.includes(c.id)).map((c) => [c.id, c]));
  const missing = ids.filter((id) => !found.has(id));
  if (missing.length) {
    const key = [...missing].sort().join(',');
    const extra = await cached(`crypto:ids:${key}`, 2 * MIN, async () => {
      const rows = await call(
        `/coins/markets?vs_currency=usd&ids=${encodeURIComponent(key)}&sparkline=true&price_change_percentage=24h,7d`
      );
      return Array.isArray(rows) ? rows.map(toCoin) : [];
    });
    for (const c of extra) found.set(c.id, c);
  }
  return ids.map((id) => found.get(id)).filter((c): c is CryptoCoin => !!c);
}

export async function getCoin(id: string): Promise<CryptoCoin | null> {
  return (await getCoins([id]))[0] ?? null;
}

const RANGE_DAYS: Record<CryptoRange, string> = { '1D': '1', '7D': '7', '1M': '30', '3M': '90', '1Y': '365' };

export function getCoinChart(id: string, range: CryptoRange): Promise<PricePoint[]> {
  return cached(`crypto:chart:${id}:${range}`, range === '1D' ? 5 * MIN : 30 * MIN, async () => {
    const json = await call(`/coins/${encodeURIComponent(id)}/market_chart?vs_currency=usd&days=${RANGE_DAYS[range]}`);
    return (json.prices ?? []).map(([t, price]: [number, number]) => ({ t, price }));
  });
}

/** `permit` is asked before calling the provider (a cached answer needs none). */
export function searchCoins(query: string, permit?: () => boolean): Promise<SearchHit[]> {
  const q = query.trim().slice(0, 40);
  if (!q) return Promise.resolve([]);
  return cached(`crypto:search:${q.toLowerCase()}`, 10 * MIN, async () => {
    if (permit && !permit()) throw new MarketError('Search is busy, try again in a moment.', 429);
    const json = await call(`/search?query=${encodeURIComponent(q)}`);
    return (json.coins ?? []).slice(0, 12).map((c: any) => ({
      kind: 'crypto' as const,
      id: String(c.id),
      symbol: String(c.symbol ?? '').toUpperCase(),
      name: String(c.name ?? c.id),
      image: typeof c.thumb === 'string' && c.thumb.startsWith('https://') ? c.thumb : null
    }));
  });
}
