import { describe, expect, it } from 'vitest';
import { episodePath, looksLikeId } from '../../src/lib/podcasts/episodeLinks';

describe('episode links', () => {
  it('builds the episode page from the show and episode, preferring slugs', () => {
    expect(episodePath({ id: 'e1', slug: 'ep-1', podcastId: 'p1', podcastSlug: 'the-show' })).toBe('/podcasts/the-show/episodes/ep-1');
    expect(episodePath({ id: 'e1', slug: '', podcastId: 'p1' })).toBe('/podcasts/p1/episodes/e1');
    expect(episodePath({ id: 'e 1', slug: 'a/b', podcastId: 'p1' })).toBe('/podcasts/p1/episodes/a%2Fb');
  });

  it('only treats GUIDs as ids', () => {
    expect(looksLikeId('a4f86877-f334-4eee-8f7c-86a9e4b0322a')).toBe(true);
    expect(looksLikeId('the-sonic-horizon')).toBe(false);
    expect(looksLikeId('a4f86877-f334-4eee-8f7c-86a9e4b0322a/x')).toBe(false);
  });
});
