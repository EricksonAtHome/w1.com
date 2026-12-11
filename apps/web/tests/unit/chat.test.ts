import { describe, expect, it } from 'vitest';
import { cleanMessage, layoutMessages, shortAge } from '$lib/chat/format';
import type { ChatMessage } from '$lib/chat/types';

const at = (min: number) => new Date(Date.UTC(2026, 11, 9, 10, min)).toISOString();
const msg = (id: string, mine: boolean, min: number): ChatMessage => ({ id, conversationId: 'c', mine, body: id, createdAt: at(min) });

describe('layoutMessages', () => {
  it('joins messages from the same sender sent close together', () => {
    const rows = layoutMessages([msg('a', true, 0), msg('b', true, 1), msg('c', true, 2), msg('d', false, 3)], new Date(at(5)));
    expect(rows.map((r) => r.pos)).toEqual(['first', 'middle', 'last', 'single']);
  });

  it('starts a new group and shows a time line after a long pause', () => {
    const rows = layoutMessages([msg('a', false, 0), msg('b', false, 40)], new Date(at(45)));
    expect(rows.map((r) => r.pos)).toEqual(['single', 'single']);
    expect(rows[0].divider).toMatch(/^Today/);
    expect(rows[1].divider).toMatch(/^Today/);
  });
});

describe('cleanMessage', () => {
  it('trims and rejects empty or too long text', () => {
    expect(cleanMessage('  hi  ')).toBe('hi');
    expect(cleanMessage('   ')).toBeNull();
    expect(cleanMessage(42)).toBeNull();
    expect(cleanMessage('x'.repeat(11), 10)).toBeNull();
    expect(cleanMessage('a\n\n\n\n\nb')).toBe('a\n\n\nb');
  });
});

describe('shortAge', () => {
  it('gives compact ages for the chat list', () => {
    const now = new Date(at(30));
    expect(shortAge(at(30), now)).toBe('now');
    expect(shortAge(at(25), now)).toBe('5m');
  });
});
