import { describe, expect, it } from 'vitest';
import { allowFormTarget, mainSiteLinks } from './mainSite';

describe('main website links in the header', () => {
  it('builds search, log in and register on the main website', () => {
    expect(mainSiteLinks('https://diraco.com/')).toEqual({
      origin: 'https://diraco.com',
      search: 'https://diraco.com/search',
      login: 'https://diraco.com/login',
      register: 'https://diraco.com/register'
    });
    expect(mainSiteLinks('http://localhost:3000')?.search).toBe('http://localhost:3000/search');
  });

  it('leaves them out without a safe address', () => {
    expect(mainSiteLinks(null)).toBeNull();
    expect(mainSiteLinks('')).toBeNull();
    expect(mainSiteLinks('javascript:alert(1)')).toBeNull();
    expect(mainSiteLinks('diraco.com')).toBeNull();
    expect(mainSiteLinks('https://user:pw@diraco.com')).toBeNull();
  });

  it('lets the search form reach the main website and nothing else', () => {
    const csp = "default-src 'self'; form-action 'self'; object-src 'none'";
    expect(allowFormTarget(csp, 'https://diraco.com')).toBe("default-src 'self'; form-action 'self' https://diraco.com; object-src 'none'");
    expect(allowFormTarget(csp, 'http://localhost:3000')).toContain("form-action 'self' http://localhost:3000;");
    expect(allowFormTarget(csp, "https://x.com; script-src *")).toBe(csp);
    expect(allowFormTarget("form-action 'none'", 'https://diraco.com')).toBe("form-action 'none'");
    expect(allowFormTarget("default-src 'self'", 'https://diraco.com')).toBe("default-src 'self'");
  });
});
