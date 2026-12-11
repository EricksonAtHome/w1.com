import { error, redirect } from '@sveltejs/kit';
import type { PageServerLoad } from './$types';
import { findProfile } from '$lib/server/siteProfile';
import { normalizeUsername } from '$lib/profile/username';

export const load: PageServerLoad = async ({ params, locals }) => {
  const wanted = normalizeUsername(params.username);
  if (wanted !== params.username) throw redirect(301, `/p/${encodeURIComponent(wanted)}`);

  const found = await findProfile(wanted).catch(() => null);
  if (!found) throw error(404, 'This profile does not exist.');
  if ('movedTo' in found) throw redirect(301, `/p/${encodeURIComponent(found.movedTo)}`);

  const p = found.profile;
  return {
    // public fields only: never the e-mail or account id
    profile: {
      username: p.username,
      displayName: p.displayName,
      avatarUrl: p.avatarUrl,
      bio: p.bio,
      location: p.location,
      website: p.website,
      interests: p.interests,
      createdAt: p.createdAt
    },
    isOwner: locals.user?.id === p.userId,
    // signed-in visitors can start a chat from the profile
    canMessage: !!locals.user && locals.user.id !== p.userId
  };
};
