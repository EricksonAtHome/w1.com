import { describe, expect, it } from 'vitest';
import { checkUsernameFormat, normalizeUsername, suggestUsername } from '../../src/lib/profile/username';

describe('username rules', () => {
  it('normalizes case, spaces and a leading @', () => {
    expect(normalizeUsername('  @Layla_H ')).toBe('layla_h');
  });

  it('accepts valid names', () => {
    expect(checkUsernameFormat('layla-haddad')).toEqual({ ok: true, username: 'layla-haddad' });
    expect(checkUsernameFormat('omar_99')).toEqual({ ok: true, username: 'omar_99' });
  });

  it('rejects bad names', () => {
    expect(checkUsernameFormat('ab').ok).toBe(false);
    expect(checkUsernameFormat('a'.repeat(31)).ok).toBe(false);
    expect(checkUsernameFormat('-layla').ok).toBe(false);
    expect(checkUsernameFormat('layla haddad').ok).toBe(false);
    expect(checkUsernameFormat('لیلى').ok).toBe(false);
    expect(checkUsernameFormat('admin').ok).toBe(false);
    expect(checkUsernameFormat('Settings').ok).toBe(false);
  });

  it('suggests a valid name from any source', () => {
    for (const src of ['Layla Haddad', 'layla@example.com', 'José', '', null, 'admin', '!!', 'x'.repeat(80)]) {
      const s = suggestUsername(src);
      expect(checkUsernameFormat(s).ok, `${src} -> ${s}`).toBe(true);
    }
    expect(suggestUsername('Layla Haddad')).toBe('layla-haddad');
  });
});
