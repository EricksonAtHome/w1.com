import type { Handle } from '@sveltejs/kit';
import { products } from '$lib/server/api';
import { isLocalHost, RegistryUnavailable } from '$lib/server/products';
import { statusPage } from '$lib/server/status-page';
import { allowFormTarget } from '$lib/mainSite';

/** Answered for any host, so the admin can check that a domain reaches the portal (see the route). */
const OPEN_PATHS = new Set(['/.well-known/diraco-portal', '/healthz']);

/**
 * Every request: find the product for the host in the registry, then send visitors of a secondary domain to the
 * primary one, show maintenance, or render the product's pages. Unknown hosts get a 404 page.
 */
export const handle: Handle = async ({ event, resolve }) => {
  if (OPEN_PATHS.has(event.url.pathname)) return resolve(event);

  let resolution;
  try {
    resolution = await products.resolve(event.url.host);
  } catch (err) {
    if (!(err instanceof RegistryUnavailable)) throw err;
    console.error(err.message);
    return statusPage(503, 'Temporarily unavailable', 'This service can’t be shown right now. Please try again in a minute.', { retryAfter: 60 });
  }
  if (resolution.kind === 'none')
    return statusPage(404, 'Nothing here yet', 'There is no DIRACO service at this address.');

  const product = resolution.product;
  const lang = product.settings?.defaultLanguage === 'ar' ? 'ar' : 'en';

  // Product domains are served over HTTPS (the API only accepts HTTPS checks in production); local test hosts aren't.
  const secure = !isLocalHost(product.host);

  if (product.redirect && product.primaryHost) {
    const port = event.url.port ? `:${event.url.port}` : '';
    const location = `${secure ? 'https' : 'http'}://${product.primaryHost}${port}${event.url.pathname}${event.url.search}`;
    return new Response(null, { status: 308, headers: { location, 'cache-control': 'no-store' } });
  }

  if (product.product.status === 'maintenance') {
    const message = product.product.maintenanceMessage ||
      (lang === 'ar' ? 'نعمل على تحسين الخدمة وسنعود قريبًا.' : 'We are improving this service and will be back shortly.');
    return statusPage(503, product.product.name, message, { lang, retryAfter: 600 });
  }

  event.locals.product = product;
  event.locals.lang = lang;

  const response = await resolve(event, {
    transformPageChunk: ({ html }) => html.replace('%portal.lang%', lang).replace('%portal.dir%', lang === 'ar' ? 'rtl' : 'ltr')
  });
  const csp = response.headers.get('content-security-policy');
  if (csp && event.locals.mainSiteOrigin) response.headers.set('content-security-policy', allowFormTarget(csp, event.locals.mainSiteOrigin));
  response.headers.set('x-content-type-options', 'nosniff');
  response.headers.set('referrer-policy', 'strict-origin-when-cross-origin');
  response.headers.set('permissions-policy', 'camera=(), microphone=(), geolocation=()');
  if (secure) response.headers.set('strict-transport-security', 'max-age=31536000');
  return response;
};
