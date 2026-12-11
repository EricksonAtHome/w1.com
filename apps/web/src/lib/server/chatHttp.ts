import { error, json } from '@sveltejs/kit';
import type { UserProfile } from '@arabicdiraco/sdk';
import { ChatError } from './chat';

/** Signed-in user for a chat API call, or a 401. */
export function requireUser(user: UserProfile | null): UserProfile {
  if (!user) throw error(401, 'Sign in to use chat.');
  return user;
}

/** Runs a chat action and turns ChatError into a JSON error with its status. */
export async function chatJson<T>(fn: () => Promise<T>): Promise<Response> {
  try {
    return json(await fn(), { headers: { 'cache-control': 'no-store' } });
  } catch (err) {
    if (err instanceof ChatError) return json({ error: err.message }, { status: err.status });
    throw err;
  }
}

/**
 * JSON body of a chat POST. Only application/json is accepted: a browser cannot send that
 * cross-site without a CORS preflight, so other sites cannot post messages as the user.
 */
export async function readJson(request: Request): Promise<Record<string, unknown>> {
  const type = request.headers.get('content-type') ?? '';
  if (!type.toLowerCase().startsWith('application/json')) throw error(415, 'Send JSON.');
  const body = await request.json().catch(() => null);
  return body && typeof body === 'object' ? (body as Record<string, unknown>) : {};
}
