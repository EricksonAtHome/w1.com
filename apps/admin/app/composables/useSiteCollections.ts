/** Collections a website can hold, with the labels editors see in the CMS. */
export interface SiteCollectionInfo {
  key: string;
  label: string;
  singular: string;
  description: string;
  /** Hint for the "Kicker" field of this collection. */
  kickerLabel: string;
  /** Whether the public site gives each item its own page. */
  hasPage: boolean;
}

export const siteCollections: SiteCollectionInfo[] = [
  { key: 'divisions', label: 'Business activities', singular: 'activity', description: 'What DIRACO does as an investment company and holding group (corporate holdings, strategic investments, acquisitions…). Each has its own page under /activities.', kickerLabel: 'Short label (shown above the title)', hasPage: true },
  { key: 'portfolio', label: 'Investment portfolio', singular: 'portfolio company', description: 'Portfolio companies and strategic investments. Mark items as featured to show them on the homepage.', kickerLabel: 'Sector', hasPage: false },
  { key: 'subsidiaries', label: 'Subsidiaries', singular: 'subsidiary', description: 'Companies owned by DIRACO, shown on Our Investments and Our Group.', kickerLabel: 'Sector, e.g. Real estate', hasPage: false },
  { key: 'leadership', label: 'Leadership profiles', singular: 'profile', description: 'Board members and management, shown on About and Governance.', kickerLabel: 'Role, e.g. Chief Executive Officer', hasPage: false },
  { key: 'news', label: 'News & announcements', singular: 'announcement', description: 'Corporate updates. Each item has its own page under /news.', kickerLabel: 'Type, e.g. Press release', hasPage: true },
  { key: 'partners', label: 'Strategic partners', singular: 'partner', description: 'Affiliated businesses and strategic partners, shown on the homepage and Our Group.', kickerLabel: 'Type of partnership', hasPage: false },
  { key: 'offices', label: 'Global presence', singular: 'location', description: 'Offices and locations shown under "Global presence" on the homepage.', kickerLabel: 'Region', hasPage: false }
];

export function findSiteCollection(key: string): SiteCollectionInfo {
  return siteCollections.find((c) => c.key === key) ?? {
    key,
    label: key,
    singular: 'item',
    description: '',
    kickerLabel: 'Kicker',
    hasPage: false
  };
}

/** Turns a title into a URL slug. */
export function slugify(value: string): string {
  return value
    .toLowerCase()
    .normalize('NFKD')
    .replace(/[̀-ͯ]/g, '')
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '');
}

export function errorMessage(err: unknown): string {
  if (err && typeof err === 'object' && 'message' in err) return String((err as { message: unknown }).message);
  return 'Something went wrong';
}
