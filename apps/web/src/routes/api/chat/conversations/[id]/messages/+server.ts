import type { RequestHandler } from './$types';
import { getConversation, getMessages, markRead, sendMessage } from '$lib/server/chat';
import { chatJson, readJson, requireUser } from '$lib/server/chatHttp';

/** ?after=ISO for new messages since the last poll, ?before=ISO for older ones. */
export const GET: RequestHandler = async ({ locals, params, url }) => {
  const user = requireUser(locals.user);
  return chatJson(async () => {
    const after = url.searchParams.get('after') ?? undefined;
    const before = url.searchParams.get('before') ?? undefined;
    const messages = await getMessages(user.id, params.id, { after, before });
    // the reader has the conversation open, so it counts as read
    if (!before) await markRead(user.id, params.id);
    const { otherReadAt } = await getConversation(user.id, params.id);
    return { messages, otherReadAt };
  });
};

/** Body: { body } */
export const POST: RequestHandler = async ({ locals, params, request }) => {
  const user = requireUser(locals.user);
  const payload = await readJson(request);
  return chatJson(async () => ({ message: await sendMessage(user.id, params.id, payload?.body) }));
};
