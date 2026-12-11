/** What the header search suggests while someone types. */

export interface AssetSuggestion {
  kind: 'stock' | 'crypto';
  id: string;
  symbol: string;
  name: string;
  image: string | null;
  price: number | null;
  changePercent: number | null;
  href: string;
}

export interface StorySuggestion {
  title: string;
  href: string;
  external: boolean;
  source: string;
  date: string;
  image: string | null;
}

export interface MeetingSuggestion {
  name: string;
  href: string;
  date: string;
  place: string;
}

export interface PageSuggestion {
  label: string;
  hint: string;
  href: string;
}

export interface Suggestions {
  q: string;
  assets: AssetSuggestion[];
  stories: StorySuggestion[];
  meetings: MeetingSuggestion[];
  pages: PageSuggestion[];
}

export const EMPTY_SUGGESTIONS: Suggestions = { q: '', assets: [], stories: [], meetings: [], pages: [] };

/** Normalise for matching: lower case, accents and punctuation off. */
export function norm(s: string): string {
  return s
    .toLowerCase()
    .normalize('NFKD')
    .replace(/[̀-ͯ]/g, '')
    .replace(/[^a-z0-9؀-ۿ]+/g, ' ')
    .trim();
}

/**
 * How well an item matches the query, 0 = not at all. An exact ticker wins ("btc" →
 * Bitcoin), then a ticker or name that starts with the query, then a word in the name.
 */
export function matchScore(q: string, symbol: string, name: string): number {
  const nq = norm(q);
  if (!nq) return 0;
  const sym = norm(symbol);
  const nm = norm(name);
  if (sym === nq) return 100;
  if (nm === nq) return 95;
  if (sym.startsWith(nq)) return 80 - Math.min(sym.length - nq.length, 10);
  if (nm.startsWith(nq)) return 70;
  if (nm.split(' ').some((w) => w.startsWith(nq))) return 55;
  if (nq.length >= 4 && nm.includes(nq)) return 40;
  return 0;
}
