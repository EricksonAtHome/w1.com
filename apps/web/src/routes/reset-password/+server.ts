import { redirect } from '@sveltejs/kit';
import type { RequestHandler } from './$types';
import { forgotPasswordUrl } from '$lib/server/centralAuth';
import { authErrorPath } from '$lib/server/authFlow';

/** Passwords are managed by the central DIRACO auth platform. */
export const GET: RequestHandler = async () => {
  const url = forgotPasswordUrl();
  if (!url) throw redirect(303, authErrorPath('unavailable'));
  throw redirect(303, url);
};
