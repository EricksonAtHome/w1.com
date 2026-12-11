import { error } from '@sveltejs/kit';
import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals, params }) => {
  try {
    const book = await locals.arabicdiraco.getBookBySlugOrId(params.slug);
    if (!book) {
      throw error(404, { message: 'Book not found', code: 'NOT_FOUND' } as any);
    }

    const [chapters, progress] = await Promise.all([
      locals.arabicdiraco.getBookChapters(book.id).catch(() => []),
      locals.user ? locals.arabicdiraco.getReadingProgress(book.id).catch(() => null) : null
    ]);

    return {
      book,
      chapters,
      progress
    };
  } catch (err: unknown) {
    if ((err as any)?.status === 404) throw err;
    throw error(404, { message: 'The requested book could not be found.', code: 'NOT_FOUND' } as any);
  }
};
