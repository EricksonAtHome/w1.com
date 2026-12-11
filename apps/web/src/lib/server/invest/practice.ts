import { error } from '@sveltejs/kit';
import { ArabicDiracoApiError, type ArabicDiracoClient } from '@arabicdiraco/sdk';

/**
 * The practice market comes from the DIRACO API (simulated prices, simulated broker). It is kept apart from
 * /markets, which shows real market data, so a simulated price is never shown as a real one.
 */
export const PRACTICE_SYMBOL = /^[A-Z0-9][A-Z0-9.\-]{0,11}$/;

/** Turns an API failure into a page error a visitor understands. */
export function practiceError(err: unknown): never {
  if (err instanceof ArabicDiracoApiError) {
    if (err.statusCode === 404) throw error(404, 'This instrument is not in the practice market.');
    if (err.statusCode === 403) throw error(503, 'The practice market is switched off right now.');
  }
  throw error(503, 'The practice market is not available right now. Try again in a minute.');
}

export async function practiceInstruments(api: ArabicDiracoClient) {
  try {
    return await api.brokerage.instruments();
  } catch (err) {
    practiceError(err);
  }
}
