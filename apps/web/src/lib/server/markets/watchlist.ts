import { ensureSiteSchema, getTurso, isTursoConfigured } from '../turso';
import { COIN_ID, STOCK_SYMBOL, type AssetKind, type WatchItem } from '$lib/markets/types';
import { MarketError } from './cache';

/** A member's followed stocks and coins, kept in the site database. */

const MAX_ITEMS = 100;

export function watchlistAvailable(): boolean {
  return isTursoConfigured();
}

export function validAsset(kind: unknown, symbol: unknown): { kind: AssetKind; symbol: string } | null {
  if (kind === 'stock' && typeof symbol === 'string' && STOCK_SYMBOL.test(symbol)) return { kind, symbol };
  if (kind === 'crypto' && typeof symbol === 'string' && COIN_ID.test(symbol)) return { kind, symbol };
  return null;
}

async function db() {
  if (!isTursoConfigured()) throw new MarketError('The watchlist is not available right now.');
  await ensureSiteSchema();
  return getTurso();
}

export async function getWatchlist(userId: string): Promise<WatchItem[]> {
  if (!isTursoConfigured()) return [];
  const client = await db();
  const res = await client.execute({
    sql: 'SELECT kind, symbol, name, created_at FROM site_watchlist WHERE user_id = ? ORDER BY created_at DESC',
    args: [userId]
  });
  return res.rows.map((r) => {
    const row = r as unknown as Record<string, unknown>;
    return { kind: row.kind as AssetKind, symbol: String(row.symbol), name: String(row.name), addedAt: String(row.created_at) };
  });
}

export async function isWatched(userId: string, kind: AssetKind, symbol: string): Promise<boolean> {
  if (!isTursoConfigured()) return false;
  const client = await db();
  const res = await client.execute({
    sql: 'SELECT 1 FROM site_watchlist WHERE user_id = ? AND kind = ? AND symbol = ? LIMIT 1',
    args: [userId, kind, symbol]
  });
  return !!res.rows[0];
}

export async function addToWatchlist(userId: string, kind: AssetKind, symbol: string, name: string): Promise<void> {
  const client = await db();
  const count = await client.execute({ sql: 'SELECT COUNT(*) AS n FROM site_watchlist WHERE user_id = ?', args: [userId] });
  if (Number((count.rows[0] as unknown as Record<string, unknown>)?.n ?? 0) >= MAX_ITEMS) {
    throw new MarketError(`You can follow up to ${MAX_ITEMS} items.`, 400);
  }
  await client.execute({
    sql: `INSERT INTO site_watchlist (user_id, kind, symbol, name, created_at) VALUES (?, ?, ?, ?, ?)
          ON CONFLICT (user_id, kind, symbol) DO NOTHING`,
    args: [userId, kind, symbol, name.slice(0, 120), new Date().toISOString()]
  });
}

export async function removeFromWatchlist(userId: string, kind: AssetKind, symbol: string): Promise<void> {
  const client = await db();
  await client.execute({
    sql: 'DELETE FROM site_watchlist WHERE user_id = ? AND kind = ? AND symbol = ?',
    args: [userId, kind, symbol]
  });
}
