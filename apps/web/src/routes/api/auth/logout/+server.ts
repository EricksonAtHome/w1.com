import { redirect, type RequestHandler } from '@sveltejs/kit';
import { endAppSession, SESSION_COOKIE } from '$lib/server/appSession';
import { centralAuth, isCentralAuthConfigured, secureCookies, siteUrl } from '$lib/server/centralAuth';

/**
 * Sign out: ends this site's session, then sends the browser to the central auth platform,
 * which ends the DIRACO session there (central logout) and returns to the home page.
 */
export const POST: RequestHandler = async ({ cookies, locals }) => {
  await endAppSession(locals.siteSessionToken).catch(() => {});
  cookies.delete(SESSION_COOKIE, { path: '/', secure: secureCookies() });

  if (isCentralAuthConfigured()) {
    throw redirect(303, centralAuth().createLogoutUrl(`${siteUrl()}/`));
  }
  throw redirect(303, '/');
};
