import { describe, expect, it } from 'vitest';
import { movedPath } from './redirects';

describe('movedPath', () => {
  it('sends old pages to their new place', () => {
    expect(movedPath('/insurance')).toBe('/investments');
    expect(movedPath('/insurance/')).toBe('/investments');
    expect(movedPath('/businesses')).toBe('/group');
    expect(movedPath('/corporate/group-structure')).toBe('/group');
    expect(movedPath('/businesses/insurance')).toBe('/investments');
    expect(movedPath('/businesses/holdings')).toBe('/activities/holdings');
  });

  it('leaves current pages alone', () => {
    expect(movedPath('/')).toBeNull();
    expect(movedPath('/investments')).toBeNull();
    expect(movedPath('/activities/holdings')).toBeNull();
    expect(movedPath('/businesses/a/b')).toBeNull();
  });
});
