import { redirect } from '@sveltejs/kit';
import type { RequestHandler } from './$types';

/** Email verification is handled by the central DIRACO auth platform. */
export const GET: RequestHandler = async () => {
  throw redirect(303, '/auth/login');
};
