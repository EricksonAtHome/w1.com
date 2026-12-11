import type { ChatMessage } from './types';

/** Messages from one sender within a few minutes form one group (one avatar, joined bubbles). */
const GROUP_GAP_MS = 5 * 60_000;
/** A centred time line appears when the conversation picks up again after this pause. */
const BREAK_GAP_MS = 20 * 60_000;

export type BubblePos = 'single' | 'first' | 'middle' | 'last';

export interface ChatRow {
  message: ChatMessage;
  pos: BubblePos;
  /** time label to show above this message, if it starts a new part of the day */
  divider: string | null;
}

export function layoutMessages(messages: ChatMessage[], now = new Date()): ChatRow[] {
  return messages.map((m, i) => {
    const prev = messages[i - 1];
    const next = messages[i + 1];
    const t = Date.parse(m.createdAt);
    const brokeBefore = !prev || t - Date.parse(prev.createdAt) > BREAK_GAP_MS;
    const brokeAfter = !next || Date.parse(next.createdAt) - t > BREAK_GAP_MS;
    const joinsPrev = !!prev && !brokeBefore && prev.mine === m.mine && t - Date.parse(prev.createdAt) <= GROUP_GAP_MS;
    const joinsNext = !!next && !brokeAfter && next.mine === m.mine && Date.parse(next.createdAt) - t <= GROUP_GAP_MS;
    const pos: BubblePos = joinsPrev ? (joinsNext ? 'middle' : 'last') : joinsNext ? 'first' : 'single';
    return { message: m, pos, divider: brokeBefore ? dividerLabel(m.createdAt, now) : null };
  });
}

function sameDay(a: Date, b: Date): boolean {
  return a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate();
}

export function dividerLabel(iso: string, now = new Date()): string {
  const d = new Date(iso);
  const time = d.toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' });
  if (sameDay(d, now)) return `Today ${time}`;
  const yesterday = new Date(now);
  yesterday.setDate(now.getDate() - 1);
  if (sameDay(d, yesterday)) return `Yesterday ${time}`;
  if (now.getTime() - d.getTime() < 6 * 86_400_000) {
    return `${d.toLocaleDateString('en-GB', { weekday: 'short' })} ${time}`;
  }
  const sameYear = d.getFullYear() === now.getFullYear();
  return `${d.toLocaleDateString('en-GB', { day: 'numeric', month: 'short', ...(sameYear ? {} : { year: 'numeric' }) })} ${time}`;
}

/** Short age for the chat list: "now", "5m", "3h", "Mon", "3 Dec". */
export function shortAge(iso: string, now = new Date()): string {
  const d = new Date(iso);
  const diff = now.getTime() - d.getTime();
  if (diff < 60_000) return 'now';
  if (diff < 3_600_000) return `${Math.floor(diff / 60_000)}m`;
  if (diff < 86_400_000) return `${Math.floor(diff / 3_600_000)}h`;
  if (diff < 6 * 86_400_000) return d.toLocaleDateString('en-GB', { weekday: 'short' });
  return d.toLocaleDateString('en-GB', { day: 'numeric', month: 'short' });
}

/** Trim and limit a message; null when nothing is left to send. */
export function cleanMessage(raw: unknown, max = 2000): string | null {
  if (typeof raw !== 'string') return null;
  const body = raw.replace(/\r\n?/g, '\n').replace(/[\u0000-\u0008\u000b\u000c\u000e-\u001f]/g, '').replace(/\n{4,}/g, '\n\n\n').trim();
  if (!body) return null;
  return body.length > max ? null : body;
}
