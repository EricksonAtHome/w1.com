import { json } from '@sveltejs/kit';
import type { RequestHandler } from './$types';
import { getSuggestions } from '$lib/server/search/suggest';

/** Suggestions for the header search box. */
export const GET: RequestHandler = async ({ url, locals }) => {
  const q = url.searchParams.get('q') ?? '';
  const result = await getSuggestions(q, locals.arabicdiraco);
  return json(result, { headers: { 'cache-control': 'private, max-age=30' } });
};
