import { json } from '@sveltejs/kit';
import type { RequestHandler } from './$types';
import { checkUsernameFormat } from '$lib/profile/username';
import { isUsernameFree, profilesAvailable } from '$lib/server/siteProfile';

/** Live check for the username field on /profile/edit. Signed-in members only. */
export const GET: RequestHandler = async ({ url, locals }) => {
  if (!locals.user) return json({ error: 'Sign in first.' }, { status: 401 });
  if (!profilesAvailable()) return json({ error: 'Profiles are not available right now.' }, { status: 503 });

  const check = checkUsernameFormat(url.searchParams.get('u') ?? '');
  if (!check.ok) return json({ available: false, error: check.error });

  const free = await isUsernameFree(check.username, locals.user.id);
  return json(
    { available: free, username: check.username, error: free ? undefined : 'This username is already taken.' },
    { headers: { 'cache-control': 'no-store' } }
  );
};
