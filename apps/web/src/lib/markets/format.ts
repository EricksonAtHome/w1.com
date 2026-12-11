/** Number formatting for the market pages (US dollars, as the data providers report). */

export function formatPrice(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—';
  const abs = Math.abs(value);
  const digits = abs >= 1 ? 2 : abs >= 0.01 ? 4 : 6;
  return value.toLocaleString('en-US', { style: 'currency', currency: 'USD', minimumFractionDigits: digits, maximumFractionDigits: digits });
}

export function formatChange(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—';
  const sign = value > 0 ? '+' : value < 0 ? '−' : '';
  return `${sign}${formatPrice(Math.abs(value))}`;
}

export function formatPercent(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—';
  const sign = value > 0 ? '+' : value < 0 ? '−' : '';
  return `${sign}${Math.abs(value).toFixed(2)}%`;
}

/** 1.2K, 3.4M, 5.6B, 7.8T */
export function formatCompact(value: number | null | undefined, currency = true): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—';
  const units: [number, string][] = [
    [1e12, 'T'],
    [1e9, 'B'],
    [1e6, 'M'],
    [1e3, 'K']
  ];
  const abs = Math.abs(value);
  const [div, unit] = units.find(([d]) => abs >= d) ?? [1, ''];
  const n = (value / div).toFixed(abs >= 1e3 ? 2 : 0);
  return `${currency ? '$' : ''}${n}${unit}`;
}

export function trend(value: number | null | undefined): 'up' | 'down' | 'flat' {
  if (!value) return 'flat';
  return value > 0 ? 'up' : 'down';
}

/** "Mon 8 Dec" for a YYYY-MM-DD trading day */
export function tradingDay(iso: string): string {
  const d = new Date(`${iso}T12:00:00Z`);
  return d.toLocaleDateString('en-GB', { weekday: 'short', day: 'numeric', month: 'short', timeZone: 'UTC' });
}

/** Change from the first to the last point of a series, in percent. */
export function seriesChange(points: { price: number }[]): number | null {
  if (points.length < 2 || !points[0].price) return null;
  return ((points[points.length - 1].price - points[0].price) / points[0].price) * 100;
}
