import { redirect, type RequestHandler } from '@sveltejs/kit';
import { endSession } from '$lib/server/session';
import { centralAuth, isCentralAuthConfigured, siteUrl } from '$lib/server/centralAuth';

/** Sign out here, then at the central auth platform (central logout), then back to the home page. */
export const POST: RequestHandler = async ({ cookies }) => {
  endSession(cookies);
  if (isCentralAuthConfigured()) throw redirect(303, centralAuth().createLogoutUrl(`${siteUrl()}/`));
  throw redirect(303, '/');
};
