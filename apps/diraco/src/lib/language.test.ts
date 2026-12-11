import { describe, it, expect } from 'vitest';
import { parseLanguage, textDirection } from './language';

describe('language', () => {
  it('accepts only en and ar', () => {
    expect(parseLanguage('ar')).toBe('ar');
    expect(parseLanguage('en')).toBe('en');
    expect(parseLanguage('fr')).toBe('en');
    expect(parseLanguage(undefined)).toBe('en');
  });

  it('writes Arabic right to left', () => {
    expect(textDirection('ar')).toBe('rtl');
    expect(textDirection('en')).toBe('ltr');
  });
});

import { languageFromPath, localizeHref, stripLanguage } from './language';

describe('Arabic addresses', () => {
  it('reads the language from the address', () => {
    expect(languageFromPath('/ar')).toBe('ar');
    expect(languageFromPath('/ar/about')).toBe('ar');
    expect(languageFromPath('/arabic')).toBe('en');
    expect(languageFromPath('/about')).toBe('en');
  });

  it('strips the prefix', () => {
    expect(stripLanguage('/ar')).toBe('/');
    expect(stripLanguage('/ar/corporate/governance')).toBe('/corporate/governance');
    expect(stripLanguage('/news')).toBe('/news');
  });

  it('puts site links under /ar in Arabic only', () => {
    expect(localizeHref('/', 'ar')).toBe('/ar');
    expect(localizeHref('/about', 'ar')).toBe('/ar/about');
    expect(localizeHref('/search?q=x', 'ar')).toBe('/ar/search?q=x');
    expect(localizeHref('/ar/about', 'ar')).toBe('/ar/about');
    expect(localizeHref('/about', 'en')).toBe('/about');
  });

  it('leaves other sites, sign-in and files alone', () => {
    expect(localizeHref('https://example.com', 'ar')).toBe('https://example.com');
    expect(localizeHref('//evil.example', 'ar')).toBe('//evil.example');
    expect(localizeHref('mailto:a@b.c', 'ar')).toBe('mailto:a@b.c');
    expect(localizeHref('/login?redirectTo=%2F', 'ar')).toBe('/login?redirectTo=%2F');
    expect(localizeHref('/brand/logo.svg', 'ar')).toBe('/brand/logo.svg');
    expect(localizeHref('/sitemap.xml', 'ar')).toBe('/sitemap.xml');
    expect(localizeHref(null, 'ar')).toBeNull();
  });
});
