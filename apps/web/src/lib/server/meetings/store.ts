import { ensureSiteSchema, getTurso, isTursoConfigured } from '../turso';
import { cached } from '$lib/server/markets/cache';
import type { Meeting } from '$lib/meetings/types';
import { DEFAULT_RADIUS_KM, inDubaiArea } from '$lib/meetings/region';
import { fetchCalendarEvents, fetchCityEvents, fetchEventPage, lumaApiKey, LumaError, type MeetingInput } from './luma';

/**
 * Meetings in the site database, filled from Luma: automatically from Luma's Dubai
 * listing (and the Luma calendar when LUMA_API_KEY is set), and by editors pasting links.
 * Only in-person events in or near Dubai are kept and shown.
 */

const SYNC_EVERY = 30 * 60_000;
const DETAILS_PER_SYNC = 6;

export function meetingsRadiusKm(): number {
  const n = Number(process.env.MEETINGS_RADIUS_KM);
  return Number.isFinite(n) && n > 0 && n <= 1000 ? n : DEFAULT_RADIUS_KM;
}

export function lumaCity(): string {
  const c = (process.env.LUMA_CITY || 'dubai').trim().toLowerCase();
  return /^[a-z0-9][a-z0-9-]{1,40}$/.test(c) ? c : 'dubai';
}

export function inArea(m: Pick<Meeting, 'latitude' | 'longitude' | 'online'>): boolean {
  return inDubaiArea(m, meetingsRadiusKm());
}

export function meetingsAvailable(): boolean {
  return isTursoConfigured();
}

async function db() {
  if (!isTursoConfigured()) throw new LumaError('Meetings are not available right now.', 503);
  await ensureSiteSchema();
  return getTurso();
}

function toMeeting(r: Record<string, unknown>): Meeting {
  const s = (v: unknown) => (v === null || v === undefined ? null : String(v));
  return {
    slug: String(r.slug),
    lumaEventId: s(r.luma_event_id),
    url: String(r.url),
    name: String(r.name),
    description: String(r.description ?? ''),
    startAt: String(r.start_at),
    endAt: s(r.end_at),
    timezone: s(r.timezone),
    coverUrl: s(r.cover_url),
    online: Number(r.online) === 1,
    venue: s(r.venue),
    city: s(r.city),
    country: s(r.country),
    organizer: s(r.organizer),
    priceLabel: s(r.price_label),
    latitude: r.latitude === null || r.latitude === undefined ? null : Number(r.latitude),
    longitude: r.longitude === null || r.longitude === undefined ? null : Number(r.longitude),
    source: r.source === 'api' ? 'api' : 'link',
    hidden: Number(r.hidden) === 1,
    updatedAt: String(r.updated_at)
  };
}

const COLS =
  'slug, luma_event_id, url, name, description, start_at, end_at, timezone, cover_url, online, venue, city, country, organizer, price_label, latitude, longitude, source, hidden, updated_at';

/** Meetings to show: in the Dubai area and not hidden. `all` is for the editors' page. */
export async function listMeetings(opts: { all?: boolean } = {}): Promise<Meeting[]> {
  if (!isTursoConfigured()) return [];
  const client = await db();
  const res = await client.execute(
    `SELECT ${COLS} FROM site_meetings ${opts.all ? '' : 'WHERE hidden = 0'} ORDER BY start_at ASC LIMIT 1000`
  );
  const rows = res.rows.map((r) => toMeeting(r as unknown as Record<string, unknown>));
  return opts.all ? rows : rows.filter(inArea);
}

export async function getMeeting(slug: string): Promise<Meeting | null> {
  if (!isTursoConfigured()) return null;
  const client = await db();
  const res = await client.execute({ sql: `SELECT ${COLS} FROM site_meetings WHERE slug = ? LIMIT 1`, args: [slug] });
  return res.rows[0] ? toMeeting(res.rows[0] as unknown as Record<string, unknown>) : null;
}

/** Insert or refresh a meeting. Keeps whether it was hidden and who added it. */
export async function saveMeeting(m: MeetingInput, addedBy: string | null = null): Promise<void> {
  const client = await db();
  const now = new Date().toISOString();
  await client.execute({
    sql: `INSERT INTO site_meetings (slug, luma_event_id, url, name, description, start_at, end_at, timezone, cover_url,
            online, venue, city, country, organizer, price_label, latitude, longitude, source, hidden, added_by, created_at, updated_at)
          VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 0, ?, ?, ?)
          ON CONFLICT (slug) DO UPDATE SET
            luma_event_id = COALESCE(excluded.luma_event_id, site_meetings.luma_event_id),
            url = excluded.url, name = excluded.name,
            description = CASE WHEN excluded.description <> '' THEN excluded.description ELSE site_meetings.description END,
            latitude = COALESCE(excluded.latitude, site_meetings.latitude),
            longitude = COALESCE(excluded.longitude, site_meetings.longitude),
            start_at = excluded.start_at, end_at = excluded.end_at, timezone = excluded.timezone,
            cover_url = COALESCE(excluded.cover_url, site_meetings.cover_url), online = excluded.online, venue = excluded.venue,
            city = excluded.city, country = excluded.country,
            organizer = COALESCE(excluded.organizer, site_meetings.organizer),
            price_label = COALESCE(excluded.price_label, site_meetings.price_label),
            source = CASE WHEN site_meetings.source = 'link' THEN 'link' ELSE excluded.source END,
            updated_at = excluded.updated_at`,
    args: [
      m.slug, m.lumaEventId, m.url, m.name, m.description, m.startAt, m.endAt, m.timezone, m.coverUrl,
      m.online ? 1 : 0, m.venue, m.city, m.country, m.organizer, m.priceLabel, m.latitude, m.longitude, m.source, addedBy, now, now
    ]
  });
}

export async function setHidden(slug: string, hidden: boolean): Promise<void> {
  const client = await db();
  await client.execute({ sql: 'UPDATE site_meetings SET hidden = ?, updated_at = ? WHERE slug = ?', args: [hidden ? 1 : 0, new Date().toISOString(), slug] });
}

export async function deleteMeeting(slug: string): Promise<void> {
  const client = await db();
  await client.execute({ sql: 'DELETE FROM site_meetings WHERE slug = ?', args: [slug] });
}

/** Add a public Luma event by its link (or refresh it from its page). */
export async function importFromLuma(slug: string, addedBy: string | null): Promise<MeetingInput> {
  const event = await fetchEventPage(slug);
  if (!inArea(event)) {
    throw new LumaError(
      event.online
        ? 'Only in-person meetings in or near Dubai can be added; this one is online.'
        : `Only meetings in or near Dubai (within ${meetingsRadiusKm()} km) can be added${event.city ? `; this one is in ${event.city}` : ''}.`,
      422
    );
  }
  await saveMeeting(event, addedBy);
  return event;
}

export interface SyncReport {
  found: number;
  added: number;
  removed: number;
  skipped: number;
}

/**
 * Copy Luma's Dubai events (and the Luma calendar's, with an API key) into the database.
 * Events outside the area are skipped. New events get their description from their own
 * page, a few per run. Upcoming automatic events that Luma no longer lists were
 * cancelled or moved: they are removed, but only after a complete read of the listing.
 */
export async function syncLuma(): Promise<SyncReport> {
  if (!isTursoConfigured()) return { found: 0, added: 0, removed: 0, skipped: 0 };
  const client = await db();
  const key = lumaApiKey();
  const [city, calendar] = await Promise.all([
    fetchCityEvents(lumaCity()),
    key ? fetchCalendarEvents(key).catch(() => null) : Promise.resolve([] as MeetingInput[])
  ]);
  const events = [...city.events, ...(calendar ?? [])];
  const local = events.filter(inArea);
  const existing = new Set(
    (await client.execute('SELECT slug FROM site_meetings')).rows.map((r) => String((r as unknown as { slug: string }).slug).toLowerCase())
  );

  let added = 0;
  let details = 0;
  for (const e of local) {
    let event = e;
    const isNew = !existing.has(e.slug.toLowerCase());
    if (isNew && !e.description && details < DETAILS_PER_SYNC) {
      details++;
      const page = await fetchEventPage(e.slug).catch(() => null);
      if (page) event = { ...e, description: page.description, organizer: e.organizer ?? page.organizer, lumaEventId: e.lumaEventId ?? page.lumaEventId };
    }
    await saveMeeting(event);
    if (isNew) added++;
  }

  let removed = 0;
  if (city.complete && calendar !== null) {
    const listed = new Set(events.map((e) => e.slug.toLowerCase()));
    const upcoming = await client.execute({
      sql: "SELECT slug FROM site_meetings WHERE source = 'api' AND start_at > ?",
      args: [new Date().toISOString()]
    });
    for (const r of upcoming.rows) {
      const slug = String((r as unknown as { slug: string }).slug);
      if (!listed.has(slug.toLowerCase())) {
        await deleteMeeting(slug);
        removed++;
      }
    }
  }
  return { found: events.length, added, removed, skipped: events.length - local.length };
}

/** Runs at most every 30 minutes, started by visits; a failing sync never breaks a page. */
export async function syncLumaIfDue(): Promise<void> {
  if (!isTursoConfigured()) return;
  await cached('luma:sync', SYNC_EVERY, syncLuma).catch(() => null);
}
