import type { PageServerLoad } from './$types';
import { loadPage } from '$lib/server/cms';

export const load: PageServerLoad = ({ fetch, locals }) => loadPage(fetch, 'home', locals.lang);
