import { fail, redirect } from '@sveltejs/kit';
import type { Actions } from './$types';
import { ChatError, openConversation } from '$lib/server/chat';

export const actions: Actions = {
  /** Field `to`: the username to chat with. Used by the "New message" search and the profile button. */
  default: async ({ locals, request }) => {
    if (!locals.user) throw redirect(303, '/login?redirectTo=/messages');
    const to = String((await request.formData()).get('to') ?? '');
    let id: string;
    try {
      id = await openConversation(locals.user.id, to);
    } catch (err) {
      if (err instanceof ChatError) return fail(err.status, { to, error: err.message });
      throw err;
    }
    throw redirect(303, `/messages/${id}`);
  }
};
