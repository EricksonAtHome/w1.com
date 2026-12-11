import type { PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals }) => {
  const stations = await locals.arabicdiraco.getRadioStations().catch(() => []);
  return { stations };
};
