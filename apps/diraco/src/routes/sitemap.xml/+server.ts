import type { RequestHandler } from './$types';
import { cmsClient, SITE_KEY, siteUrl } from '$lib/server/cms';
import { ARABIC_PREFIX } from '$lib/language';

const escape = (s: string) => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');

export const GET: RequestHandler = async ({ fetch, url }) => {
  const client = cmsClient(fetch);
  const base = siteUrl() || url.origin;
  const [pages, divisions, news] = await Promise.all([
    client.getSitePages(SITE_KEY).catch(() => []),
    client.getSiteEntries(SITE_KEY, { collection: 'divisions' }).catch(() => []),
    client.getSiteEntries(SITE_KEY, { collection: 'news' }).catch(() => [])
  ]);

  const items = [
    ...pages.map((p) => ({ loc: p.slug === 'home' ? '/' : `/${p.slug}`, lastmod: p.updatedAtUtc })),
    ...divisions.map((d) => ({ loc: `/activities/${d.slug}`, lastmod: d.updatedAtUtc })),
    ...news.map((n) => ({ loc: `/news/${n.slug}`, lastmod: n.updatedAtUtc }))
  ];

  // Every page in English and in Arabic (/ar/…), each pointing to the other language.
  const entry = (loc: string, lastmod: string | null | undefined, english: string, arabic: string) =>
    `  <url><loc>${escape(base + loc)}</loc>${lastmod ? `<lastmod>${lastmod.slice(0, 10)}</lastmod>` : ''}` +
    `<xhtml:link rel="alternate" hreflang="en" href="${escape(base + english)}"/>` +
    `<xhtml:link rel="alternate" hreflang="ar" href="${escape(base + arabic)}"/></url>`;
  const arabic = (loc: string) => (loc === '/' ? ARABIC_PREFIX : ARABIC_PREFIX + loc);

  const body = `<?xml version="1.0" encoding="UTF-8"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9" xmlns:xhtml="http://www.w3.org/1999/xhtml">
${items
  .flatMap((i) => [entry(i.loc, i.lastmod, i.loc, arabic(i.loc)), entry(arabic(i.loc), i.lastmod, i.loc, arabic(i.loc))])
  .join('\n')}
</urlset>`;

  return new Response(body, {
    headers: { 'content-type': 'application/xml; charset=utf-8', 'cache-control': 'public, max-age=3600' }
  });
};
