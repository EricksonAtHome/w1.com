import { error } from '@sveltejs/kit';
import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals, params }) => {
  try {
    const book = await locals.arabicdiraco.getBookBySlugOrId(params.slug);
    if (!book) {
      throw error(404, { message: 'Book not found', code: 'NOT_FOUND' } as any);
    }

    const chapters = await locals.arabicdiraco.getBookChapters(book.id).catch(() => []);
    if (chapters.length === 0) {
      throw error(404, { message: 'No chapters found for this book.', code: 'NOT_FOUND' } as any);
    }

    const chapterIndex = chapters.findIndex(c => c.id === params.chapter || c.chapterNumber.toString() === params.chapter);
    if (chapterIndex === -1) {
      throw error(404, { message: 'Chapter not found', code: 'NOT_FOUND' } as any);
    }

    const currentChapter = chapters[chapterIndex];
    const prevChapter = chapterIndex > 0 ? chapters[chapterIndex - 1] : null;
    const nextChapter = chapterIndex < chapters.length - 1 ? chapters[chapterIndex + 1] : null;

    return {
      book,
      chapters,
      currentChapter,
      prevChapter,
      nextChapter
    };
  } catch (err: unknown) {
    if ((err as any)?.status === 404) throw err;
    throw error(404, { message: 'The requested chapter could not be found.', code: 'NOT_FOUND' } as any);
  }
};
