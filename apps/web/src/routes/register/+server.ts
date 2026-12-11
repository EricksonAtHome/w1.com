import { redirect } from '@sveltejs/kit';
import type { RequestHandler } from './$types';
import { safeRedirectPath } from '$lib/server/authFlow';

/**
 * Accounts are created at the central DIRACO auth platform. Its sign-in page offers sign-up,
 * and the user comes back here signed in afterwards.
 */
export const GET: RequestHandler = async ({ url }) => {
  const redirectTo = safeRedirectPath(url.searchParams.get('redirectTo'));
  throw redirect(303, `/auth/login?redirectTo=${encodeURIComponent(redirectTo)}`);
};
