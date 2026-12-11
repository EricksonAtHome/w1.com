import { redirect, fail } from '@sveltejs/kit';
import type { Actions, PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals }) => {
  if (!locals.user) {
    throw redirect(303, '/login?redirectTo=/playlists');
  }

  const playlists = await locals.arabicdiraco.getPlaylists().catch(() => []);
  return { playlists };
};

export const actions: Actions = {
  create: async ({ request, locals }) => {
    if (!locals.user) {
      return fail(401, { error: 'Unauthorized' });
    }

    const formData = await request.formData();
    const title = formData.get('title')?.toString()?.trim();
    const description = formData.get('description')?.toString()?.trim();
    const isPublic = formData.get('isPublic') === 'on';

    if (!title) {
      return fail(400, { error: 'Please enter a playlist title.' });
    }

    try {
      const created = await locals.arabicdiraco.createPlaylist({ title, description, isPublic });
      return { success: true, created };
    } catch {
      return fail(500, { error: 'Failed to create playlist. Please try again.' });
    }
  }
};
