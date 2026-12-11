import { redirect } from '@sveltejs/kit';
import type { SavedItem, UserHistoryItem, UserSubscription } from '@arabicdiraco/sdk';
import type { PageServerLoad } from './$types';
import { ensureProfile, profilesAvailable } from '$lib/server/siteProfile';

export const load: PageServerLoad = async ({ locals, url }) => {
  if (!locals.user) {
    throw redirect(303, '/login?redirectTo=/profile');
  }

  const api = locals.arabicdiraco;
  const [saved, history, subscription, profile] = await Promise.all([
    api.getSavedItems(undefined, 1, 6).catch(() => ({ items: [] as SavedItem[], totalCount: 0 })),
    api.getUserHistory(1, 50).catch(() => ({ items: [] as UserHistoryItem[], totalCount: 0 })),
    api.getMySubscription().catch(() => null as UserSubscription | null),
    profilesAvailable() ? ensureProfile(locals.user).catch(() => null) : Promise.resolve(null)
  ]);

  return {
    user: locals.user,
    profile,
    saved: saved.items,
    savedCount: saved.totalCount,
    history: history.items,
    subscription,
    justSaved: url.searchParams.get('saved') === '1'
  };
};
