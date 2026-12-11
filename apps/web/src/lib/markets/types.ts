/** Shapes shared by the market pages and their server loaders. */

export type AssetKind = 'stock' | 'crypto';

export interface StockQuote {
  symbol: string;
  name: string;
  sector: string | null;
  /** close of the latest trading day the data plan includes */
  price: number;
  previousClose: number | null;
  change: number | null;
  changePercent: number | null;
  open: number;
  high: number;
  low: number;
  volume: number;
  /** trading day of `price`, YYYY-MM-DD */
  asOf: string;
}

export interface StockProfile {
  symbol: string;
  name: string;
  description: string | null;
  homepage: string | null;
  marketCap: number | null;
  employees: number | null;
  exchange: string | null;
  listDate: string | null;
  sicDescription: string | null;
}

export interface CryptoCoin {
  id: string;
  symbol: string;
  name: string;
  image: string | null;
  price: number;
  change24h: number | null;
  change7d: number | null;
  marketCap: number | null;
  rank: number | null;
  volume24h: number | null;
  high24h: number | null;
  low24h: number | null;
  circulatingSupply: number | null;
  maxSupply: number | null;
  ath: number | null;
  athDate: string | null;
  sparkline: number[];
  updatedAt: string | null;
}

export interface PricePoint {
  /** epoch milliseconds */
  t: number;
  price: number;
}

export interface SearchHit {
  kind: AssetKind;
  id: string;
  symbol: string;
  name: string;
  image?: string | null;
}

export interface WatchItem {
  kind: AssetKind;
  /** ticker for stocks, CoinGecko id for crypto */
  symbol: string;
  name: string;
  addedAt: string;
}

export const STOCK_RANGES = ['1M', '3M', '6M', '1Y'] as const;
export type StockRange = (typeof STOCK_RANGES)[number];

export const CRYPTO_RANGES = ['1D', '7D', '1M', '3M', '1Y'] as const;
export type CryptoRange = (typeof CRYPTO_RANGES)[number];

export const STOCK_SYMBOL = /^[A-Z][A-Z0-9.]{0,9}$/;
export const COIN_ID = /^[a-z0-9][a-z0-9-]{0,79}$/;

/** One line in an asset table (stocks and coins look the same there). */
export interface AssetRow {
  kind: AssetKind;
  /** ticker for stocks, CoinGecko id for crypto */
  id: string;
  ticker: string;
  name: string;
  image: string | null;
  price: number | null;
  changePercent: number | null;
  /** second figure: 7-day change for coins */
  change7d?: number | null;
  marketCap?: number | null;
  volume?: number | null;
  sector?: string | null;
  sparkline?: number[];
  href: string;
  watched: boolean;
}

export function assetHref(kind: AssetKind, id: string): string {
  return kind === 'stock' ? `/markets/stocks/${encodeURIComponent(id)}` : `/markets/crypto/${encodeURIComponent(id)}`;
}
