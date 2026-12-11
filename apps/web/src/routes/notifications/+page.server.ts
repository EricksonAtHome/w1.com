import { redirect, fail } from '@sveltejs/kit';
import type { Actions, PageServerLoad } from './$types';

export const load: PageServerLoad = async ({ locals, url }) => {
  if (!locals.user) {
    throw redirect(303, '/login?redirectTo=/notifications');
  }

  const page = parseInt(url.searchParams.get('page') || '1', 10);
  const notifRes = await locals.arabicdiraco.getNotifications(page, 25).catch(() => ({ items: [], unreadCount: 0 }));

  return {
    notifications: notifRes.items,
    unreadCount: notifRes.unreadCount,
    accessToken: locals.accessToken,
    currentPage: page
  };
};

export const actions: Actions = {
  markRead: async ({ request, locals }) => {
    if (!locals.user) return fail(401, { error: 'Unauthorized' });
    const formData = await request.formData();
    const id = formData.get('id')?.toString();
    if (!id) return fail(400, { error: 'Missing notification ID' });

    try {
      await locals.arabicdiraco.markNotificationRead(id);
      return { success: true };
    } catch {
      return fail(500, { error: 'Failed to mark notification read' });
    }
  },

  markAllRead: async ({ locals }) => {
    if (!locals.user) return fail(401, { error: 'Unauthorized' });

    try {
      await locals.arabicdiraco.markAllNotificationsRead();
      return { success: true };
    } catch {
      return fail(500, { error: 'Failed to mark all notifications read' });
    }
  }
};
