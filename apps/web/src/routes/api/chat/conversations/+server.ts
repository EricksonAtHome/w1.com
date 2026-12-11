import type { RequestHandler } from './$types';
import { listConversations, openConversation } from '$lib/server/chat';
import { chatJson, readJson, requireUser } from '$lib/server/chatHttp';

export const GET: RequestHandler = async ({ locals }) => {
  const user = requireUser(locals.user);
  return chatJson(async () => ({ conversations: await listConversations(user.id) }));
};

/** Body: { username } – opens (or creates) the conversation with that member. */
export const POST: RequestHandler = async ({ locals, request }) => {
  const user = requireUser(locals.user);
  const body = await readJson(request);
  return chatJson(async () => ({ id: await openConversation(user.id, String(body?.username ?? '')) }));
};
