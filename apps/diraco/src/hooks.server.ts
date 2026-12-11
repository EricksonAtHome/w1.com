import { redirect, type Handle } from '@sveltejs/kit';
import { getSessionUser } from '$lib/server/session';
import { ARABIC_PREFIX, LANGUAGE_COOKIE, languageFromPath, localizeHref, parseLanguage, stripLanguage, textDirection } from '$lib/language';
import { movedPath } from '$lib/redirects';

export const handle: Handle = async ({ event, resolve }) => {
  // The language is part of the address (/ar/… is Arabic), so each language has its own pages for search engines.
  // A visitor who chose Arabic with the footer switch is sent from the English homepage to the Arabic one.
  const { pathname } = event.url;
  if (pathname === '/' && event.request.method === 'GET' && parseLanguage(event.cookies.get(LANGUAGE_COOKIE)) === 'ar') {
    redirect(302, ARABIC_PREFIX + event.url.search);
  }

  // Pages of the earlier site structure (e.g. /insurance) moved permanently.
  const moved = movedPath(stripLanguage(pathname));
  if (moved) redirect(301, localizeHref(moved, languageFromPath(pathname)) + event.url.search);

  event.locals.user = await getSessionUser(event.cookies).catch(() => null);
  const lang = languageFromPath(pathname);
  event.locals.lang = lang;
  return resolve(event, {
    transformPageChunk: ({ html }) => html.replace('<html lang="en">', `<html lang="${lang}" dir="${textDirection(lang)}">`)
  });
};
