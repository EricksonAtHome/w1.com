import { describe, expect, it } from 'vitest';
import { canManageMeetings, lumaEmbedUrl, lumaSlug, meetingPlace, meetingWhen } from '../../src/lib/meetings/types';
import { fromApiEvent, parseEventPage } from '../../src/lib/server/meetings/luma';

const page = (ld: unknown, extra = '') =>
  `<html><head><script data-cfasync="false" type="application/ld+json" data-next-head="">${JSON.stringify(ld)}</script></head><body>${extra}</body></html>`;

const ld = {
  '@context': 'https://schema.org',
  '@type': 'Event',
  name: 'Founders &amp; Friends <b>Dinner</b>',
  url: 'https://luma.com/8qysrc14',
  eventAttendanceMode: 'https://schema.org/OfflineEventAttendanceMode',
  location: { '@type': 'Place', name: 'The Park at 14th', address: { addressLocality: 'Washington', addressCountry: 'US' }, geo: { latitude: 38.9019243, longitude: -77.0322264 } },
  image: ['https://images.lumacdn.com/event-covers/x.png'],
  description: 'Join us <em>for</em> dinner.',
  startDate: '2026-12-10T20:00:00.000-05:00',
  endDate: '2026-12-11T02:00:00.000-05:00',
  organizer: [{ '@type': 'Person', name: 'Techsgiving' }, { '@type': 'Person', name: 'Techsgiving' }],
  offers: [{ '@type': 'Offer', price: 0, priceCurrency: 'usd' }]
};

describe('luma links', () => {
  it('accepts event links only', () => {
    expect(lumaSlug('https://luma.com/8qysrc14')).toBe('8qysrc14');
    expect(lumaSlug('lu.ma/my-meetup?tk=1')).toBe('my-meetup');
    expect(lumaSlug('https://www.luma.com/abc123/')).toBe('abc123');
    expect(lumaSlug('https://luma.com/discover')).toBeNull();
    expect(lumaSlug('https://luma.com/user/usr-1')).toBeNull();
    expect(lumaSlug('https://evil.com/8qysrc14')).toBeNull();
    expect(lumaSlug('https://luma.com.evil.com/x1')).toBeNull();
    expect(lumaSlug('javascript:alert(1)')).toBeNull();
    expect(lumaEmbedUrl('evt-abc123')).toBe('https://luma.com/embed/event/evt-abc123/simple');
  });

  it('only editors manage meetings', () => {
    expect(canManageMeetings({ role: 'Admin' })).toBe(true);
    expect(canManageMeetings({ role: 'Editor' })).toBe(true);
    expect(canManageMeetings({ role: 'User' })).toBe(false);
    expect(canManageMeetings(null)).toBe(false);
  });
});

describe('luma event page', () => {
  it('reads the schema.org event and the event id', () => {
    const m = parseEventPage(page(ld, '<script>{"api_id":"evt-ZGeM7Z1g5PYctLO"}</script>'), '8qysrc14')!;
    expect(m.name).toBe('Founders & Friends Dinner');
    expect(m.description).toBe('Join us for dinner.');
    expect(m.lumaEventId).toBe('evt-ZGeM7Z1g5PYctLO');
    expect(m.url).toBe('https://luma.com/8qysrc14');
    expect(m.startAt).toBe('2026-12-11T01:00:00.000Z');
    expect(m.timezone).toBe('-05:00');
    expect(m.coverUrl).toBe('https://images.lumacdn.com/event-covers/x.png');
    expect(m.venue).toBe('The Park at 14th');
    expect(m.city).toBe('Washington');
    expect(m.organizer).toBe('Techsgiving');
    expect(m.priceLabel).toBe('Free');
    expect(m.online).toBe(false);
    expect(m.latitude).toBeCloseTo(38.9019);
    expect(inDubaiArea(m)).toBe(false);
  });

  it('drops pictures from other hosts and pages that are not events', () => {
    const m = parseEventPage(page({ ...ld, image: 'https://tracker.example.com/p.png' }), 'x1')!;
    expect(m.coverUrl).toBeNull();
    expect(parseEventPage(page({ '@type': 'Organization', name: 'Cal' }), 'x1')).toBeNull();
    expect(parseEventPage('<html></html>', 'x1')).toBeNull();
  });

  it('shows the time where the meeting happens', () => {
    const m = parseEventPage(page(ld), '8qysrc14')!;
    const w = meetingWhen(m);
    expect(w.date).toBe('Thursday, December 10, 2026');
    expect(w.time).toBe('8:00 PM – Dec 11, 2:00 AM');
    expect(w.zone).toBe('GMT−5');
    expect(w.month).toBe('DEC');
    expect(meetingPlace(m)).toBe('The Park at 14th, Washington');
    expect(meetingPlace({ ...m, venue: 'Arlington, VA', city: 'Arlington' })).toBe('Arlington, VA');
  });
});

describe('luma api', () => {
  const event = {
    api_id: 'evt-AbCdEf123456',
    platform: 'luma',
    name: 'Online briefing',
    start_at: '2026-12-15T09:00:00.000Z',
    end_at: '2026-12-15T10:00:00.000Z',
    timezone: 'Europe/Amsterdam',
    url: 'briefing-dec',
    cover_url: 'https://images.lumacdn.com/c.png',
    location_type: 'zoom',
    meeting_url: 'https://zoom.us/j/secret',
    visibility: 'public',
    display_price: null
  };

  it('maps public events and never keeps the meeting link', () => {
    const m = fromApiEvent({ ...event, tags: [] })!;
    expect(m.slug).toBe('briefing-dec');
    expect(m.online).toBe(true);
    expect(m.priceLabel).toBe('Free');
    expect(JSON.stringify(m)).not.toContain('zoom.us');
    expect(meetingWhen(m).time).toBe('10:00 AM – 11:00 AM');
    // older responses wrap the event
    expect(fromApiEvent({ event: { ...event, url: 'https://lu.ma/briefing-dec' } })!.slug).toBe('briefing-dec');
  });

  it('skips private and external events', () => {
    expect(fromApiEvent({ ...event, visibility: 'private' })).toBeNull();
    expect(fromApiEvent({ ...event, platform: 'external' })).toBeNull();
  });
});

import { distanceKm, inDubaiArea, DUBAI } from '../../src/lib/meetings/region';
import { fromDiscoverEntry, parseCityPage } from '../../src/lib/server/meetings/luma';

describe('Dubai area', () => {
  const at = (latitude: number, longitude: number, online = false) => ({ latitude, longitude, online });

  it('keeps Dubai and the emirates around it', () => {
    expect(inDubaiArea(at(25.130259, 55.225601))).toBe(true); // Al Quoz
    expect(inDubaiArea(at(25.3463, 55.4209))).toBe(true); // Sharjah
    expect(inDubaiArea(at(24.4539, 54.3773))).toBe(true); // Abu Dhabi
    expect(inDubaiArea(at(25.7895, 55.9432))).toBe(true); // Ras Al Khaimah
  });

  it('drops places further away, online events and events without a place', () => {
    expect(inDubaiArea(at(38.9019, -77.0322))).toBe(false); // Washington
    expect(inDubaiArea(at(25.2854, 51.531))).toBe(false); // Doha
    expect(inDubaiArea(at(24.2075, 55.7447))).toBe(true); // Al Ain, ~120 km
    expect(inDubaiArea(at(24.2075, 55.7447), 100)).toBe(false);
    expect(inDubaiArea(at(25.2, 55.27, true))).toBe(false);
    expect(inDubaiArea({ latitude: null, longitude: null })).toBe(false);
    expect(Math.round(distanceKm(DUBAI, { latitude: 24.4539, longitude: 54.3773 }))).toBeGreaterThan(100);
  });
});

describe('Luma Dubai listing', () => {
  const entry = {
    api_id: 'evt-jLoP9mjmzh2mBrm',
    event: {
      api_id: 'evt-jLoP9mjmzh2mBrm',
      name: 'Start Your Business Using AI',
      url: '04rt04xu',
      start_at: '2026-12-09T15:15:00.000Z',
      end_at: '2026-12-09T17:30:00.000Z',
      timezone: 'Asia/Dubai',
      cover_url: 'https://images.lumacdn.com/uploads/kt/x.jpg',
      location_type: 'offline',
      visibility: 'public',
      coordinate: { latitude: 25.130259, longitude: 55.225601 },
      geo_address_info: { city: 'Dubai', address: 'Mishkah Cafe', country: 'United Arab Emirates' }
    },
    hosts: [{ name: 'Talal' }],
    ticket_info: { is_free: true, price: null }
  };

  it('reads the events and the place from the city page', () => {
    const html = `<script id="__NEXT_DATA__" type="application/json">${JSON.stringify({
      props: { pageProps: { initialData: { data: { place: { api_id: 'discplace-d3kg1aLIJ5ROF6S' }, events: [entry] } } } }
    })}</script>`;
    const { placeId, entries } = parseCityPage(html);
    expect(placeId).toBe('discplace-d3kg1aLIJ5ROF6S');
    const m = fromDiscoverEntry(entries[0])!;
    expect(m.slug).toBe('04rt04xu');
    expect(m.lumaEventId).toBe('evt-jLoP9mjmzh2mBrm');
    expect(m.venue).toBe('Mishkah Cafe');
    expect(m.organizer).toBe('Talal');
    expect(m.priceLabel).toBe('Free');
    expect(m.source).toBe('api');
    expect(inDubaiArea(m)).toBe(true);
    expect(meetingWhen(m).time).toBe('7:15 PM – 9:30 PM');
    expect(meetingWhen(m).zone).toBe('GMT+4');
  });

  it('skips private events and broken pages', () => {
    expect(fromDiscoverEntry({ ...entry, event: { ...entry.event, visibility: 'private' } })).toBeNull();
    const arabic = fromDiscoverEntry({ ...entry, event: { ...entry.event, geo_address_info: { city: 'دبي', city_state: 'Dubai, United Arab Emirates', country_code: 'AE' } } })!;
    expect(arabic.city).toBe('Dubai');
    expect(arabic.country).toBe('United Arab Emirates');
    expect(parseCityPage('<html></html>').placeId).toBeNull();
  });
});
