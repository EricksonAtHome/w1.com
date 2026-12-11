import { error, isHttpError, isRedirect, redirect } from '@sveltejs/kit';
import { episodePath, looksLikeId } from '$lib/podcasts/episodeLinks';
import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals, params, url }) => {
  try {
    const podcast = await locals.arabicdiraco.getPodcastBySlugOrId(params.slug).catch(() => null);
    if (!podcast) {
      // Home, saved and profile lists link episodes by id under /podcasts/{id}: send those to the episode's page.
      if (looksLikeId(params.slug)) {
        const episode = await locals.arabicdiraco.getEpisodeBySlugOrId(params.slug, { trackPlay: false }).catch(() => null);
        if (episode?.podcastId) throw redirect(301, episodePath(episode));
      }
      throw error(404, { message: 'Podcast show not found', code: 'NOT_FOUND' } as any);
    }

    const page = parseInt(url.searchParams.get('page') || '1', 10);
    const episodesRes = await locals.arabicdiraco.getEpisodes(podcast.id, page, 25).catch(() => ({ items: [], totalCount: 0 }));

    return {
      podcast,
      episodes: episodesRes.items,
      totalCount: episodesRes.totalCount,
      currentPage: page
    };
  } catch (err: unknown) {
    if (isRedirect(err) || (isHttpError(err) && err.status === 404)) throw err;
    throw error(404, { message: 'The requested podcast could not be found.', code: 'NOT_FOUND' } as any);
  }
};
