import { error } from '@sveltejs/kit';
import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals, params }) => {
  try {
    const article = await locals.arabicdiraco.getArticleBySlugOrId(params.slug);
    if (!article) {
      throw error(404, { message: 'Article not found', code: 'NOT_FOUND' } as any);
    }

    const [comments, relatedRes] = await Promise.all([
      locals.arabicdiraco.getComments(article.id, 'Article').catch(() => []),
      locals.arabicdiraco.getNews({ category: article.category?.slug, pageSize: 7 }).catch(() => ({ items: [] }))
    ]);

    let relatedArticles = (relatedRes.items || []).filter(a => a.id !== article.id);
    if (relatedArticles.length < 6) {
      // thin section: top up with the latest stories from all sections
      const latest = await locals.arabicdiraco.getNews({ pageSize: 8 }).catch(() => ({ items: [] }));
      const seen = new Set([article.id, ...relatedArticles.map(a => a.id)]);
      relatedArticles = [...relatedArticles, ...(latest.items || []).filter(a => !seen.has(a.id))];
    }
    relatedArticles = relatedArticles.slice(0, 6);

    return {
      article,
      comments,
      relatedArticles
    };
  } catch (err: unknown) {
    if ((err as any)?.status === 404) throw err;
    throw error(404, { message: 'The requested article could not be found.', code: 'NOT_FOUND' } as any);
  }
};
