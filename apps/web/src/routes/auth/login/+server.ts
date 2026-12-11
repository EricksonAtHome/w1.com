import { redirect, type RequestHandler } from '@sveltejs/kit';
import { PryselSSO } from '@prysel/sso';
import { centralAuth, isCentralAuthConfigured, secureCookies } from '$lib/server/centralAuth';
import { isSessionStoreConfigured } from '$lib/server/appSession';
import { authErrorPath, encodeFlow, FLOW_COOKIE, FLOW_COOKIE_MAX_AGE, safeRedirectPath } from '$lib/server/authFlow';

/**
 * Starts sign-in at the central DIRACO auth platform (auth.diraco.com) through the official SDK.
 * State and PKCE verifier stay in a short-lived HttpOnly cookie until the user comes back.
 */
export const GET: RequestHandler = async ({ url, cookies, locals }) => {
  const redirectTo = safeRedirectPath(url.searchParams.get('redirectTo'));
  if (locals.user) throw redirect(303, redirectTo);

  if (!isCentralAuthConfigured() || !isSessionStoreConfigured()) {
    throw redirect(303, authErrorPath('unavailable'));
  }

  const state = PryselSSO.createState();
  const { codeVerifier, codeChallenge } = await PryselSSO.createPkcePair();

  let authorizeUrl: string;
  try {
    ({ url: authorizeUrl } = await centralAuth().createAuthorizeUrl(state, { codeChallenge }));
  } catch {
    throw redirect(303, authErrorPath('unavailable'));
  }

  cookies.set(FLOW_COOKIE, encodeFlow({ state, codeVerifier, redirectTo }), {
    path: '/auth',
    httpOnly: true,
    sameSite: 'lax',
    secure: secureCookies(),
    maxAge: FLOW_COOKIE_MAX_AGE
  });

  throw redirect(303, authorizeUrl);
};
