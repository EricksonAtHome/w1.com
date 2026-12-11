import type { HomeFeedSection, UnifiedContentItem } from '@arabicdiraco/sdk';

export type SectionLayout = 'editorial' | 'rail' | 'list' | 'radio';

export function sectionSlug(title: string): string {
  return title.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/(^-|-$)/g, '') || 'section';
}

export function itemHref(item: Pick<UnifiedContentItem, 'type' | 'id'>): string {
  const type = (item.type || '').toLowerCase();
  if (type === 'article') return `/news/${item.id}`;
  if (type === 'podcast' || type === 'podcastepisode') return `/podcasts/${item.id}`;
  if (type === 'book') return `/books/${item.id}`;
  if (type === 'radiostation') return `/radio/${item.id}`;
  return `/audio/${item.id}`;
}

export function sectionHref(section: Pick<HomeFeedSection, 'title' | 'contentType'>): string {
  const type = section.contentType.toLowerCase();
  const title = section.title.toLowerCase();
  if (type === 'article') return '/news';
  if (type === 'podcast') return '/podcasts';
  if (type === 'book') return '/books';
  if (type === 'radiostation') return '/radio';
  if (type === 'audio' || type === 'audiotrack') return '/audio';
  if (title.includes('trending') || type === 'mixed') return '/discover';
  return '/discover';
}

export function editorialCopy(section: Pick<HomeFeedSection, 'title' | 'contentType'>): { kicker: string; heading: string } {
  const title = section.title.toLowerCase();
  const type = section.contentType.toLowerCase();

  if (title.includes('breaking')) return { kicker: 'Live', heading: 'Breaking news' };
  if (title.includes('recommended news') || (type === 'article' && !title.includes('breaking'))) {
    return { kicker: 'News', heading: 'The stories defining our week' };
  }
  if (title.includes('podcast')) return { kicker: 'Podcasts', heading: 'Listen to our latest briefings' };
  if (title.includes('trending')) return { kicker: 'Trending', heading: 'What audiences are into now' };
  if (title.includes('featured')) return { kicker: 'Featured', heading: 'Curated editorials & deep dives' };
  if (title.includes('continue listening')) return { kicker: 'For you', heading: 'Continue listening' };
  if (title.includes('continue reading')) return { kicker: 'For you', heading: 'Continue reading' };
  if (title.includes('creator')) return { kicker: 'Creators', heading: 'New from creators' };
  if (title.includes('audio') || type === 'audiotrack') return { kicker: 'Audio', heading: 'Audio to play next' };
  if (title.includes('book') || type === 'book') return { kicker: 'Books', heading: 'Books worth your time' };
  if (title.includes('radio') || type === 'radiostation') return { kicker: 'On air', heading: 'Live radio' };
  return { kicker: '', heading: section.title };
}

export function sectionLayout(section: Pick<HomeFeedSection, 'title' | 'contentType'>): SectionLayout {
  const type = section.contentType.toLowerCase();
  const title = section.title.toLowerCase();
  if (type === 'article') return 'editorial';
  if (title.includes('featured')) return 'editorial';
  if (type === 'mixed' || title.includes('trending')) return 'list';
  if (type === 'radiostation') return 'radio';
  return 'rail';
}

export function mediaCardType(type: string): 'podcast' | 'audio' | 'radio' | 'book' {
  const value = type.toLowerCase();
  if (value === 'podcast' || value === 'podcastepisode') return 'podcast';
  if (value === 'book') return 'book';
  if (value === 'radiostation') return 'radio';
  return 'audio';
}

export function formatStoryDate(publishedAtUtc?: string): string {
  if (!publishedAtUtc) return '';
  const date = new Date(publishedAtUtc);
  if (Number.isNaN(date.getTime())) return '';
  return date.toLocaleDateString(undefined, { month: 'short', day: 'numeric' });
}

export function shouldSkipSection(title: string): boolean {
  return title.toLowerCase() === 'breaking news';
}
