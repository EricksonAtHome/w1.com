import type { SiteBlock } from '@arabicdiraco/sdk';

/** The key a collection block's entries are stored under, on the server and in the page. */
export const collectionKey = (b: Pick<SiteBlock, 'collection' | 'featuredOnly' | 'limit'>) =>
  [b.collection, b.featuredOnly ? 'featured' : 'all', b.limit || 0].join(':');
