/**
 * Live suggestions for the header search: coins and stocks with their price, stories
 * (ours and from the news feeds), meetings and site sections. Every source is optional
 * and time-boxed, so a slow provider never holds up the list.
 */
import type { ArabicDiracoClient, Article } from '@arabicdiraco/sdk';
import { INDEX_FUNDS, STOCK_CATALOG } from '$lib/markets/catalog';
import { assetHref, type CryptoCoin } from '$lib/markets/types';
import { meetingPlace, meetingWhen, isUpcoming } from '$lib/meetings/types';
import { articleHref, articleImage, isExternal, kicker } from '$lib/news/articleView';
import { getCoins, getTopCoins, searchCoins } from '$lib/server/markets/crypto';
import { getStockQuotes, searchStocks, stocksAvailable } from '$lib/server/markets/stocks';
import { listMeetings } from '$lib/server/meetings/store';
import { byDate, getFeedNews } from '$lib/server/news/rss';
import {
  matchScore,
  norm,
  type AssetSuggestion,
  type MeetingSuggestion,
  type PageSuggestion,
  type StorySuggestion,
  type Suggestions
} from '$lib/search/types';

const MAX_ASSETS = 5;

/**
 * Typing sends a request per pause, and the free market-data plans allow only a few
 * calls a minute (Massive: 5). Lookups beyond our own lists get a small budget of their
 * own, so search can never use up the calls the market pages need.
 */
function budget(perMinute: number) {
  let stamps: number[] = [];
  return () => {
    const now = Date.now();
    stamps = stamps.filter((t) => now - t < 60_000);
    if (stamps.length >= perMinute) return false;
    stamps.push(now);
    return true;
  };
}
const coinLookups = budget(8);
const stockLookups = budget(2);

function within<T>(p: Promise<T>, ms: number, fallback: T): Promise<T> {
  return Promise.race([p.catch(() => fallback), new Promise<T>((r) => setTimeout(() => r(fallback), ms))]);
}

type Scored = AssetSuggestion & { score: number };

function coinSuggestion(c: CryptoCoin, score: number): Scored {
  return {
    kind: 'crypto',
    id: c.id,
    symbol: c.symbol.toUpperCase(),
    name: c.name,
    image: c.image,
    price: c.price,
    changePercent: c.change24h,
    href: assetHref('crypto', c.id),
    score
  };
}

async function cryptoMatches(q: string): Promise<Scored[]> {
  const top = await getTopCoins().catch(() => [] as CryptoCoin[]);
  const local = top
    .map((c) => coinSuggestion(c, matchScore(q, c.symbol, c.name) + (c.rank ? Math.max(0, 5 - c.rank / 10) : 0)))
    .filter((c) => c.score > 5);
  // look further than the top 50 only for real words, and only when the top list has no strong hit
  if (norm(q).length < 2 || local.some((c) => c.score >= 80)) return local;
  const hits = await searchCoins(q, coinLookups).catch(() => []);
  const extra = hits.filter((h) => !local.some((c) => c.id === h.id)).slice(0, 3);
  if (!extra.length) return local;
  const priced = await getCoins(extra.map((h) => h.id)).catch(() => [] as CryptoCoin[]);
  const more = extra.map((h) => {
    const c = priced.find((p) => p.id === h.id);
    // coins beyond the top 50 rank below known names that match as well
    const score = (matchScore(q, h.symbol, h.name) || 30) - 10;
    return c
      ? coinSuggestion({ ...c, image: c.image ?? h.image ?? null }, score)
      : { kind: 'crypto' as const, id: h.id, symbol: h.symbol, name: h.name, image: h.image ?? null, price: null, changePercent: null, href: assetHref('crypto', h.id), score };
  });
  return [...local, ...more];
}

async function stockMatches(q: string): Promise<Scored[]> {
  let found = [...STOCK_CATALOG, ...INDEX_FUNDS]
    .map((s) => ({ symbol: s.symbol, name: s.name, score: matchScore(q, s.symbol, s.name) }))
    .filter((s) => s.score > 0)
    // the companies the market pages follow are the ones people look for most
    .map((s) => ({ ...s, score: s.score + 8 }));
  if (!found.length && norm(q).length >= 2 && stocksAvailable()) {
    const hits = await searchStocks(q, stockLookups).catch(() => []);
    found = hits.slice(0, 3).map((h) => ({ symbol: h.symbol, name: h.name, score: matchScore(q, h.symbol, h.name) || 30 }));
  }
  if (!found.length) return [];
  const quotes = stocksAvailable() ? await getStockQuotes(found.map((s) => s.symbol)).catch(() => []) : [];
  return found.map((s) => {
    const quote = quotes.find((x) => x.symbol === s.symbol);
    return {
      kind: 'stock' as const,
      id: s.symbol,
      symbol: s.symbol,
      name: s.name,
      image: null,
      price: quote?.price ?? null,
      changePercent: quote?.changePercent ?? null,
      href: assetHref('stock', s.symbol),
      score: s.score
    };
  });
}

/** Coins and stocks matching the query, best first. */
export async function assetSuggestions(q: string, max = MAX_ASSETS, waitMs = 2500): Promise<AssetSuggestion[]> {
  const [coins, stocks] = await Promise.all([within(cryptoMatches(q), waitMs, []), within(stockMatches(q), waitMs, [])]);
  const all = [...coins, ...stocks].sort((a, b) => b.score - a.score);
  const best = all[0]?.score ?? 0;
  return all
    .filter((a) => a.score >= best - 45)
    .slice(0, max)
    .map(({ score: _score, ...rest }) => rest);
}

function story(a: Article): StorySuggestion {
  return {
    title: a.title,
    href: articleHref(a),
    external: isExternal(a),
    source: kicker(a),
    date: a.publishedAtUtc,
    image: articleImage(a) ?? null
  };
}

async function storySuggestions(q: string, client: ArabicDiracoClient | undefined): Promise<StorySuggestion[]> {
  const [own, feed] = await Promise.all([
    client ? within(client.getNews({ query: q, page: 1, pageSize: 3 }).then((r) => r.items ?? []), 1500, [] as Article[]) : [],
    within(getFeedNews({ query: q }), 1500, [] as Article[])
  ]);
  return [...own.slice(0, 2), ...feed]
    .sort(byDate)
    .slice(0, 4)
    .map(story);
}

async function meetingSuggestions(q: string): Promise<MeetingSuggestion[]> {
  const nq = norm(q);
  const all = await within(listMeetings(), 1000, []);
  return all
    .filter((m) => norm(`${m.name} ${m.city ?? ''} ${m.venue ?? ''} ${m.organizer ?? ''}`).includes(nq))
    .sort((a, b) => Number(isUpcoming(b)) - Number(isUpcoming(a)))
    .slice(0, 2)
    .map((m) => {
      const w = meetingWhen(m);
      return { name: m.name, href: `/meetings/${m.slug}`, date: `${w.date.replace(/, \d{4}$/, '')} · ${w.time.split(' – ')[0]}`, place: meetingPlace(m) };
    });
}

const PAGES: (PageSuggestion & { words: string })[] = [
  { label: 'Markets', hint: 'Stocks and crypto prices', href: '/markets', words: 'markets stocks shares crypto prices beurs bourse' },
  { label: 'Crypto', hint: 'Top coins by market cap', href: '/markets/crypto', words: 'crypto coins bitcoin ethereum' },
  { label: 'Stocks', hint: 'Companies and index funds', href: '/markets/stocks', words: 'stocks shares companies aandelen actions' },
  { label: 'Watchlist', hint: 'The stocks and coins you follow', href: '/markets/watchlist', words: 'watchlist favorites following' },
  { label: 'News', hint: 'Latest stories', href: '/news', words: 'news nieuws nouvelles stories articles' },
  { label: 'Meetings', hint: 'Talks and events on Luma', href: '/meetings', words: 'meetings events meetups luma agenda' },
  { label: 'Radio', hint: 'Live stations', href: '/radio', words: 'radio live stations' },
  { label: 'Podcasts', hint: 'Shows and episodes', href: '/podcasts', words: 'podcasts episodes shows' },
  { label: 'TV', hint: 'Video and live TV', href: '/tv', words: 'tv video television' },
  { label: 'Books', hint: 'Digital books', href: '/books', words: 'books boeken livres reading' },
  { label: 'Messages', hint: 'Your chats', href: '/messages', words: 'messages chat inbox' }
];

function pageSuggestions(q: string): PageSuggestion[] {
  const nq = norm(q);
  if (nq.length < 2) return [];
  return PAGES.filter((p) => norm(p.words).split(' ').some((w) => w.startsWith(nq)))
    .slice(0, 2)
    .map(({ words: _w, ...p }) => p);
}

export async function getSuggestions(query: string, client?: ArabicDiracoClient): Promise<Suggestions> {
  const q = query.trim().slice(0, 60);
  if (!norm(q)) return { q, assets: [], stories: [], meetings: [], pages: [] };
  const [assets, stories, meetings] = await Promise.all([assetSuggestions(q), storySuggestions(q, client), meetingSuggestions(q)]);
  return { q, assets, stories, meetings, pages: pageSuggestions(q) };
}
