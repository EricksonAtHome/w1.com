/** Meetings and events, listed on Luma (luma.com) and kept in the site database. */

export interface Meeting {
  /** The Luma page address (luma.com/{slug}); also our own page address. */
  slug: string;
  /** Luma event id (evt-…), used for the registration widget. */
  lumaEventId: string | null;
  url: string;
  name: string;
  description: string;
  startAt: string;
  endAt: string | null;
  /** IANA zone (Europe/Amsterdam) or a fixed offset (+01:00). */
  timezone: string | null;
  coverUrl: string | null;
  online: boolean;
  venue: string | null;
  city: string | null;
  country: string | null;
  organizer: string | null;
  priceLabel: string | null;
  latitude: number | null;
  longitude: number | null;
  /** api: found on Luma automatically (Dubai listing or calendar); link: added by an editor */
  source: 'api' | 'link';
  hidden: boolean;
  updatedAt: string;
}

const LUMA_HOSTS = new Set(['luma.com', 'www.luma.com', 'lu.ma', 'www.lu.ma']);
const SLUG = /^[a-z0-9][a-z0-9-]{1,79}$/i;
const RESERVED = new Set(['discover', 'home', 'signin', 'login', 'user', 'calendar', 'create', 'embed', 'settings', 'explore', 'pricing', 'help']);

/** The event slug of a luma.com / lu.ma event link, or null for anything else. */
export function lumaSlug(input: string): string | null {
  let u: URL;
  try {
    u = new URL(input.trim().includes('://') ? input.trim() : `https://${input.trim()}`);
  } catch {
    return null;
  }
  if (u.protocol !== 'https:' && u.protocol !== 'http:') return null;
  if (!LUMA_HOSTS.has(u.hostname.toLowerCase())) return null;
  const parts = u.pathname.split('/').filter(Boolean);
  if (parts.length !== 1) return null;
  const slug = parts[0];
  if (!SLUG.test(slug) || RESERVED.has(slug.toLowerCase())) return null;
  return slug;
}

export function lumaUrl(slug: string): string {
  return `https://luma.com/${slug}`;
}

export function lumaEmbedUrl(eventId: string): string {
  return `https://luma.com/embed/event/${encodeURIComponent(eventId)}/simple`;
}

export const EVENT_ID = /^evt-[A-Za-z0-9]{6,40}$/;

// ---------- dates ----------

const OFFSET = /^([+-])(\d{2}):(\d{2})$/;

function offsetMinutes(tz: string): number | null {
  const m = tz.match(OFFSET);
  if (!m) return null;
  const mins = Number(m[2]) * 60 + Number(m[3]);
  return m[1] === '-' ? -mins : mins;
}

function validZone(tz: string): boolean {
  try {
    new Intl.DateTimeFormat('en-US', { timeZone: tz });
    return true;
  } catch {
    return false;
  }
}

/**
 * Format a moment in the meeting's own time zone, so "8 PM" means 8 PM where it happens,
 * whatever zone the server or the reader is in.
 */
export function formatInZone(iso: string, tz: string | null, opts: Intl.DateTimeFormatOptions): string {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '';
  const off = tz ? offsetMinutes(tz) : null;
  if (off !== null) {
    return new Date(d.getTime() + off * 60_000).toLocaleString('en-US', { ...opts, timeZone: 'UTC' });
  }
  return d.toLocaleString('en-US', { ...opts, timeZone: tz && validZone(tz) ? tz : 'UTC' });
}

export function zoneLabel(iso: string, tz: string | null): string {
  if (!tz) return 'UTC';
  const off = offsetMinutes(tz);
  if (off !== null) {
    if (off === 0) return 'GMT';
    const h = Math.floor(Math.abs(off) / 60);
    const m = Math.abs(off) % 60;
    return `GMT${off < 0 ? '−' : '+'}${h}${m ? ':' + String(m).padStart(2, '0') : ''}`;
  }
  if (!validZone(tz)) return 'UTC';
  const part = new Intl.DateTimeFormat('en-US', { timeZone: tz, timeZoneName: 'short' })
    .formatToParts(new Date(iso))
    .find((p) => p.type === 'timeZoneName');
  return part?.value ?? tz;
}

export interface MeetingWhen {
  month: string;
  day: string;
  date: string;
  time: string;
  zone: string;
}

export function meetingWhen(m: Pick<Meeting, 'startAt' | 'endAt' | 'timezone'>): MeetingWhen {
  const tz = m.timezone;
  const t = (iso: string) => formatInZone(iso, tz, { hour: 'numeric', minute: '2-digit' });
  const sameDay =
    m.endAt && formatInZone(m.startAt, tz, { dateStyle: 'short' }) === formatInZone(m.endAt, tz, { dateStyle: 'short' });
  let time = t(m.startAt);
  if (m.endAt) {
    time += sameDay ? ` – ${t(m.endAt)}` : ` – ${formatInZone(m.endAt, tz, { month: 'short', day: 'numeric' })}, ${t(m.endAt)}`;
  }
  return {
    month: formatInZone(m.startAt, tz, { month: 'short' }).toUpperCase(),
    day: formatInZone(m.startAt, tz, { day: 'numeric' }),
    date: formatInZone(m.startAt, tz, { weekday: 'long', month: 'long', day: 'numeric', year: 'numeric' }),
    time,
    zone: zoneLabel(m.startAt, tz)
  };
}

export function meetingPlace(m: Pick<Meeting, 'online' | 'venue' | 'city' | 'country'>): string {
  if (m.online) return 'Online';
  const city = m.city && m.venue?.toLowerCase().includes(m.city.toLowerCase()) ? null : m.city;
  return [m.venue, city].filter(Boolean).join(', ') || m.country || 'Location on Luma';
}

export function isUpcoming(m: Pick<Meeting, 'startAt' | 'endAt'>, now = Date.now()): boolean {
  return Date.parse(m.endAt || m.startAt) >= now;
}

export function canManageMeetings(user: { role?: string } | null | undefined): boolean {
  return !!user && ['Admin', 'SuperAdmin', 'Editor'].includes(String(user.role));
}
