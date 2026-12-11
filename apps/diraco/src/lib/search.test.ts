import { describe, it, expect } from 'vitest';
import type { SiteEntry, SitePageSummary } from '@arabicdiraco/sdk';
import { queryWords, searchArea, searchSite } from './search';

const pages = [
  { id: '1', slug: 'home', title: 'DIRACO', kicker: null, isPublished: true, sortOrder: 0 },
  { id: '2', slug: 'corporate/governance', title: 'Governance', kicker: 'Corporate', isPublished: true, sortOrder: 1 }
] as SitePageSummary[];

const entries = [
  { id: 'a', collection: 'divisions', slug: 'acquisitions', title: 'Business Acquisitions', kicker: 'Ownership', summary: 'Acquiring stakes in companies.', body: '' },
  { id: 'b', collection: 'news', slug: 'annual-update', title: 'Annual update', kicker: null, summary: null, body: 'Governance changes this year.' },
  { id: 'c', collection: 'leadership', slug: 'chair', title: 'Chair', kicker: null, summary: null, body: '', link: null }
] as unknown as SiteEntry[];

describe('searchSite', () => {
  it('finds pages and entries, pages first, with their links', () => {
    expect(searchSite('governance', pages, entries).map((r) => r.href)).toEqual(['/corporate/governance', '/news/annual-update']);
  });

  it('needs every word, case- and accent-insensitive', () => {
    expect(searchSite('ACQUIRING stakes', pages, entries).map((r) => r.href)).toEqual(['/activities/acquisitions']);
    expect(searchSite('acquiring news', pages, entries)).toEqual([]);
    expect(searchSite('gövernance', pages, entries)).toHaveLength(2);
  });

  it('links the home page to / and keeps items without a link', () => {
    expect(searchSite('diraco', pages, entries)[0].href).toBe('/');
    expect(searchSite('chair', pages, entries)[0].href).toBeNull();
  });

  it('ignores an empty query', () => {
    expect(searchSite('   ', pages, entries)).toEqual([]);
    expect(queryWords('a  b')).toEqual(['a', 'b']);
  });

  it('limits results to one area when asked, without pages', () => {
    expect(searchSite('governance', pages, entries, 'news').map((r) => r.title)).toEqual(['Annual update']);
    expect(searchSite('governance', pages, entries, 'activities')).toEqual([]);
    expect(searchSite('stakes', pages, entries, 'activities').map((r) => r.title)).toEqual(['Business Acquisitions']);
  });

  it('accepts only known areas', () => {
    expect(searchArea('news')).toBe('news');
    expect(searchArea('leadership')).toBeNull();
    expect(searchArea('__proto__')).toBeNull();
    expect(searchArea(null)).toBeNull();
  });
});
