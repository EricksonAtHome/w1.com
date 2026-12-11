import type { PageServerLoad } from './$types';
import { loadActivity } from '$lib/server/corporate';

export const load: PageServerLoad = (event) => loadActivity(event, event.params.slug);
