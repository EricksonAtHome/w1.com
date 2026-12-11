import { fail, redirect } from '@sveltejs/kit';
import type { Actions, PageServerLoad } from './$types';
import { ensureProfile, ProfileError, profilesAvailable, updateProfile } from '$lib/server/siteProfile';
import { accountUrl } from '$lib/server/centralAuth';

export const load: PageServerLoad = async ({ locals }) => {
  if (!locals.user) throw redirect(303, '/login?redirectTo=/profile/edit');

  const profile = profilesAvailable() ? await ensureProfile(locals.user).catch(() => null) : null;
  return { user: locals.user, profile, accountUrl: accountUrl() };
};

export const actions: Actions = {
  default: async ({ request, locals }) => {
    if (!locals.user) return fail(401, { errors: { username: 'Please sign in again.' } });

    const form = await request.formData();
    const values = {
      username: String(form.get('username') ?? ''),
      displayName: String(form.get('displayName') ?? ''),
      bio: String(form.get('bio') ?? ''),
      location: String(form.get('location') ?? ''),
      website: String(form.get('website') ?? ''),
      interests: form.getAll('interests').map(String)
    };

    try {
      await updateProfile(locals.user.id, values);
    } catch (err) {
      if (err instanceof ProfileError) return fail(400, { values, errors: err.fields });
      return fail(500, { values, errors: { username: 'Your profile could not be saved. Please try again.' } });
    }

    throw redirect(303, '/profile?saved=1');
  }
};
