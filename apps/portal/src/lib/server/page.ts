import type { SiteEntry, SitePage } from '@arabicdiraco/sdk';
import { content, siteKeyOf } from './api';
import { collectionKey } from '$lib/collections';

/** A page of the product's website and the entries its collection blocks show; null when there is no such page. */
export async function loadPage(locals: App.Locals, slug: string, fetchImpl: typeof fetch) {
  const siteKey = siteKeyOf(locals.product);
  if (!siteKey) return null;
  const page: SitePage | null = await content.page(siteKey, slug, locals.lang, fetchImpl);
  if (!page) return null;
  const blocks = (page.sections ?? []).filter((b) => b.type === 'collection' && b.collection);
  const collections: Record<string, SiteEntry[]> = {};
  await Promise.all(
    blocks.map(async (b) => {
      try {
        collections[collectionKey(b)] = (await content.entries(siteKey, b, locals.lang, fetchImpl)) ?? [];
      } catch {
        collections[collectionKey(b)] = [];
      }
    })
  );
  return { page, collections };
}
