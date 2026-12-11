import { env } from '$env/dynamic/public';
import type { AssetKind } from './types';

/**
 * Logos from logo.dev. Only the publishable key (pk_…) belongs here: it is meant to appear in
 * image URLs. The secret key (sk_…) must never be used in the site.
 */
const DEFAULT_PUBLISHABLE_KEY = 'pk_YduLGPUOQXWS_vdhm52BAA';

export function logoUrl(kind: AssetKind, ticker: string, size: number): string | null {
  const token = env.PUBLIC_LOGODEV_KEY || DEFAULT_PUBLISHABLE_KEY;
  const sym = ticker.trim().toUpperCase();
  if (!token || !/^[A-Z0-9.\-_]{1,20}$/.test(sym)) return null;
  const path = kind === 'stock' ? `ticker/${sym}` : `crypto/${sym}`;
  // twice the shown size for sharp logos on high-density screens; 404 instead of a monogram,
  // so the next source (or the initials tile) takes over when logo.dev has no logo
  const px = Math.min(Math.max(Math.round(size * 2), 32), 256);
  return `https://img.logo.dev/${path}?token=${encodeURIComponent(token)}&size=${px}&format=png&fallback=404`;
}
