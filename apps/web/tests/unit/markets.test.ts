import { afterEach, describe, expect, it } from 'vitest';
import { formatCompact, formatPercent, formatPrice, seriesChange } from '$lib/markets/format';
import { MarketError, cached, clearMarketCache } from '$lib/server/markets/cache';
import { validAsset } from '$lib/server/markets/watchlist';

describe('market formatting', () => {
  it('formats prices, changes and big numbers', () => {
    expect(formatPrice(1234.5)).toBe('$1,234.50');
    expect(formatPrice(0.012345)).toBe('$0.0123');
    expect(formatPrice(null)).toBe('—');
    expect(formatPercent(2.345)).toBe('+2.35%');
    expect(formatPercent(-1.2)).toBe('−1.20%');
    expect(formatCompact(3.51e12)).toBe('$3.51T');
    expect(formatCompact(42_000_000, false)).toBe('42.00M');
    expect(seriesChange([{ price: 100 }, { price: 110 }])).toBeCloseTo(10);
  });
});

describe('market cache', () => {
  afterEach(() => clearMarketCache());

  it('shares one fetch and serves the last good answer when a refresh fails', async () => {
    let calls = 0;
    const load = async () => ++calls;
    const [a, b] = await Promise.all([cached('k', 0, load), cached('k', 0, load)]);
    expect([a, b]).toEqual([1, 1]);
    expect(calls).toBe(1);
    const stale = await cached('k', 0, async () => {
      throw new MarketError();
    });
    expect(stale).toBe(1);
  });

  it('throws when there is nothing to fall back on', async () => {
    await expect(cached('none', 1000, async () => Promise.reject(new MarketError()))).rejects.toBeInstanceOf(MarketError);
  });
});

describe('watchlist input', () => {
  it('accepts tickers and coin ids only', () => {
    expect(validAsset('stock', 'AAPL')).toEqual({ kind: 'stock', symbol: 'AAPL' });
    expect(validAsset('stock', 'BRK.B')).toEqual({ kind: 'stock', symbol: 'BRK.B' });
    expect(validAsset('crypto', 'bitcoin')).toEqual({ kind: 'crypto', symbol: 'bitcoin' });
    expect(validAsset('stock', 'aapl; drop')).toBeNull();
    expect(validAsset('crypto', '../x')).toBeNull();
    expect(validAsset('bond', 'X')).toBeNull();
  });
});
