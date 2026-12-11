import { describe, it, expect } from 'vitest';
import {
  authErrors,
  decodeFlow,
  encodeFlow,
  isTooStale,
  needsRevalidation,
  REVALIDATE_AFTER_MS,
  safeRedirectPath,
  statesMatch,
  toUserProfile
} from '$lib/server/authFlow';

describe('safeRedirectPath', () => {
  it('keeps same-site paths', () => {
    expect(safeRedirectPath('/settings')).toBe('/settings');
    expect(safeRedirectPath('/audio/desert-morning?t=1')).toBe('/audio/desert-morning?t=1');
  });

  it('refuses addresses on other sites (open redirect)', () => {
    for (const value of ['https://evil.example/', '//evil.example', '/\\evil.example', 'javascript:alert(1)', 'evil', '/\nx']) {
      expect(safeRedirectPath(value)).toBe('/');
    }
  });

  it('does not return into the sign-in flow itself', () => {
    expect(safeRedirectPath('/login?redirectTo=/x')).toBe('/');
    expect(safeRedirectPath('/auth/callback')).toBe('/');
  });

  it('falls back when empty', () => {
    expect(safeRedirectPath(null)).toBe('/');
    expect(safeRedirectPath('', '/home')).toBe('/home');
  });
});

describe('sign-in flow cookie', () => {
  it('round-trips state, verifier and target', () => {
    const flow = { state: 's'.repeat(43), codeVerifier: 'v'.repeat(43), redirectTo: '/saved' };
    expect(decodeFlow(encodeFlow(flow))).toEqual(flow);
  });

  it('rejects missing or tampered cookies', () => {
    expect(decodeFlow(undefined)).toBeNull();
    expect(decodeFlow('not-json')).toBeNull();
    expect(decodeFlow(Buffer.from('{"state":1}').toString('base64url'))).toBeNull();
  });

  it('sanitizes a tampered target', () => {
    const value = Buffer.from(JSON.stringify({ state: 'a', codeVerifier: 'b', redirectTo: 'https://evil.example' })).toString('base64url');
    expect(decodeFlow(value)?.redirectTo).toBe('/');
  });
});

describe('statesMatch', () => {
  it('requires the exact state', () => {
    expect(statesMatch('abc', 'abc')).toBe(true);
    expect(statesMatch('abc', 'abd')).toBe(false);
    expect(statesMatch('abc', 'abcd')).toBe(false);
    expect(statesMatch('abc', undefined)).toBe(false);
    expect(statesMatch('', '')).toBe(false);
  });
});

describe('session re-checks', () => {
  const now = Date.parse('2026-12-07T12:00:00Z');

  it('re-checks the central account after five minutes', () => {
    expect(needsRevalidation(new Date(now - 60_000).toISOString(), now)).toBe(false);
    expect(needsRevalidation(new Date(now - REVALIDATE_AFTER_MS).toISOString(), now)).toBe(true);
    expect(needsRevalidation('garbage', now)).toBe(true);
  });

  it('ends a session that could not be verified for a day', () => {
    expect(isTooStale(new Date(now - 23 * 3600_000).toISOString(), now)).toBe(false);
    expect(isTooStale(new Date(now - 24 * 3600_000).toISOString(), now)).toBe(true);
  });
});

describe('toUserProfile', () => {
  it('uses the central user id and data', () => {
    const profile = toUserProfile({
      id: '32862d29-0347-4770-98e1-5ec61e03d170',
      email: 'amal@example.com',
      name: 'Amal Haddad',
      username: 'amal',
      picture: 'https://cdn.example/amal.png',
      role: 'editor',
      emailVerified: true
    });
    expect(profile).toMatchObject({
      id: '32862d29-0347-4770-98e1-5ec61e03d170',
      email: 'amal@example.com',
      username: 'amal',
      displayName: 'Amal Haddad',
      role: 'Editor',
      avatarUrl: 'https://cdn.example/amal.png',
      isEmailVerified: true
    });
  });

  it('fills gaps without inventing data', () => {
    const profile = toUserProfile({ id: 'u1', email: 'sam@example.com' });
    expect(profile.username).toBe('sam');
    expect(profile.displayName).toBe('sam');
    expect(profile.role).toBe('User');
    expect(profile.avatarUrl).toBeUndefined();
    expect(profile.isEmailVerified).toBe(false);
  });

  it('never grants a role the auth platform did not send', () => {
    expect(toUserProfile({ id: 'u', email: 'x@y.z', role: 'superadmin' }).role).toBe('User');
  });
});

describe('authErrors', () => {
  it('has a fixed message for each reason', () => {
    for (const info of Object.values(authErrors)) {
      expect(info.message.length).toBeGreaterThan(10);
    }
  });
});
