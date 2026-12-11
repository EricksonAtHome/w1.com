import { error } from '@sveltejs/kit';
import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals, params }) => {
  try {
    const track = await locals.arabicdiraco.getAudioTrackById(params.slug);
    if (!track) {
      throw error(404, { message: 'Track not found', code: 'NOT_FOUND' } as any);
    }

    const comments = await locals.arabicdiraco.getComments(track.id, 'AudioTrack').catch(() => []);

    return {
      track,
      comments
    };
  } catch (err: unknown) {
    if ((err as any)?.status === 404) throw err;
    throw error(404, { message: 'The requested audio track could not be found.', code: 'NOT_FOUND' } as any);
  }
};
