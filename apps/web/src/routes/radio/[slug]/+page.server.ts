import { error } from '@sveltejs/kit';
import type { RadioStation } from '@arabicdiraco/sdk';
import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals, params }) => {
  try {
    // The API looks stations up by id only, so a slug is matched against the station list.
    const all = await locals.arabicdiraco.getRadioStations().catch(() => [] as RadioStation[]);
    const isId = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(params.slug);
    const match = isId ? undefined : all.find((s) => s.slug === params.slug);
    const station = match
      ? await locals.arabicdiraco.getRadioStationBySlugOrId(match.id).catch(() => match)
      : await locals.arabicdiraco.getRadioStationBySlugOrId(params.slug);
    if (!station) {
      throw error(404, { message: 'Radio station not found', code: 'NOT_FOUND' } as any);
    }
    const others = all.filter((s) => s.id !== station.id).slice(0, 6);
    return { station, others };
  } catch (err: unknown) {
    if ((err as any)?.status === 404) throw err;
    throw error(404, { message: 'The requested radio station could not be found.', code: 'NOT_FOUND' } as any);
  }
};
