import type { RequestHandler } from './$types';
import { searchPeople } from '$lib/server/chat';
import { chatJson, requireUser } from '$lib/server/chatHttp';

export const GET: RequestHandler = async ({ locals, url }) => {
  const user = requireUser(locals.user);
  return chatJson(async () => ({ people: await searchPeople(user.id, url.searchParams.get('q') ?? '') }));
};
