import type { PageServerLoad } from './$types';
import { loadPage } from '$lib/server/page';

/** The product's home: the website's "home" page when the product uses the content module. */
export const load: PageServerLoad = async ({ locals, fetch }) => ({ home: await loadPage(locals, 'home', fetch) });
