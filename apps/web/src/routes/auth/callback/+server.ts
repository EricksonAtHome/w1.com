import { redirect, type RequestHandler } from '@sveltejs/kit';
import { PryselSSOError } from '@prysel/sso';
import { centralAuth, isCentralAuthConfigured, secureCookies } from '$lib/server/centralAuth';
import { createAppSession, SESSION_COOKIE, sessionCookieOptions } from '$lib/server/appSession';
import { authErrorPath, decodeFlow, FLOW_COOKIE, statesMatch } from '$lib/server/authFlow';

/**
 * Return address after sign-in at the central auth platform. Checks the state, exchanges the
 * one-time code (with the PKCE verifier) for the central user, and starts this site's session.
 */
export const GET: RequestHandler = async ({ url, cookies, request }) => {
  const flow = decodeFlow(cookies.get(FLOW_COOKIE));
  cookies.delete(FLOW_COOKIE, { path: '/auth', secure: secureCookies() });

  const code = url.searchParams.get('code') ?? undefined;
  const state = url.searchParams.get('state') ?? undefined;
  const authError = url.searchParams.get('error');

  if (!flow || !statesMatch(flow.state, state)) {
    throw redirect(303, authErrorPath('expired'));
  }

  if (authError) {
    if (authError === 'access_denied') throw redirect(303, flow.redirectTo);
    throw redirect(303, authErrorPath('failed'));
  }

  if (!code || !isCentralAuthConfigured()) {
    throw redirect(303, authErrorPath('failed'));
  }

  let sessionToken: string;
  try {
    const { user } = await centralAuth().exchangeCode(code, flow.codeVerifier);
    sessionToken = await createAppSession(user, request.headers.get('user-agent'));
  } catch (err) {
    if (err instanceof PryselSSOError && err.status === 403) {
      throw redirect(303, authErrorPath('blocked'));
    }
    if (err instanceof PryselSSOError && err.status >= 400 && err.status < 500) {
      throw redirect(303, authErrorPath('expired'));
    }
    throw redirect(303, authErrorPath('unavailable'));
  }

  cookies.set(SESSION_COOKIE, sessionToken, sessionCookieOptions());
  throw redirect(303, flow.redirectTo);
};
