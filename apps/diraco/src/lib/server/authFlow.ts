import { timingSafeEqual } from 'node:crypto';
import type { PryselUser } from '@prysel/sso';
import type { UserProfile, UserRole } from '@arabicdiraco/sdk';

/** How long a signed-in user is trusted before the central account is checked again. */
export const REVALIDATE_AFTER_MS = 5 * 60 * 1000;

/** Cookie (path /auth) that carries state and PKCE verifier through the sign-in round trip. */
export const FLOW_COOKIE = 'diraco_auth_flow';

/** Lifetime of the cookie that carries state and PKCE verifier through the sign-in round trip. */
export const FLOW_COOKIE_MAX_AGE = 15 * 60;

export interface AuthFlow {
  state: string;
  codeVerifier: string;
  redirectTo: string;
}

/**
 * Only same-site paths are allowed after sign-in or sign-out, so the flow cannot be used
 * as an open redirect: "/x" is fine, "//evil.com", "/\\evil.com" and full URLs are not.
 */
export function safeRedirectPath(value: string | null | undefined, fallback = '/'): string {
  if (!value || typeof value !== 'string') return fallback;
  if (!value.startsWith('/') || value.startsWith('//') || value.startsWith('/\\')) return fallback;
  if (/[\u0000-\u001f]/.test(value)) return fallback;
  if (value === '/login' || value.startsWith('/login?') || value.startsWith('/auth/')) return fallback;
  return value;
}

export function encodeFlow(flow: AuthFlow): string {
  return Buffer.from(JSON.stringify(flow), 'utf8').toString('base64url');
}

export function decodeFlow(value: string | undefined): AuthFlow | null {
  if (!value) return null;
  try {
    const parsed = JSON.parse(Buffer.from(value, 'base64url').toString('utf8')) as Partial<AuthFlow>;
    if (typeof parsed.state !== 'string' || typeof parsed.codeVerifier !== 'string') return null;
    return {
      state: parsed.state,
      codeVerifier: parsed.codeVerifier,
      redirectTo: safeRedirectPath(parsed.redirectTo)
    };
  } catch {
    return null;
  }
}

/** Constant-time comparison of the state sent to the auth site and the one that came back. */
export function statesMatch(expected: string, received: string | undefined): boolean {
  if (!expected || !received) return false;
  const a = Buffer.from(expected);
  const b = Buffer.from(received);
  return a.length === b.length && timingSafeEqual(a, b);
}

/** Longest a session may run on the last known profile while the auth platform cannot be reached. */
export const MAX_UNVERIFIED_MS = 24 * 60 * 60 * 1000;

export function isTooStale(validatedAtIso: string, now = Date.now()): boolean {
  const validatedAt = Date.parse(validatedAtIso);
  return Number.isNaN(validatedAt) || now - validatedAt >= MAX_UNVERIFIED_MS;
}

export function needsRevalidation(validatedAtIso: string, now = Date.now()): boolean {
  const validatedAt = Date.parse(validatedAtIso);
  return Number.isNaN(validatedAt) || now - validatedAt >= REVALIDATE_AFTER_MS;
}

const roles: Record<string, UserRole> = {
  admin: 'Admin',
  editor: 'Editor',
  user: 'User'
};

/**
 * The website's view of a user, built only from what the central auth platform returned.
 * The id is the central user id, used as the permanent key for all website data.
 */
export function toUserProfile(user: PryselUser): UserProfile {
  const username = user.username || user.nickname || user.email.split('@')[0] || user.id;
  return {
    id: user.id,
    email: user.email,
    username,
    displayName: user.name || username,
    role: roles[(user.role || 'user').toLowerCase()] ?? 'User',
    avatarUrl: user.picture || undefined,
    isEmailVerified: user.emailVerified === true,
    createdAtUtc: '',
    followerCount: 0,
    followingCount: 0,
    isCreator: false
  };
}

export type AuthErrorReason = 'unavailable' | 'expired' | 'failed' | 'blocked';

/** User-facing sign-in errors. They name no internal detail of the auth platform. */
export const authErrors: Record<AuthErrorReason, { status: number; title: string; message: string }> = {
  unavailable: {
    status: 503,
    title: 'Sign-in is unavailable',
    message: 'The DIRACO sign-in service is not reachable right now. Please try again in a few minutes.'
  },
  expired: {
    status: 400,
    title: 'Sign-in expired',
    message: 'This sign-in link has expired or is not valid. Please sign in again.'
  },
  failed: {
    status: 401,
    title: 'Sign-in not completed',
    message: 'Sign-in was not completed. Please try again.'
  },
  blocked: {
    status: 403,
    title: 'Account cannot sign in',
    message: 'This account cannot sign in. Please contact support if you think this is a mistake.'
  }
};

/** The same sign-in errors in Arabic. */
export const authErrorsAr: Record<AuthErrorReason, { title: string; message: string }> = {
  unavailable: {
    title: 'تسجيل الدخول غير متاح',
    message: 'خدمة تسجيل الدخول إلى درعكو غير متاحة حالياً. يرجى المحاولة مرة أخرى بعد بضع دقائق.'
  },
  expired: {
    title: 'انتهت صلاحية تسجيل الدخول',
    message: 'انتهت صلاحية رابط تسجيل الدخول هذا أو أنه غير صالح. يرجى تسجيل الدخول مرة أخرى.'
  },
  failed: {
    title: 'لم يكتمل تسجيل الدخول',
    message: 'لم يكتمل تسجيل الدخول. يرجى المحاولة مرة أخرى.'
  },
  blocked: {
    title: 'لا يمكن لهذا الحساب تسجيل الدخول',
    message: 'لا يمكن لهذا الحساب تسجيل الدخول. يرجى التواصل مع الدعم إذا كنت تعتقد أن هذا خطأ.'
  }
};

export function authErrorPath(reason: AuthErrorReason): string {
  return `/auth/error?reason=${reason}`;
}
