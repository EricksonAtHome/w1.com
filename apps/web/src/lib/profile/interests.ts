/** Topics a member can show on their public profile. */
export const interestOptions = [
  { id: 'news', label: 'News', blurb: 'Reporting and analysis', href: '/news' },
  { id: 'podcasts', label: 'Podcasts', blurb: 'Stories worth hearing', href: '/podcasts' },
  { id: 'radio', label: 'Live radio', blurb: 'On air around the clock', href: '/radio' },
  { id: 'tv', label: 'TV & video', blurb: 'Live and on demand', href: '/tv' },
  { id: 'books', label: 'Books', blurb: 'The digital reading room', href: '/books' },
  { id: 'audio', label: 'Audio', blurb: 'High-fidelity listening', href: '/audio' }
] as const;

export type InterestId = (typeof interestOptions)[number]['id'];

export function cleanInterests(values: unknown): InterestId[] {
  const allowed = new Set<string>(interestOptions.map((o) => o.id));
  const list = Array.isArray(values) ? values : [];
  return [...new Set(list.map(String).filter((v) => allowed.has(v)))] as InterestId[];
}
