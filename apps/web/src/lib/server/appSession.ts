import { createHash, randomBytes } from 'node:crypto';
import { PryselSSOError, type PryselUser } from '@prysel/sso';
import type { UserProfile } from '@arabicdiraco/sdk';
import { ensureSiteSchema, getTurso, isTursoConfigured } from './turso';
import { centralAuth, isCentralAuthConfigured, secureCookies } from './centralAuth';
import { isTooStale, needsRevalidation, toUserProfile } from './authFlow';

/**
 * The website's own session after a user signed in at the central auth platform.
 * It stores no password and no identity of its own: only the central user id and the
 * profile the auth platform returned, re-checked every few minutes.
 */

export const SESSION_COOKIE = 'diraco_session';
const SESSION_DAYS = 30;

interface SessionRow {
  id: string;
  user_id: string;
  user_json: string;
  validated_at: string;
}

function hashToken(token: string): string {
  return createHash('sha256').update(token).digest('hex');
}

export function isSessionStoreConfigured(): boolean {
  return isTursoConfigured();
}

export async function createAppSession(user: PryselUser, userAgent?: string | null): Promise<string> {
  await ensureSiteSchema();
  const token = randomBytes(32).toString('base64url');
  const now = new Date();
  await getTurso().execute({
    sql: `INSERT INTO auth_sessions (id, user_id, token_hash, user_json, validated_at, expires_at, created_at, user_agent)
          VALUES (?, ?, ?, ?, ?, ?, ?, ?)`,
    args: [
      crypto.randomUUID(),
      user.id,
      hashToken(token),
      JSON.stringify(user),
      now.toISOString(),
      new Date(now.getTime() + SESSION_DAYS * 24 * 60 * 60 * 1000).toISOString(),
      now.toISOString(),
      userAgent?.slice(0, 300) ?? null
    ]
  });
  return token;
}

/**
 * The signed-in user for a session cookie, or null. Every few minutes the user is checked
 * again at the auth platform: profile changes are picked up, and the session ends when the
 * account was disabled or the user's access to this site was revoked. When the auth platform
 * cannot be reached, the last known profile is used for up to a day.
 */
export async function getSessionUser(token: string | undefined): Promise<UserProfile | null> {
  if (!token || !isTursoConfigured()) return null;
  await ensureSiteSchema();
  const db = getTurso();
  const result = await db.execute({
    sql: `SELECT id, user_id, user_json, validated_at FROM auth_sessions
          WHERE token_hash = ? AND expires_at > ? LIMIT 1`,
    args: [hashToken(token), new Date().toISOString()]
  });
  const row = result.rows[0] as unknown as SessionRow | undefined;
  if (!row) return null;

  let user = JSON.parse(row.user_json) as PryselUser;

  if (needsRevalidation(row.validated_at) && isCentralAuthConfigured()) {
    try {
      const current = await centralAuth().getUser(row.user_id);
      user = current.user;
      await db.execute({
        sql: 'UPDATE auth_sessions SET user_json = ?, validated_at = ? WHERE user_id = ?',
        args: [JSON.stringify(user), new Date().toISOString(), row.user_id]
      });
    } catch (err) {
      if (err instanceof PryselSSOError && err.isAccessRevoked) {
        await endAllSessions(row.user_id);
        return null;
      }
      // Auth platform unreachable or failing: keep the last known profile for a limited time.
      if (isTooStale(row.validated_at)) {
        await endAppSession(token);
        return null;
      }
    }
  }

  return toUserProfile(user);
}

export async function endAppSession(token: string | undefined): Promise<void> {
  if (!token || !isTursoConfigured()) return;
  await ensureSiteSchema();
  await getTurso().execute({
    sql: 'DELETE FROM auth_sessions WHERE token_hash = ?',
    args: [hashToken(token)]
  });
}

export async function endAllSessions(userId: string): Promise<void> {
  await getTurso().execute({ sql: 'DELETE FROM auth_sessions WHERE user_id = ?', args: [userId] });
}

export async function revokeOtherSessions(userId: string, currentToken: string): Promise<void> {
  await ensureSiteSchema();
  await getTurso().execute({
    sql: 'DELETE FROM auth_sessions WHERE user_id = ? AND token_hash != ?',
    args: [userId, hashToken(currentToken)]
  });
}

export function sessionCookieOptions() {
  return {
    path: '/',
    httpOnly: true,
    sameSite: 'lax' as const,
    secure: secureCookies(),
    maxAge: SESSION_DAYS * 24 * 60 * 60
  };
}

/** Website-only settings, keyed by the central user id. */
export async function getSitePreferences(userId: string) {
  await ensureSiteSchema();
  const result = await getTurso().execute({
    sql: 'SELECT autoplay_media, personalized_recommendations FROM user_preferences WHERE user_id = ?',
    args: [userId]
  });
  const row = result.rows[0] as unknown as { autoplay_media: number; personalized_recommendations: number } | undefined;
  return {
    autoplayMedia: row ? row.autoplay_media === 1 : true,
    personalizedRecommendations: row ? row.personalized_recommendations === 1 : true
  };
}

export async function updateSitePreferences(
  userId: string,
  input: { autoplayMedia: boolean; personalizedRecommendations: boolean }
): Promise<void> {
  await ensureSiteSchema();
  await getTurso().execute({
    sql: `INSERT INTO user_preferences (user_id, autoplay_media, personalized_recommendations, updated_at)
          VALUES (?, ?, ?, ?)
          ON CONFLICT(user_id) DO UPDATE SET
            autoplay_media = excluded.autoplay_media,
            personalized_recommendations = excluded.personalized_recommendations,
            updated_at = excluded.updated_at`,
    args: [userId, input.autoplayMedia ? 1 : 0, input.personalizedRecommendations ? 1 : 0, new Date().toISOString()]
  });
}
