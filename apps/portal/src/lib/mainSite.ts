/**
 * Search, log in and "Become a member" are the same on every DIRACO website: they lead to the main website, whose
 * address an administrator sets under Menu & footer. Without a usable address (http or https) they are left out,
 * the same as the menu links that point at the main website.
 */
export interface MainSiteLinks {
  /** scheme://host[:port] of the main website, for the page's form-action rule. */
  origin: string;
  search: string;
  login: string;
  register: string;
}

export function mainSiteLinks(mainSiteUrl: string | null | undefined): MainSiteLinks | null {
  if (!mainSiteUrl) return null;
  let url: URL;
  try {
    url = new URL(mainSiteUrl.trim());
  } catch {
    return null;
  }
  if (url.protocol !== 'https:' && url.protocol !== 'http:') return null;
  if (url.username || url.password) return null;
  const base = `${url.origin}${url.pathname.replace(/\/+$/, '')}`;
  return { origin: url.origin, search: `${base}/search`, login: `${base}/login`, register: `${base}/register` };
}

/**
 * The search box sends its form to the main website. The page's Content-Security-Policy allows forms to this site only
 * (form-action 'self'), so the main website's origin is added to that one directive; everything else stays as it is.
 * Only a plain origin is accepted, so nothing else can be slipped into the header.
 */
export function allowFormTarget(csp: string, origin: string): string {
  if (!/^https?:\/\/[a-z0-9.-]+(:\d{1,5})?$/i.test(origin)) return csp;
  return csp
    .split(';')
    .map((part) => {
      const directive = part.trim();
      if (!/^form-action(\s|$)/i.test(directive) || directive.includes(origin)) return part;
      if (/'none'/.test(directive)) return part;
      return `${part.replace(/\s+$/, '')} ${origin}`;
    })
    .join(';');
}
