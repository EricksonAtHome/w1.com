/**
 * Reading events from Luma.
 *  - A public event page (luma.com/{slug}) carries schema.org Event data, so any
 *    public Luma event can be added by its link, no key needed.
 *  - With a Luma Plus API key (LUMA_API_KEY), every public event of the calendar is
 *    read from the Luma API. Host-only details (meeting links, guest data) are never kept.
 */
import { EVENT_ID, lumaUrl, type Meeting } from '$lib/meetings/types';
import { plainText, safeUrl } from '$lib/server/news/rss';

export class LumaError extends Error {
  constructor(message: string, public readonly status = 502) {
    super(message);
  }
}

export type MeetingInput = Omit<Meeting, 'hidden' | 'updatedAt'>;

const IMAGE_HOSTS = /(^|\.)lumacdn\.com$|(^|\.)lu\.ma$|(^|\.)luma\.com$/i;

function lumaImage(raw: unknown): string | null {
  const first = Array.isArray(raw) ? raw[0] : raw;
  const u = typeof first === 'string' ? safeUrl(first, true) : undefined;
  if (!u) return null;
  return IMAGE_HOSTS.test(new URL(u).hostname) ? u : null;
}

function text(raw: unknown, max: number): string {
  if (typeof raw !== 'string') return '';
  const s = plainText(raw);
  return s.length > max ? s.slice(0, max - 1).replace(/\s+\S*$/, '') + '…' : s;
}

function isoOrNull(raw: unknown): string | null {
  if (typeof raw !== 'string') return null;
  const d = new Date(raw);
  return Number.isNaN(d.getTime()) ? null : d.toISOString();
}

function coord(lat: unknown, lon: unknown): { latitude: number | null; longitude: number | null } {
  const la = Number(lat);
  const lo = Number(lon);
  if (lat === null || lat === undefined || lon === null || lon === undefined) return { latitude: null, longitude: null };
  if (!Number.isFinite(la) || !Number.isFinite(lo) || Math.abs(la) > 90 || Math.abs(lo) > 180) return { latitude: null, longitude: null };
  return { latitude: la, longitude: lo };
}

function offsetOf(raw: unknown): string | null {
  if (typeof raw !== 'string') return null;
  const m = raw.match(/([+-]\d{2}:\d{2})$/);
  if (m) return m[1];
  return /Z$/.test(raw) ? '+00:00' : null;
}

function priceLabel(offers: unknown): string | null {
  const list = (Array.isArray(offers) ? offers : offers ? [offers] : []) as Record<string, unknown>[];
  const prices = list.map((o) => Number(o?.price)).filter((n) => Number.isFinite(n));
  if (prices.length === 0) return null;
  const low = Math.min(...prices);
  if (low === 0) return 'Free';
  const cur = String(list.find((o) => Number(o?.price) === low)?.priceCurrency || 'usd').toUpperCase();
  try {
    return 'From ' + new Intl.NumberFormat('en-US', { style: 'currency', currency: cur }).format(low);
  } catch {
    return `From ${low} ${cur}`;
  }
}

/** The event described by a Luma event page, or null when the page is not an event. */
export function parseEventPage(html: string, slug: string): MeetingInput | null {
  let event: Record<string, any> | null = null;
  for (const m of html.matchAll(/<script[^>]*application\/ld\+json[^>]*>([\s\S]*?)<\/script>/gi)) {
    try {
      const data = JSON.parse(m[1]);
      const items = Array.isArray(data) ? data : data?.['@graph'] ?? [data];
      event = items.find((d: any) => d && typeof d === 'object' && /Event$/.test(String(d['@type']))) ?? null;
      if (event) break;
    } catch {
      /* skip broken block */
    }
  }
  if (!event) return null;

  const name = text(event.name, 200);
  const startAt = isoOrNull(event.startDate);
  if (!name || !startAt) return null;

  const loc = (Array.isArray(event.location) ? event.location[0] : event.location) as Record<string, any> | undefined;
  const online =
    /Online/i.test(String(event.eventAttendanceMode || '')) || String(loc?.['@type'] || '') === 'VirtualLocation';
  const addr = (loc?.address && typeof loc.address === 'object' ? loc.address : {}) as Record<string, unknown>;
  const organizers = (Array.isArray(event.organizer) ? event.organizer : event.organizer ? [event.organizer] : []) as Record<string, unknown>[];
  const organizer = [...new Set(organizers.map((o) => text(o?.name, 80)).filter(Boolean))].slice(0, 3).join(', ');
  const idMatch = html.match(/"api_id"\s*:\s*"(evt-[A-Za-z0-9]+)"/);

  return {
    slug,
    lumaEventId: idMatch && EVENT_ID.test(idMatch[1]) ? idMatch[1] : null,
    url: lumaUrl(slug),
    name,
    description: text(event.description, 4000),
    startAt,
    endAt: isoOrNull(event.endDate),
    timezone: offsetOf(event.startDate),
    coverUrl: lumaImage(event.image),
    online,
    venue: online ? null : text(loc?.name, 120) || null,
    city: online ? null : text(addr.addressLocality, 80) || null,
    country: online ? null : text(addr.addressCountry, 60) || null,
    organizer: organizer || null,
    priceLabel: priceLabel(event.offers),
    ...(online ? { latitude: null, longitude: null } : coord(loc?.geo?.latitude ?? loc?.latitude, loc?.geo?.longitude ?? loc?.longitude)),
    source: 'link'
  };
}

/** Read one public event from its Luma page. Only luma.com is ever fetched. */
export async function fetchEventPage(slug: string): Promise<MeetingInput> {
  let res: Response;
  try {
    res = await fetch(lumaUrl(slug), {
      headers: { accept: 'text/html', 'user-agent': 'Mozilla/5.0 (compatible; EventReader/1.0)' },
      signal: AbortSignal.timeout(10_000)
    });
  } catch {
    throw new LumaError('Luma could not be reached. Try again in a moment.');
  }
  const finalHost = new URL(res.url || lumaUrl(slug)).hostname;
  if (res.status === 404) throw new LumaError('No Luma event was found at that link.', 404);
  if (!res.ok || !/(^|\.)luma\.com$/.test(finalHost)) throw new LumaError('Luma did not return the event page.');
  const html = (await res.text()).slice(0, 3_000_000);
  const event = parseEventPage(html, slug);
  if (!event) throw new LumaError('That Luma page is not a public event.', 422);
  return event;
}

// ---------- Luma API (Luma Plus) ----------

const API = 'https://public-api.luma.com';

export function lumaApiKey(): string | null {
  return process.env.LUMA_API_KEY?.trim() || null;
}

/** Map one calendar entry from the Luma API; null for events we must not show. */
export function fromApiEvent(entry: Record<string, any>): MeetingInput | null {
  const e = (entry?.event && typeof entry.event === 'object' ? entry.event : entry) as Record<string, any>;
  if (!e || (e.platform && e.platform !== 'luma')) return null;
  if (e.visibility && e.visibility !== 'public') return null;
  const id = String(e.api_id || e.id || '');
  const rawUrl = String(e.url || '');
  const slug = (rawUrl.includes('/') ? rawUrl.split('/').filter(Boolean).pop() : rawUrl) || '';
  const name = text(e.name, 200);
  const startAt = isoOrNull(e.start_at);
  if (!/^[a-z0-9][a-z0-9-]{1,79}$/i.test(slug) || !name || !startAt) return null;
  const geo = (e.geo_address_json || {}) as Record<string, unknown>;
  const online = !!e.location_type && e.location_type !== 'offline' && e.location_type !== 'missing';
  const price = e.display_price as { amount?: number; currency?: string } | null | undefined;
  let priceText: string | null = price === null ? 'Free' : null;
  if (price && Number.isFinite(price.amount)) {
    try {
      priceText = 'From ' + new Intl.NumberFormat('en-US', { style: 'currency', currency: String(price.currency || 'usd').toUpperCase() }).format(Number(price.amount) / 100);
    } catch {
      priceText = null;
    }
  }
  return {
    slug,
    lumaEventId: EVENT_ID.test(id) ? id : null,
    url: lumaUrl(slug),
    name,
    description: text(e.description_md ?? e.description, 4000),
    startAt,
    endAt: isoOrNull(e.end_at),
    timezone: typeof e.timezone === 'string' ? e.timezone : null,
    coverUrl: lumaImage(e.cover_url ?? e.cover_image_url),
    online,
    venue: online ? null : text(geo.address, 120) || null,
    city: online ? null : text(geo.city, 80) || null,
    country: online ? null : text(geo.country, 60) || null,
    organizer: null,
    priceLabel: priceText,
    ...(online ? { latitude: null, longitude: null } : coord(e.coordinate?.latitude, e.coordinate?.longitude)),
    source: 'api'
  };
}

/** Public events of the calendar from 30 days ago on. */
export async function fetchCalendarEvents(apiKey: string, maxPages = 5): Promise<MeetingInput[]> {
  const out: MeetingInput[] = [];
  let cursor: string | undefined;
  const after = new Date(Date.now() - 30 * 86_400_000).toISOString();
  for (let page = 0; page < maxPages; page++) {
    const q = new URLSearchParams({ after, pagination_limit: '50', sort_column: 'start_at', sort_direction: 'asc' });
    if (cursor) q.set('pagination_cursor', cursor);
    let res: Response;
    try {
      res = await fetch(`${API}/v1/calendars/events/list?${q}`, {
        headers: { accept: 'application/json', 'x-luma-api-key': apiKey },
        signal: AbortSignal.timeout(12_000)
      });
    } catch {
      throw new LumaError('Luma could not be reached.');
    }
    if (res.status === 401 || res.status === 403) throw new LumaError('Luma refused the API key.', 401);
    if (!res.ok) throw new LumaError(`Luma answered ${res.status}.`);
    const body = (await res.json()) as { entries?: unknown[]; has_more?: boolean; next_cursor?: string };
    for (const entry of body.entries ?? []) {
      const m = fromApiEvent(entry as Record<string, any>);
      if (m) out.push(m);
    }
    if (!body.has_more || !body.next_cursor) break;
    cursor = body.next_cursor;
  }
  return out;
}


// ---------- Luma city listing (luma.com/dubai) ----------

const SLUG_RE = /^[a-z0-9][a-z0-9-]{1,79}$/i;

/** The first name that is not in Arabic script (Luma sometimes gives the local spelling). */
function latinName(...candidates: unknown[]): string | null {
  for (const c of candidates) {
    const t = text(c, 80).split(',')[0].trim();
    if (t && !/[\u0600-\u06ff]/.test(t)) return t;
  }
  return null;
}

/** One entry of Luma's city listing: { event, hosts, ticket_info, … }. */
export function fromDiscoverEntry(entry: Record<string, any>): MeetingInput | null {
  const e = entry?.event as Record<string, any> | undefined;
  if (!e || (e.visibility && e.visibility !== 'public')) return null;
  const slug = String(e.url || '');
  const name = text(e.name, 200);
  const startAt = isoOrNull(e.start_at);
  if (!SLUG_RE.test(slug) || !name || !startAt) return null;
  const online = !!e.location_type && e.location_type !== 'offline';
  const geo = (e.geo_address_info || {}) as Record<string, any>;
  const ticket = (entry.ticket_info || {}) as Record<string, any>;
  let price: string | null = null;
  if (ticket.is_free === true) price = 'Free';
  else if (ticket.price && typeof ticket.price === 'object') {
    const cents = Number(ticket.price.cents ?? ticket.price.amount);
    const cur = String(ticket.price.currency || 'usd').toUpperCase();
    if (Number.isFinite(cents)) {
      try {
        price = 'From ' + new Intl.NumberFormat('en-US', { style: 'currency', currency: cur }).format(cents / 100);
      } catch {
        price = null;
      }
    }
  }
  const hosts = (Array.isArray(entry.hosts) ? entry.hosts : []) as Record<string, unknown>[];
  const organizer = [...new Set(hosts.map((h) => text(h?.name, 80)).filter(Boolean))].slice(0, 3).join(', ');
  const id = String(e.api_id || entry.api_id || '');
  return {
    slug,
    lumaEventId: EVENT_ID.test(id) ? id : null,
    url: lumaUrl(slug),
    name,
    description: text(e.description, 4000),
    startAt,
    endAt: isoOrNull(e.end_at),
    timezone: typeof e.timezone === 'string' ? e.timezone : null,
    coverUrl: lumaImage(e.cover_url),
    online,
    venue: online ? null : text(geo.address, 120) || null,
    city: online ? null : latinName(geo.city, geo.city_state, geo.region),
    country: online ? null : latinName(geo.country) ?? (geo.country_code === 'AE' ? 'United Arab Emirates' : null),
    organizer: organizer || null,
    priceLabel: price,
    ...(online ? { latitude: null, longitude: null } : coord(e.coordinate?.latitude ?? geo.place_coordinate?.latitude, e.coordinate?.longitude ?? geo.place_coordinate?.longitude)),
    source: 'api'
  };
}

/** The event list embedded in a Luma city page (Next.js data). */
export function parseCityPage(html: string): { placeId: string | null; entries: Record<string, any>[] } {
  const m = html.match(/<script id="__NEXT_DATA__"[^>]*>([\s\S]*?)<\/script>/);
  if (!m) return { placeId: null, entries: [] };
  try {
    const data = JSON.parse(m[1])?.props?.pageProps?.initialData?.data ?? {};
    const placeId = typeof data.place?.api_id === 'string' && /^discplace-[A-Za-z0-9]+$/.test(data.place.api_id) ? data.place.api_id : null;
    return { placeId, entries: Array.isArray(data.events) ? data.events : [] };
  } catch {
    return { placeId: null, entries: [] };
  }
}

export interface CityEvents {
  events: MeetingInput[];
  /** false when a page could not be read, so the list may miss events */
  complete: boolean;
}

/** Every public event Luma lists for a city, e.g. luma.com/dubai. */
export async function fetchCityEvents(city = 'dubai', maxPages = 4): Promise<CityEvents> {
  if (!SLUG_RE.test(city)) throw new LumaError('Unknown Luma city.', 400);
  let res: Response;
  try {
    res = await fetch(lumaUrl(city), {
      headers: { accept: 'text/html', 'user-agent': 'Mozilla/5.0 (compatible; EventReader/1.0)' },
      signal: AbortSignal.timeout(12_000)
    });
  } catch {
    throw new LumaError('Luma could not be reached.');
  }
  if (!res.ok) throw new LumaError(`Luma answered ${res.status} for ${city}.`);
  const { placeId, entries } = parseCityPage((await res.text()).slice(0, 5_000_000));
  if (!placeId) throw new LumaError('The Luma city page has changed and could not be read.');

  const all = [...entries];
  let complete = true;
  // the page shows the first events; the rest come from the listing Luma's own site pages through
  let cursor: string | undefined;
  for (let page = 0; page < maxPages; page++) {
    const q = new URLSearchParams({ discover_place_api_id: placeId, pagination_limit: '50' });
    if (cursor) q.set('pagination_cursor', cursor);
    try {
      const r = await fetch(`https://api.lu.ma/discover/get-paginated-events?${q}`, {
        headers: { accept: 'application/json' },
        signal: AbortSignal.timeout(12_000)
      });
      if (!r.ok) throw new Error(String(r.status));
      const body = (await r.json()) as { entries?: Record<string, any>[]; has_more?: boolean; next_cursor?: string };
      all.push(...(body.entries ?? []));
      if (!body.has_more || !body.next_cursor) break;
      cursor = body.next_cursor;
      if (page === maxPages - 1) complete = false;
    } catch {
      complete = false;
      break;
    }
  }

  const seen = new Set<string>();
  const events: MeetingInput[] = [];
  for (const entry of all) {
    const m = fromDiscoverEntry(entry);
    if (m && !seen.has(m.slug)) {
      seen.add(m.slug);
      events.push(m);
    }
  }
  return { events, complete };
}
