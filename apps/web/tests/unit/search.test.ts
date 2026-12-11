import { describe, expect, it } from 'vitest';
import { matchScore, norm } from '../../src/lib/search/types';

describe('search matching', () => {
  it('puts an exact ticker first', () => {
    const btc = matchScore('btc', 'BTC', 'Bitcoin');
    const other = matchScore('btc', 'BTCB', 'Bitcoin BEP2');
    expect(btc).toBe(100);
    expect(btc).toBeGreaterThan(other);
  });

  it('matches names by their start and by words', () => {
    expect(matchScore('bit', 'BTC', 'Bitcoin')).toBeGreaterThan(0);
    expect(matchScore('cash', 'BCH', 'Bitcoin Cash')).toBeGreaterThan(0);
    expect(matchScore('apple', 'AAPL', 'Apple Inc.')).toBeGreaterThan(matchScore('apple', 'APLE', 'Pineapple Hospitality'));
    expect(matchScore('x', 'BTC', 'Bitcoin')).toBe(0);
  });

  it('ignores case, accents and punctuation', () => {
    expect(norm('  Café-Crème! ')).toBe('cafe creme');
    expect(matchScore('brk.b', 'BRK.B', 'Berkshire Hathaway')).toBe(100);
  });
});
