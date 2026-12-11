import { describe, expect, it } from 'vitest';
import type { SiteEntry } from '@arabicdiraco/sdk';
import { entryHref, parseText, formatDate } from './content';

const entry = (over: Partial<SiteEntry>): SiteEntry => ({
  id: '1', collection: 'portfolio', slug: 'acme', title: 'Acme', fields: [], isPublished: true, isFeatured: false, sortOrder: 0, ...over
});

describe('parseText', () => {
  it('splits paragraphs and lists, and turns a short line above a list into a heading', () => {
    expect(parseText('First line\ncontinues.\n\nActivities\n- One\n- Two')).toEqual([
      { kind: 'p', text: 'First line continues.' },
      { kind: 'h', text: 'Activities' },
      { kind: 'ul', items: ['One', 'Two'] }
    ]);
  });

  it('keeps a full sentence above a list as a paragraph', () => {
    expect(parseText('We focus on:\n- Risk')[0]).toEqual({ kind: 'p', text: 'We focus on:' });
  });

  it('returns nothing for empty text', () => {
    expect(parseText(null)).toEqual([]);
  });
});

describe('entryHref', () => {
  it('links business activities and news to their own pages and others to their link', () => {
    expect(entryHref(entry({ collection: 'divisions', slug: 'holdings' }))).toBe('/activities/holdings');
    expect(entryHref(entry({ collection: 'news', slug: 'launch' }))).toBe('/news/launch');
    expect(entryHref(entry({ link: 'https://example.com' }))).toBe('https://example.com');
    expect(entryHref(entry({}))).toBeNull();
  });
});

describe('formatDate', () => {
  it('formats ISO dates and ignores invalid ones', () => {
    expect(formatDate('2026-12-07T00:00:00Z')).toBe('7 December 2026');
    expect(formatDate('nope')).toBe('');
    expect(formatDate('2026-12-07T00:00:00Z', 'ar')).toBe('7 ديسمبر 2026');
  });
});
