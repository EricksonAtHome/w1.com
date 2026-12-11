import { error, fail } from '@sveltejs/kit';
import type { Actions, PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals, params }) => {
  try {
    const playlist = await locals.arabicdiraco.getPlaylistById(params.id);
    if (!playlist) {
      throw error(404, { message: 'Playlist not found', code: 'NOT_FOUND' } as any);
    }
    return { playlist };
  } catch (err: unknown) {
    if ((err as any)?.status === 404) throw err;
    throw error(404, { message: 'Playlist not found.', code: 'NOT_FOUND' } as any);
  }
};

export const actions: Actions = {
  removeItem: async ({ request, locals, params }) => {
    if (!locals.user) {
      return fail(401, { error: 'Unauthorized' });
    }

    const formData = await request.formData();
    const itemId = formData.get('itemId')?.toString();

    if (!itemId) {
      return fail(400, { error: 'Missing item ID' });
    }

    try {
      await locals.arabicdiraco.removePlaylistItem(params.id, itemId);
      return { success: true };
    } catch {
      return fail(500, { error: 'Failed to remove item from playlist' });
    }
  }
};
