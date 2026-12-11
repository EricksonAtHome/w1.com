import type { RequestHandler } from './$types';

export const GET: RequestHandler = async ({ locals }) => {
  const baseUrl = 'https://diraco.com';

  const [articlesRes, podcastsRes, booksRes, stations] = await Promise.all([
    locals.arabicdiraco.getNews({ pageSize: 100 }).catch(() => ({ items: [] })),
    locals.arabicdiraco.getPodcasts({ pageSize: 50 }).catch(() => ({ items: [] })),
    locals.arabicdiraco.getBooks({ pageSize: 50 }).catch(() => ({ items: [] })),
    locals.arabicdiraco.getRadioStations().catch(() => [])
  ]);

  const staticRoutes = [
    { path: '', priority: '1.0', changefreq: 'hourly' },
    { path: '/news', priority: '0.9', changefreq: 'hourly' },
    { path: '/podcasts', priority: '0.8', changefreq: 'daily' },
    { path: '/audio', priority: '0.8', changefreq: 'daily' },
    { path: '/radio', priority: '0.8', changefreq: 'hourly' },
    { path: '/books', priority: '0.7', changefreq: 'daily' },
    { path: '/discover', priority: '0.7', changefreq: 'hourly' },
    { path: '/creators', priority: '0.6', changefreq: 'weekly' }
  ];

  const sitemapXml = `<?xml version="1.0" encoding="UTF-8"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
${staticRoutes
  .map(
    r => `  <url>
    <loc>${baseUrl}${r.path}</loc>
    <changefreq>${r.changefreq}</changefreq>
    <priority>${r.priority}</priority>
  </url>`
  )
  .join('\n')}
${(articlesRes.items || [])
  .map(
    a => `  <url>
    <loc>${baseUrl}/news/${a.slug}</loc>
    <lastmod>${new Date(a.updatedAtUtc || a.publishedAtUtc).toISOString()}</lastmod>
    <changefreq>daily</changefreq>
    <priority>0.8</priority>
  </url>`
  )
  .join('\n')}
${(podcastsRes.items || [])
  .map(
    p => `  <url>
    <loc>${baseUrl}/podcasts/${p.slug}</loc>
    <changefreq>weekly</changefreq>
    <priority>0.7</priority>
  </url>`
  )
  .join('\n')}
${(booksRes.items || [])
  .map(
    b => `  <url>
    <loc>${baseUrl}/books/${b.slug || b.id}</loc>
    <changefreq>monthly</changefreq>
    <priority>0.7</priority>
  </url>`
  )
  .join('\n')}
${(stations || [])
  .map(
    s => `  <url>
    <loc>${baseUrl}/radio/${s.slug}</loc>
    <changefreq>hourly</changefreq>
    <priority>0.7</priority>
  </url>`
  )
  .join('\n')}
</urlset>`;

  return new Response(sitemapXml.trim(), {
    headers: {
      'Content-Type': 'application/xml; charset=utf-8',
      'Cache-Control': 'public, max-age=3600, s-maxage=14400'
    }
  });
};
