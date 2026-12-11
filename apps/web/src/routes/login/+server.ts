import { redirect } from '@sveltejs/kit';
import type { RequestHandler } from './$types';
import { safeRedirectPath } from '$lib/server/authFlow';

/** Sign-in lives at the central DIRACO auth platform; this address forwards there. */
export const GET: RequestHandler = async ({ url }) => {
  const redirectTo = safeRedirectPath(url.searchParams.get('redirectTo'));
  throw redirect(303, `/auth/login?redirectTo=${encodeURIComponent(redirectTo)}`);
};
