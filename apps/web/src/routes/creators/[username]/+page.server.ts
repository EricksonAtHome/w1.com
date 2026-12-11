import { error } from '@sveltejs/kit';
import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals, params }) => {
  try {
    const creator = await locals.arabicdiraco.getCreatorByUsername(params.username);
    if (!creator) {
      throw error(404, { message: 'Creator not found', code: 'NOT_FOUND' } as any);
    }

    const articlesRes = await locals.arabicdiraco.getNews({
      query: creator.displayName,
      pageSize: 6
    }).catch(() => ({ items: [] }));

    return {
      creator,
      articles: articlesRes.items
    };
  } catch (err: unknown) {
    if ((err as any)?.status === 404) throw err;
    throw error(404, { message: 'The requested creator profile could not be found.', code: 'NOT_FOUND' } as any);
  }
};
