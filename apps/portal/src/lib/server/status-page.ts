/**
 * Small, self-contained pages for answers the portal gives before any product page can render: no product at this
 * address (404), maintenance (503) and the registry being unreachable (503). Text is escaped; no scripts.
 */
const esc = (s: string) => s.replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]!);

export function statusPage(status: number, title: string, message: string, options: { lang?: 'en' | 'ar'; retryAfter?: number } = {}) {
  const lang = options.lang ?? 'en';
  const html = `<!doctype html>
<html lang="${lang}" dir="${lang === 'ar' ? 'rtl' : 'ltr'}">
<head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="robots" content="noindex">
<title>${esc(title)}</title>
<style>
  :root { --ink: #121417; --muted: #6b7079; --band: #f5f5f7; --card-line: #eeeef1; }
  * { box-sizing: border-box; }
  body { margin: 0; min-height: 100vh; display: grid; place-items: center; padding: 1.25rem; background: var(--band);
         font-family: "Plus Jakarta Sans", system-ui, -apple-system, "Segoe UI", sans-serif; color: var(--ink); }
  main { max-width: 32rem; width: 100%; background: #fff; border: 1px solid var(--card-line); border-radius: 16px; padding: 2rem;
         box-shadow: 0 1px 2px rgba(16,18,24,.04), 0 8px 24px rgba(16,18,24,.06); }
  h1 { font-size: 1.375rem; letter-spacing: -0.015em; margin: 0 0 .5rem; }
  p { margin: 0; color: var(--muted); line-height: 1.6; }
  .k { font-size: 11px; font-weight: 600; text-transform: uppercase; letter-spacing: .06em; color: var(--muted); margin-bottom: .75rem; }
</style>
</head>
<body><main><div class="k">DIRACO</div><h1>${esc(title)}</h1><p>${esc(message)}</p></main></body>
</html>`;
  const headers: Record<string, string> = {
    'content-type': 'text/html; charset=utf-8',
    'cache-control': 'no-store',
    'x-content-type-options': 'nosniff',
    'referrer-policy': 'strict-origin-when-cross-origin',
    'content-security-policy': "default-src 'none'; style-src 'unsafe-inline'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'"
  };
  if (options.retryAfter) headers['retry-after'] = String(options.retryAfter);
  return new Response(html, { status, headers });
}
