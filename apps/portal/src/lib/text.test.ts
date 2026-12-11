import { describe, expect, it } from 'vitest';
import { parseText, safeHref } from './text';

describe('safeHref', () => {
  it.each(['/about', '#top', 'https://diraco.com', 'mailto:a@b.com', 'tel:+971'])('keeps %s', (v) => expect(safeHref(v)).toBe(v));
  it.each(['javascript:alert(1)', 'data:text/html,x', '//evil.com', 'about', ' vbscript:x', ''])('drops %s', (v) =>
    expect(safeHref(v)).toBeUndefined()
  );
});

describe('parseText', () => {
  it('splits paragraphs and lists', () => {
    expect(parseText('One\n\nWhat we do\n- a\n- b')).toEqual([
      { kind: 'p', text: 'One' },
      { kind: 'h', text: 'What we do' },
      { kind: 'ul', items: ['a', 'b'] }
    ]);
  });
  it('keeps markup as text', () => {
    expect(parseText('<script>x</script>')).toEqual([{ kind: 'p', text: '<script>x</script>' }]);
  });
});
