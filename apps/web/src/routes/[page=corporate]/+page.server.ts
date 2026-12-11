import type { PageServerLoad } from './$types';
import { loadCorporatePage } from '$lib/server/corporate';

export const load: PageServerLoad = (event) => loadCorporatePage(event, event.params.page);
