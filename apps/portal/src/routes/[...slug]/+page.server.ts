import { error } from '@sveltejs/kit';
import type { PageServerLoad } from './$types';
import { loadPage } from '$lib/server/page';

export const load: PageServerLoad = async ({ locals, params, fetch }) => {
  const slug = params.slug.replace(/\/+$/, '');
  if (!slug || slug === 'home' || !/^[a-z0-9][a-z0-9/-]*$/.test(slug)) error(404, 'Not found');
  const result = await loadPage(locals, slug, fetch);
  if (!result) error(404, 'Not found');
  return result;
};
