import type { UserProfile } from '@arabicdiraco/sdk';
import { ensureSiteSchema, getTurso, isTursoConfigured } from './turso';
import { checkUsernameFormat, suggestUsername } from '$lib/profile/username';
import { cleanInterests, type InterestId } from '$lib/profile/interests';

/**
 * The member's public profile on this website. Identity (e-mail, password, account
 * name) stays with the central DIRACO account; this only holds what the member shows
 * here: the /p/ address, display name, bio, location, website and interests.
 */
export interface SiteProfile {
  userId: string;
  username: string;
  displayName: string;
  avatarUrl: string | null;
  bio: string | null;
  location: string | null;
  website: string | null;
  interests: InterestId[];
  createdAt: string;
  updatedAt: string;
}

export interface ProfileUpdate {
  username: string;
  displayName: string;
  bio: string;
  location: string;
  website: string;
  interests: string[];
}

export type FieldErrors = Partial<Record<keyof ProfileUpdate, string>>;

export class ProfileError extends Error {
  constructor(public readonly fields: FieldErrors) {
    super('Profile not saved');
  }
}

type Row = Record<string, unknown>;

function fromRow(r: Row): SiteProfile {
  let interests: InterestId[] = [];
  try {
    interests = cleanInterests(JSON.parse(String(r.interests ?? '[]')));
  } catch {
    interests = [];
  }
  const str = (v: unknown) => (v === null || v === undefined || v === '' ? null : String(v));
  return {
    userId: String(r.user_id),
    username: String(r.username),
    displayName: String(r.display_name),
    avatarUrl: str(r.avatar_url),
    bio: str(r.bio),
    location: str(r.location),
    website: str(r.website),
    interests,
    createdAt: String(r.created_at),
    updatedAt: String(r.updated_at)
  };
}

export function profilesAvailable(): boolean {
  return isTursoConfigured();
}

export async function getProfileByUserId(userId: string): Promise<SiteProfile | null> {
  if (!isTursoConfigured()) return null;
  await ensureSiteSchema();
  const res = await getTurso().execute({ sql: 'SELECT * FROM site_profiles WHERE user_id = ? LIMIT 1', args: [userId] });
  return res.rows[0] ? fromRow(res.rows[0] as unknown as Row) : null;
}

/** A profile by its current username, or the new username if this was a former one. */
export async function findProfile(username: string): Promise<{ profile: SiteProfile } | { movedTo: string } | null> {
  if (!isTursoConfigured()) return null;
  await ensureSiteSchema();
  const db = getTurso();
  const res = await db.execute({ sql: 'SELECT * FROM site_profiles WHERE username = ? LIMIT 1', args: [username] });
  if (res.rows[0]) return { profile: fromRow(res.rows[0] as unknown as Row) };

  const old = await db.execute({
    sql: `SELECT p.username FROM site_username_history h JOIN site_profiles p ON p.user_id = h.user_id
          WHERE h.username = ? LIMIT 1`,
    args: [username]
  });
  if (old.rows[0]) return { movedTo: String((old.rows[0] as unknown as Row).username) };
  return null;
}

/** True when nobody else uses the name (a former name of someone else may be reused). */
export async function isUsernameFree(username: string, userId: string): Promise<boolean> {
  await ensureSiteSchema();
  const res = await getTurso().execute({
    sql: 'SELECT user_id FROM site_profiles WHERE username = ? LIMIT 1',
    args: [username]
  });
  const row = res.rows[0] as unknown as Row | undefined;
  return !row || String(row.user_id) === userId;
}

/**
 * Makes sure a signed-in member has a profile row (created with a username based on the
 * DIRACO account name), keeps the picture in step with the account, and returns it.
 */
export async function ensureProfile(user: UserProfile): Promise<SiteProfile | null> {
  if (!isTursoConfigured()) return null;
  const existing = await getProfileByUserId(user.id);
  const db = getTurso();

  if (existing) {
    const avatar = user.avatarUrl ?? null;
    if (existing.avatarUrl !== avatar) {
      await db.execute({ sql: 'UPDATE site_profiles SET avatar_url = ? WHERE user_id = ?', args: [avatar, user.id] });
      existing.avatarUrl = avatar;
    }
    return existing;
  }

  const base = suggestUsername(user.username || user.displayName || user.email);
  const now = new Date().toISOString();
  for (let i = 0; i < 25; i++) {
    const suffix = i === 0 ? '' : i < 20 ? `-${i + 1}` : `-${Math.random().toString(36).slice(2, 7)}`;
    const candidate = (base.slice(0, 30 - suffix.length) + suffix).replace(/-{2,}/g, '-');
    try {
      await db.execute({
        sql: `INSERT INTO site_profiles (user_id, username, display_name, avatar_url, created_at, updated_at)
              VALUES (?, ?, ?, ?, ?, ?)`,
        args: [user.id, candidate, user.displayName || candidate, user.avatarUrl ?? null, now, now]
      });
      // the name is now in use: a former owner's redirect for it ends here
      await db.execute({ sql: 'DELETE FROM site_username_history WHERE username = ?', args: [candidate] });
      return await getProfileByUserId(user.id);
    } catch (err) {
      // unique clash on user_id: another request created it first
      const raced = await getProfileByUserId(user.id);
      if (raced) return raced;
      if (!/unique/i.test(String((err as Error)?.message))) throw err;
    }
  }
  return null;
}

function cleanText(value: string, max: number): string {
  return value.replace(/\s+/g, ' ').trim().slice(0, max);
}

function cleanWebsite(value: string): { ok: true; url: string } | { ok: false } {
  const v = value.trim();
  if (!v) return { ok: true, url: '' };
  try {
    const url = new URL(/^https?:\/\//i.test(v) ? v : `https://${v}`);
    if (url.protocol !== 'https:' && url.protocol !== 'http:') return { ok: false };
    if (!url.hostname.includes('.')) return { ok: false };
    return { ok: true, url: url.toString().slice(0, 200) };
  } catch {
    return { ok: false };
  }
}

export async function updateProfile(userId: string, input: ProfileUpdate): Promise<SiteProfile> {
  const current = await getProfileByUserId(userId);
  if (!current) throw new ProfileError({ username: 'Your profile could not be found. Please sign in again.' });

  const errors: FieldErrors = {};
  const check = checkUsernameFormat(input.username);
  if (!check.ok) errors.username = check.error;

  const displayName = cleanText(input.displayName, 60);
  if (!displayName) errors.displayName = 'Please enter a name.';

  const bio = input.bio.trim().slice(0, 280);
  const location = cleanText(input.location, 60);
  const site = cleanWebsite(input.website);
  if (!site.ok) errors.website = 'Enter a web address like example.com.';

  if (check.ok && check.username !== current.username.toLowerCase() && !(await isUsernameFree(check.username, userId))) {
    errors.username = 'This username is already taken.';
  }
  if (Object.keys(errors).length > 0 || !check.ok || !site.ok) throw new ProfileError(errors);

  const db = getTurso();
  const now = new Date().toISOString();
  const changed = check.username !== current.username;
  const tx = await db.transaction('write');
  try {
    if (changed && check.username !== current.username.toLowerCase()) {
      // keep the old address as a redirect, and free the new one from any old redirect
      await tx.execute({
        sql: `INSERT INTO site_username_history (username, user_id, changed_at) VALUES (?, ?, ?)
              ON CONFLICT(username) DO UPDATE SET user_id = excluded.user_id, changed_at = excluded.changed_at`,
        args: [current.username, userId, now]
      });
      await tx.execute({ sql: 'DELETE FROM site_username_history WHERE username = ?', args: [check.username] });
    }
    await tx.execute({
      sql: `UPDATE site_profiles SET username = ?, display_name = ?, bio = ?, location = ?, website = ?,
              interests = ?, updated_at = ?, username_changed_at = CASE WHEN ? THEN ? ELSE username_changed_at END
            WHERE user_id = ?`,
      args: [
        check.username, displayName, bio || null, location || null, site.url || null,
        JSON.stringify(cleanInterests(input.interests)), now, changed ? 1 : 0, now, userId
      ]
    });
    await tx.commit();
  } catch (err) {
    await tx.rollback().catch(() => undefined);
    if (/unique/i.test(String((err as Error)?.message))) {
      throw new ProfileError({ username: 'This username is already taken.' });
    }
    throw err;
  } finally {
    tx.close();
  }

  return (await getProfileByUserId(userId)) as SiteProfile;
}

/** The signed-in user as the site shows them: account data plus the site profile. */
export function withSiteProfile(user: UserProfile, profile: SiteProfile | null): UserProfile {
  if (!profile) return user;
  return {
    ...user,
    username: profile.username,
    displayName: profile.displayName,
    bio: profile.bio ?? undefined,
    createdAtUtc: user.createdAtUtc || profile.createdAt
  };
}
