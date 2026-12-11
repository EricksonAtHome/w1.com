import { createCipheriv, createDecipheriv, createHash, randomBytes } from 'node:crypto';
import type { Cookies } from '@sveltejs/kit';
import { PryselSSOError, type PryselUser } from '@prysel/sso';
import type { UserProfile } from '@arabicdiraco/sdk';
import { centralAuth, isCentralAuthConfigured, secureCookies } from './centralAuth';
import { isTooStale, needsRevalidation, toUserProfile } from './authFlow';

/**
 * The DIRACO website's session after sign-in at the central auth platform. This site keeps no
 * user database: the session is an encrypted, HttpOnly cookie holding the central user id, the
 * profile the auth platform returned and when it was last checked. No password, no tokens.
 */

export const SESSION_COOKIE = 'diraco_corp_session';
const SESSION_DAYS = 30;

interface SessionData {
  user: PryselUser;
  validatedAt: string;
  expiresAt: string;
}

function key(): Buffer | null {
  const secret = (process.env.SESSION_SECRET || '').trim();
  return secret.length >= 32 ? createHash('sha256').update(secret).digest() : null;
}

export function isSessionConfigured(): boolean {
  return key() !== null;
}

function seal(data: SessionData): string {
  const k = key();
  if (!k) throw new Error('SESSION_SECRET is not configured (at least 32 characters).');
  const iv = randomBytes(12);
  const cipher = createCipheriv('aes-256-gcm', k, iv);
  const body = Buffer.concat([cipher.update(JSON.stringify(data), 'utf8'), cipher.final()]);
  return Buffer.concat([iv, cipher.getAuthTag(), body]).toString('base64url');
}

function unseal(value: string): SessionData | null {
  const k = key();
  if (!k) return null;
  try {
    const raw = Buffer.from(value, 'base64url');
    const decipher = createDecipheriv('aes-256-gcm', k, raw.subarray(0, 12));
    decipher.setAuthTag(raw.subarray(12, 28));
    const json = Buffer.concat([decipher.update(raw.subarray(28)), decipher.final()]).toString('utf8');
    const data = JSON.parse(json) as SessionData;
    return data?.user?.id ? data : null;
  } catch {
    return null;
  }
}

function cookieOptions(maxAge: number) {
  return { path: '/', httpOnly: true, sameSite: 'lax' as const, secure: secureCookies(), maxAge };
}

function write(cookies: Cookies, data: SessionData) {
  const maxAge = Math.max(0, Math.floor((Date.parse(data.expiresAt) - Date.now()) / 1000));
  cookies.set(SESSION_COOKIE, seal(data), cookieOptions(maxAge));
}

export function startSession(cookies: Cookies, user: PryselUser) {
  const now = Date.now();
  write(cookies, {
    user,
    validatedAt: new Date(now).toISOString(),
    expiresAt: new Date(now + SESSION_DAYS * 24 * 60 * 60 * 1000).toISOString()
  });
}

export function endSession(cookies: Cookies) {
  cookies.delete(SESSION_COOKIE, { path: '/', secure: secureCookies() });
}

/**
 * The signed-in user, or null. Every few minutes the central account is checked again: profile
 * changes are picked up, and the session ends when the account was disabled or access revoked.
 * While the auth platform cannot be reached, the last known profile is used for up to a day.
 */
export async function getSessionUser(cookies: Cookies): Promise<UserProfile | null> {
  const value = cookies.get(SESSION_COOKIE);
  if (!value) return null;
  const data = unseal(value);
  if (!data || Date.parse(data.expiresAt) <= Date.now()) {
    endSession(cookies);
    return null;
  }

  if (needsRevalidation(data.validatedAt) && isCentralAuthConfigured()) {
    try {
      const { user } = await centralAuth().getUser(data.user.id);
      data.user = user;
      data.validatedAt = new Date().toISOString();
      write(cookies, data);
    } catch (err) {
      if ((err instanceof PryselSSOError && err.isAccessRevoked) || isTooStale(data.validatedAt)) {
        endSession(cookies);
        return null;
      }
    }
  }

  return toUserProfile(data.user);
}
