import { STOCK_CATALOG, catalogEntry } from '$lib/markets/catalog';
import type { PricePoint, SearchHit, StockProfile, StockQuote, StockRange } from '$lib/markets/types';
import { MarketError, cached, getJson } from './cache';

/**
 * US stocks from Massive (formerly Polygon.io). The key is read on the server only and sent
 * in the Authorization header, so it never reaches the browser or the page source.
 * The free plan has end-of-day data, so quotes are the close of the latest trading day.
 */

const BASE = 'https://api.polygon.io';
const MIN = 60_000;

function apiKey(): string | null {
  return process.env.MASSIVE_API_KEY || process.env.POLYGON_API_KEY || null;
}

export function stocksAvailable(): boolean {
  return !!apiKey();
}

function call(path: string): Promise<any> {
  const key = apiKey();
  if (!key) throw new MarketError('Stock data is not configured.');
  return getJson(`${BASE}${path}`, { authorization: `Bearer ${key}` });
}

const ymd = (d: Date) => d.toISOString().slice(0, 10);
// daily bars start around midnight New York time, but recent ones are stamped a few hours
// earlier in UTC: shifting by six hours gives the right trading day for both
const barDay = (ms: number) => new Date(ms + 6 * 3_600_000).toISOString().slice(0, 10);

interface Bar {
  o: number;
  h: number;
  l: number;
  c: number;
  v: number;
}

/** The latest trading days with data, newest last (from the S&P 500 fund's daily bars). */
function tradingDays(): Promise<string[]> {
  return cached('stocks:days', 15 * MIN, async () => {
    const to = new Date();
    const from = new Date(Date.now() - 14 * 86_400_000);
    const json = await call(`/v2/aggs/ticker/SPY/range/1/day/${ymd(from)}/${ymd(to)}?adjusted=true&sort=asc&limit=50`);
    const days: string[] = (json.results ?? []).map((b: { t: number }) => barDay(b.t));
    if (days.length < 2) throw new MarketError();
    return days;
  });
}

/** Every US stock's bar for one trading day, in one request. */
function groupedDay(day: string, latest: boolean): Promise<Map<string, Bar>> {
  return cached(`stocks:grouped:${day}`, latest ? 30 * MIN : 24 * 60 * MIN, async () => {
    const json = await call(`/v2/aggs/grouped/locale/us/market/stocks/${day}?adjusted=true`);
    const map = new Map<string, Bar>();
    for (const r of json.results ?? []) map.set(String(r.T), { o: r.o, h: r.h, l: r.l, c: r.c, v: r.v });
    return map;
  });
}

/** Quotes for the given tickers (missing ones are left out). */
export async function getStockQuotes(symbols: string[]): Promise<StockQuote[]> {
  const days = await tradingDays();
  // the newest day can still be empty right after the close: then use the day before
  let i = days.length - 1;
  let latest = await groupedDay(days[i], true);
  if (latest.size === 0 && i > 1) latest = await groupedDay(days[--i], true);
  let j = i - 1;
  let previous = await groupedDay(days[j], false);
  if (previous.size === 0 && j > 0) previous = await groupedDay(days[--j], false);

  const out: StockQuote[] = [];
  for (const symbol of symbols) {
    const bar = latest.get(symbol);
    if (!bar) continue;
    const prev = previous.get(symbol)?.c ?? null;
    const change = prev ? bar.c - prev : null;
    const meta = catalogEntry(symbol);
    out.push({
      symbol,
      name: meta?.name ?? symbol,
      sector: meta?.sector ?? null,
      price: bar.c,
      previousClose: prev,
      change,
      changePercent: prev && change !== null ? (change / prev) * 100 : null,
      open: bar.o,
      high: bar.h,
      low: bar.l,
      volume: bar.v,
      asOf: days[i]
    });
  }
  return out;
}

export async function getStockQuote(symbol: string): Promise<StockQuote | null> {
  return (await getStockQuotes([symbol]))[0] ?? null;
}

export function getCatalogQuotes(): Promise<StockQuote[]> {
  return getStockQuotes(STOCK_CATALOG.map((s) => s.symbol));
}

const RANGE_DAYS: Record<StockRange, number> = { '1M': 31, '3M': 92, '6M': 183, '1Y': 366 };

export function getStockChart(symbol: string, range: StockRange): Promise<PricePoint[]> {
  return cached(`stocks:chart:${symbol}:${range}`, 60 * MIN, async () => {
    const from = new Date(Date.now() - RANGE_DAYS[range] * 86_400_000);
    const json = await call(
      `/v2/aggs/ticker/${encodeURIComponent(symbol)}/range/1/day/${ymd(from)}/${ymd(new Date())}?adjusted=true&sort=asc&limit=500`
    );
    return (json.results ?? []).map((b: { t: number; c: number }) => ({ t: b.t, price: b.c }));
  });
}

export function getStockProfile(symbol: string): Promise<StockProfile | null> {
  return cached(`stocks:profile:${symbol}`, 24 * 60 * MIN, async () => {
    try {
      const r = (await call(`/v3/reference/tickers/${encodeURIComponent(symbol)}`)).results;
      if (!r) return null;
      return {
        symbol: String(r.ticker),
        name: String(r.name ?? symbol),
        description: r.description ?? null,
        homepage: typeof r.homepage_url === 'string' && /^https?:\/\//.test(r.homepage_url) ? r.homepage_url : null,
        marketCap: typeof r.market_cap === 'number' ? r.market_cap : null,
        employees: typeof r.total_employees === 'number' ? r.total_employees : null,
        exchange: r.primary_exchange ?? null,
        listDate: r.list_date ?? null,
        sicDescription: r.sic_description ?? null
      };
    } catch (err) {
      if (err instanceof MarketError && err.status === 404) return null;
      throw err;
    }
  });
}

/** `permit` is asked before calling the provider (a cached answer needs none). */
export function searchStocks(query: string, permit?: () => boolean): Promise<SearchHit[]> {
  const q = query.trim().slice(0, 40);
  if (!q) return Promise.resolve([]);
  return cached(`stocks:search:${q.toLowerCase()}`, 10 * MIN, async () => {
    if (permit && !permit()) throw new MarketError('Search is busy, try again in a moment.', 429);
    const json = await call(`/v3/reference/tickers?search=${encodeURIComponent(q)}&market=stocks&active=true&limit=12`);
    return (json.results ?? [])
      .filter((r: { type?: string }) => r.type === 'CS' || r.type === 'ETF' || r.type === 'ADRC')
      .map((r: { ticker: string; name: string }) => ({ kind: 'stock' as const, id: r.ticker, symbol: r.ticker, name: r.name }));
  });
}
