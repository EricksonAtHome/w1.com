import type { PageServerLoad } from './$types';
import { loadCorporatePage } from '$lib/server/corporate';

export const load: PageServerLoad = (event) => {
  const rest = event.params.rest.replace(/\/+$/, '');
  return loadCorporatePage(event, rest ? `corporate/${rest}` : 'corporate');
};
