import { redirect } from '@sveltejs/kit';
import type { LayoutServerLoad } from './$types';
import { chatAvailable, listConversations } from '$lib/server/chat';

export const load: LayoutServerLoad = async ({ locals, url, depends }) => {
  if (!locals.user) throw redirect(303, `/login?redirectTo=${encodeURIComponent(url.pathname)}`);
  depends('chat:list');
  const available = chatAvailable();
  const conversations = available ? await listConversations(locals.user.id).catch(() => []) : [];
  return { available, conversations };
};
