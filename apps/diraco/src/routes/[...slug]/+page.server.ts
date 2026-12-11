import { redirect } from '@sveltejs/kit';
import type { PageServerLoad } from './$types';
import { loadPage } from '$lib/server/cms';

export const load: PageServerLoad = ({ fetch, params, locals }) => {
  const slug = params.slug.replace(/\/+$/, '');
  if (slug === 'home') redirect(301, locals.lang === 'ar' ? '/ar' : '/');
  return loadPage(fetch, slug, locals.lang);
};
