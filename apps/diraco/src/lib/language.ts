/** Languages the DIRACO site can be shown in. The content itself stays as written in the CMS. */
export const languages = ['en', 'ar'] as const;
export type Language = (typeof languages)[number];

export const LANGUAGE_COOKIE = 'diraco_lang';

/** Only known languages are accepted; anything else falls back to English. */
export function parseLanguage(value: string | null | undefined): Language {
  return value === 'ar' ? 'ar' : 'en';
}

export function textDirection(lang: Language): 'rtl' | 'ltr' {
  return lang === 'ar' ? 'rtl' : 'ltr';
}

/** Arabic pages live under /ar, e.g. /ar/about; English pages have no prefix. */
export const ARABIC_PREFIX = '/ar';

/** Paths that are the same in every language (sign-in, files, feeds). */
const SHARED_PATHS = ['/auth', '/login', '/language', '/brand', '/images', '/fonts', '/_app', '/api', '/favicon', '/apple-touch-icon', '/robots.txt', '/sitemap.xml'];

export function isArabicPath(pathname: string): boolean {
  return pathname === ARABIC_PREFIX || pathname.startsWith(`${ARABIC_PREFIX}/`);
}

/** The language a URL is in: /ar… is Arabic, everything else English. */
export function languageFromPath(pathname: string): Language {
  return isArabicPath(pathname) ? 'ar' : 'en';
}

/** The path without the language prefix: /ar/about -> /about, /ar -> /. */
export function stripLanguage(pathname: string): string {
  if (!isArabicPath(pathname)) return pathname;
  return pathname.slice(ARABIC_PREFIX.length) || '/';
}

/**
 * A link of this site in the given language: in Arabic "/about" becomes "/ar/about".
 * Other sites, e-mail and phone links, anchors and shared paths are left as they are.
 */
export function localizeHref<T extends string | null | undefined>(href: T, lang: Language): T {
  if (lang !== 'ar' || !href || !href.startsWith('/') || href.startsWith('//') || isArabicPath(href.split(/[?#]/)[0])) return href;
  const path = href.split(/[?#]/)[0];
  if (SHARED_PATHS.some((p) => path === p || path.startsWith(`${p}/`) || path.startsWith(`${p}.`))) return href;
  return (href === '/' ? ARABIC_PREFIX : href.startsWith('/?') || href.startsWith('/#') ? ARABIC_PREFIX + href.slice(1) : ARABIC_PREFIX + href) as T;
}
