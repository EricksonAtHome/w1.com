import { redirect, fail } from '@sveltejs/kit';
import type { Actions, PageServerLoad } from './$types';
import type { ContentType } from '@arabicdiraco/sdk';

export const load: PageServerLoad = async ({ locals, url }) => {
  if (!locals.user) {
    throw redirect(303, '/login?redirectTo=/saved');
  }

  const type = (url.searchParams.get('type') as ContentType) || undefined;
  const page = parseInt(url.searchParams.get('page') || '1', 10);

  const savedRes = await locals.arabicdiraco.getSavedItems(type, page, 24).catch(() => ({ items: [], totalCount: 0 }));

  return {
    savedItems: savedRes.items,
    totalCount: savedRes.totalCount,
    currentPage: page,
    selectedType: type
  };
};

export const actions: Actions = {
  remove: async ({ request, locals }) => {
    if (!locals.user) {
      return fail(401, { error: 'Unauthorized' });
    }

    const formData = await request.formData();
    const id = formData.get('id')?.toString();

    if (!id) {
      return fail(400, { error: 'Missing saved item id' });
    }

    try {
      await locals.arabicdiraco.removeSavedItem(id);
      return { success: true };
    } catch {
      return fail(500, { error: 'Failed to remove saved item' });
    }
  }
};
