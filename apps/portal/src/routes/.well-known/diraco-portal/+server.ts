import { json } from '@sveltejs/kit';
import type { RequestHandler } from './$types';
import { products } from '$lib/server/api';
import { normalizeHost } from '$lib/server/products';

/**
 * Lets the API check a domain: it proves the request for this host reached the DIRACO portal by echoing the check's
 * random challenge and the host, and says which product is live here (null while none is).
 */
export const GET: RequestHandler = async ({ url }) => {
  const challenge = url.searchParams.get('challenge') ?? '';
  let product: string | null = null;
  try {
    const r = await products.resolve(url.host);
    if (r.kind === 'product') product = r.product.product.key;
  } catch {
    product = null;
  }
  return json(
    { portal: 'diraco-portal', host: normalizeHost(url.host), challenge: /^[a-f0-9]{32}$/.test(challenge) ? challenge : null, product },
    { headers: { 'cache-control': 'no-store' } }
  );
};
