import type { RequestHandler } from './$types';
import { siteUrl } from '$lib/server/cms';

export const GET: RequestHandler = ({ url }) => {
  const base = siteUrl() || url.origin;
  return new Response(`User-agent: *\nAllow: /\n\nSitemap: ${base}/sitemap.xml\n`, {
    headers: { 'content-type': 'text/plain; charset=utf-8' }
  });
};
