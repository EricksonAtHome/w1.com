import { redirect } from '@sveltejs/kit';
import type { RequestHandler } from './$types';
import { LANGUAGE_COOKIE, localizeHref, parseLanguage, stripLanguage } from '$lib/language';
import { safeRedirectPath } from '$lib/server/authFlow';
import { secureCookies } from '$lib/server/centralAuth';

/** Remembers the chosen language and opens the same page in that language (/about <-> /ar/about). */
export const POST: RequestHandler = async ({ request, cookies }) => {
  const form = await request.formData();
  const lang = parseLanguage(form.get('lang')?.toString());
  cookies.set(LANGUAGE_COOKIE, lang, {
    path: '/',
    httpOnly: true,
    sameSite: 'lax',
    secure: secureCookies(),
    maxAge: 60 * 60 * 24 * 365
  });
  const target = safeRedirectPath(form.get('redirectTo')?.toString());
  const [path, query = ''] = target.split(/\?(.*)/s);
  const page = stripLanguage(path) + (query ? `?${query}` : '');
  redirect(303, localizeHref(page, lang));
};
