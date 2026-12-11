/**
 * Rules for the public profile address /p/{username}.
 * Shared by the browser (live hints) and the server (the real check).
 */

export const USERNAME_MIN = 3;
export const USERNAME_MAX = 30;
export const USERNAME_HINT = 'Use 3–30 characters: lowercase letters, numbers, - or _. Start with a letter or number.';

const USERNAME_RE = /^[a-z0-9][a-z0-9_-]*$/;

/** Names that clash with site sections or could be mistaken for staff. */
const RESERVED = new Set([
  'about', 'account', 'admin', 'administrator', 'api', 'arabicdiraco', 'audio', 'auth', 'books',
  'contact', 'creators', 'diraco', 'discover', 'edit', 'help', 'login', 'logout', 'me', 'moderator',
  'news', 'notifications', 'null', 'official', 'p', 'playlists', 'podcasts', 'profile', 'radio',
  'register', 'root', 'saved', 'search', 'settings', 'staff', 'support', 'system', 'tv', 'undefined'
]);

export type UsernameCheck = { ok: true; username: string } | { ok: false; error: string };

export function normalizeUsername(raw: string): string {
  return raw.trim().replace(/^@+/, '').toLowerCase();
}

export function checkUsernameFormat(raw: string): UsernameCheck {
  const username = normalizeUsername(raw ?? '');
  if (username.length < USERNAME_MIN) return { ok: false, error: `At least ${USERNAME_MIN} characters.` };
  if (username.length > USERNAME_MAX) return { ok: false, error: `At most ${USERNAME_MAX} characters.` };
  if (!USERNAME_RE.test(username)) return { ok: false, error: USERNAME_HINT };
  if (RESERVED.has(username)) return { ok: false, error: 'This name is reserved. Please choose another.' };
  return { ok: true, username };
}

/**
 * Turns any name (e.g. the one from the DIRACO account) into a valid
 * starting username. It may still be taken; the caller adds a suffix then.
 */
export function suggestUsername(source: string | null | undefined): string {
  let base = (source ?? '')
    .toLowerCase()
    .normalize('NFKD')
    .replace(/[̀-ͯ]/g, '')
    .replace(/@.*$/, '')
    .replace(/[^a-z0-9_-]+/g, '-')
    .replace(/^[-_]+|[-_]+$/g, '')
    .slice(0, USERNAME_MAX - 4);
  if (base.length < USERNAME_MIN || RESERVED.has(base)) base = `reader-${base}`.replace(/-+$/, '');
  if (base.length < USERNAME_MIN) base = 'reader';
  return base.slice(0, USERNAME_MAX);
}
