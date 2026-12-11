import type { PodcastEpisode } from '@arabicdiraco/sdk';

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** True for a database id (GUID). Only those are tried as an episode when no show has that slug or id. */
export function looksLikeId(value: string): boolean {
  return GUID.test(value);
}

/** The episode's own page: `/podcasts/{show}/episodes/{episode}`, using slugs where the API gives them. */
export function episodePath(episode: Pick<PodcastEpisode, 'id' | 'slug' | 'podcastId' | 'podcastSlug'>): string {
  const show = encodeURIComponent(episode.podcastSlug || episode.podcastId);
  const ep = encodeURIComponent(episode.slug || episode.id);
  return `/podcasts/${show}/episodes/${ep}`;
}
