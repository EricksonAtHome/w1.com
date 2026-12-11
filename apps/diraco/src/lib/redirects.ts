/**
 * Addresses of the earlier site structure and where their content is now. DIRACO is an investment
 * company and holding group: the old Insurance page is gone, "Our Businesses" became "Our Group"
 * and business activities have their own pages under /activities.
 */
const moved: Record<string, string> = {
  '/insurance': '/investments',
  '/businesses': '/group',
  '/businesses/insurance': '/investments',
  '/businesses/investments': '/investments',
  '/corporate/group-structure': '/group'
};

/** The new address of an old one (without language prefix), or null when the address did not move. */
export function movedPath(path: string): string | null {
  const clean = path.length > 1 ? path.replace(/\/+$/, '') : path;
  if (moved[clean]) return moved[clean];
  const activity = /^\/businesses\/([a-z0-9-]+)$/.exec(clean);
  return activity ? `/activities/${activity[1]}` : null;
}
