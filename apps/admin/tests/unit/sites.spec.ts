import { describe, expect, it } from 'vitest';
import { normalizeRole } from '../../app/composables/useAuth';
import { findSiteCollection, slugify } from '../../app/composables/useSiteCollections';

describe('normalizeRole', () => {
  it('maps the API role number to its name', () => {
    expect(normalizeRole(5)).toBe('Admin');
    expect(normalizeRole('6')).toBe('SuperAdmin');
    expect(normalizeRole('Editor')).toBe('Editor');
  });
});

describe('site collections', () => {
  it('makes URL slugs from titles', () => {
    expect(slugify('Strategic Investments — Overview!')).toBe('strategic-investments-overview');
    expect(slugify('Café Société')).toBe('cafe-societe');
  });

  it('knows the DIRACO collections and falls back for unknown ones', () => {
    expect(findSiteCollection('leadership').label).toBe('Leadership profiles');
    expect(findSiteCollection('custom').label).toBe('custom');
  });
});
