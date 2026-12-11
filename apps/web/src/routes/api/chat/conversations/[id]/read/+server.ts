import type { RequestHandler } from './$types';
import { markRead } from '$lib/server/chat';
import { chatJson, readJson, requireUser } from '$lib/server/chatHttp';

export const POST: RequestHandler = async ({ locals, params, request }) => {
  const user = requireUser(locals.user);
  await readJson(request);
  return chatJson(async () => {
    await markRead(user.id, params.id);
    return { ok: true };
  });
};
