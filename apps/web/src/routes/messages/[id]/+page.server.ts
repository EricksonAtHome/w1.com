import { error } from '@sveltejs/kit';
import type { PageServerLoad } from './$types';
import { ChatError, getConversation, getMessages, markRead } from '$lib/server/chat';

export const load: PageServerLoad = async ({ locals, params }) => {
  // the layout already sent signed-out visitors to the login page
  const userId = locals.user!.id;
  try {
    const conversation = await getConversation(userId, params.id);
    const messages = await getMessages(userId, params.id, { limit: 40 });
    await markRead(userId, params.id);
    return { conversation, messages, hasOlder: messages.length === 40 };
  } catch (err) {
    if (err instanceof ChatError) throw error(err.status, err.message);
    throw err;
  }
};
