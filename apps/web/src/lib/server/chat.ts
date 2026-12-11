import { randomUUID } from 'node:crypto';
import { ensureSiteSchema, getTurso, isTursoConfigured } from './turso';
import { cleanMessage } from '$lib/chat/format';
import { MESSAGE_MAX, type ChatMessage, type ChatPerson, type ChatSummary } from '$lib/chat/types';

/**
 * Direct messages between members, stored in the site database. Every function takes the
 * signed-in user's id and only returns conversations that user is a member of.
 */

export class ChatError extends Error {
  constructor(
    public readonly status: number,
    message: string
  ) {
    super(message);
  }
}

/** At most this many messages per user per minute. */
const RATE_PER_MINUTE = 30;

type Row = Record<string, unknown>;
const str = (v: unknown) => (v === null || v === undefined ? null : String(v));

export function chatAvailable(): boolean {
  return isTursoConfigured();
}

async function db() {
  if (!isTursoConfigured()) throw new ChatError(503, 'Chat is not available right now.');
  await ensureSiteSchema();
  return getTurso();
}

function person(r: Row, prefix = ''): ChatPerson {
  return {
    username: String(r[`${prefix}username`]),
    displayName: String(r[`${prefix}display_name`]),
    avatarUrl: str(r[`${prefix}avatar_url`]),
    location: str(r[`${prefix}location`])
  };
}

export function pairKey(a: string, b: string): string {
  return [a, b].sort().join(':');
}

async function assertMember(conversationId: string, userId: string): Promise<void> {
  const client = await db();
  const res = await client.execute({
    sql: 'SELECT 1 FROM chat_members WHERE conversation_id = ? AND user_id = ? LIMIT 1',
    args: [conversationId, userId]
  });
  if (!res.rows[0]) throw new ChatError(404, 'Conversation not found.');
}

/** Opens the conversation with a member (by username), creating it the first time. */
export async function openConversation(userId: string, username: string): Promise<string> {
  const client = await db();
  const target = await client.execute({
    sql: 'SELECT user_id FROM site_profiles WHERE username = ? LIMIT 1',
    args: [username.trim().replace(/^@/, '')]
  });
  const otherId = target.rows[0] ? String((target.rows[0] as unknown as Row).user_id) : null;
  if (!otherId) throw new ChatError(404, 'This member does not exist.');
  if (otherId === userId) throw new ChatError(400, "You can't message yourself.");

  const key = pairKey(userId, otherId);
  const existing = await client.execute({ sql: 'SELECT id FROM chat_conversations WHERE pair_key = ? LIMIT 1', args: [key] });
  if (existing.rows[0]) return String((existing.rows[0] as unknown as Row).id);

  const id = randomUUID();
  const now = new Date().toISOString();
  try {
    await client.batch(
      [
        { sql: 'INSERT INTO chat_conversations (id, pair_key, created_at) VALUES (?, ?, ?)', args: [id, key, now] },
        { sql: 'INSERT INTO chat_members (conversation_id, user_id, last_read_at) VALUES (?, ?, ?)', args: [id, userId, now] },
        { sql: 'INSERT INTO chat_members (conversation_id, user_id, last_read_at) VALUES (?, ?, NULL)', args: [id, otherId] }
      ],
      'write'
    );
    return id;
  } catch (err) {
    // created by the other person at the same moment
    const again = await client.execute({ sql: 'SELECT id FROM chat_conversations WHERE pair_key = ? LIMIT 1', args: [key] });
    if (again.rows[0]) return String((again.rows[0] as unknown as Row).id);
    throw err;
  }
}

/** All conversations of the user, newest first, with the other member and the unread count. */
export async function listConversations(userId: string): Promise<ChatSummary[]> {
  const client = await db();
  const res = await client.execute({
    sql: `SELECT c.id, c.created_at, c.last_message_at, me.last_read_at,
                 p.username, p.display_name, p.avatar_url, p.location,
                 (SELECT body FROM chat_messages m WHERE m.conversation_id = c.id ORDER BY created_at DESC, id DESC LIMIT 1) AS last_body,
                 (SELECT sender_id FROM chat_messages m WHERE m.conversation_id = c.id ORDER BY created_at DESC, id DESC LIMIT 1) AS last_sender,
                 (SELECT COUNT(*) FROM chat_messages m WHERE m.conversation_id = c.id AND m.sender_id != ?
                    AND (me.last_read_at IS NULL OR m.created_at > me.last_read_at)) AS unread
          FROM chat_members me
          JOIN chat_conversations c ON c.id = me.conversation_id
          JOIN chat_members other ON other.conversation_id = c.id AND other.user_id != me.user_id
          JOIN site_profiles p ON p.user_id = other.user_id
          WHERE me.user_id = ?
          ORDER BY COALESCE(c.last_message_at, c.created_at) DESC
          LIMIT 100`,
    args: [userId, userId]
  });

  return res.rows.map((raw) => {
    const r = raw as unknown as Row;
    const lastAt = str(r.last_message_at);
    return {
      id: String(r.id),
      other: person(r),
      lastMessage:
        r.last_body !== null && r.last_body !== undefined && lastAt
          ? { body: String(r.last_body), mine: String(r.last_sender) === userId, createdAt: lastAt }
          : null,
      unread: Number(r.unread ?? 0),
      updatedAt: lastAt ?? String(r.created_at)
    };
  });
}

/** Number of conversations with unread messages (for the dot on the chat icon). */
export async function unreadConversations(userId: string): Promise<number> {
  if (!isTursoConfigured()) return 0;
  const client = await db();
  const res = await client.execute({
    sql: `SELECT COUNT(*) AS n FROM chat_members me
          WHERE me.user_id = ? AND EXISTS (
            SELECT 1 FROM chat_messages m WHERE m.conversation_id = me.conversation_id AND m.sender_id != me.user_id
              AND (me.last_read_at IS NULL OR m.created_at > me.last_read_at))`,
    args: [userId]
  });
  return Number((res.rows[0] as unknown as Row)?.n ?? 0);
}

export interface ConversationView {
  id: string;
  other: ChatPerson;
  /** when the other member last read the conversation ("Seen") */
  otherReadAt: string | null;
}

export async function getConversation(userId: string, conversationId: string): Promise<ConversationView> {
  await assertMember(conversationId, userId);
  const client = await db();
  const res = await client.execute({
    sql: `SELECT other.last_read_at, p.username, p.display_name, p.avatar_url, p.location
          FROM chat_members other JOIN site_profiles p ON p.user_id = other.user_id
          WHERE other.conversation_id = ? AND other.user_id != ? LIMIT 1`,
    args: [conversationId, userId]
  });
  const r = res.rows[0] as unknown as Row | undefined;
  if (!r) throw new ChatError(404, 'Conversation not found.');
  return { id: conversationId, other: person(r), otherReadAt: str(r.last_read_at) };
}

function toMessage(r: Row, userId: string): ChatMessage {
  return {
    id: String(r.id),
    conversationId: String(r.conversation_id),
    mine: String(r.sender_id) === userId,
    body: String(r.body),
    createdAt: String(r.created_at)
  };
}

/**
 * Messages in time order. With `after`, only newer ones (for polling);
 * with `before`, the page of older ones (for scrolling back).
 */
export async function getMessages(
  userId: string,
  conversationId: string,
  opts: { after?: string; before?: string; limit?: number } = {}
): Promise<ChatMessage[]> {
  await assertMember(conversationId, userId);
  const client = await db();
  const limit = Math.min(Math.max(opts.limit ?? 50, 1), 100);

  if (opts.after) {
    const res = await client.execute({
      sql: `SELECT * FROM chat_messages WHERE conversation_id = ? AND created_at > ?
            ORDER BY created_at ASC, id ASC LIMIT ?`,
      args: [conversationId, opts.after, limit]
    });
    return res.rows.map((r) => toMessage(r as unknown as Row, userId));
  }

  const res = await client.execute({
    sql: `SELECT * FROM chat_messages WHERE conversation_id = ? ${opts.before ? 'AND created_at < ?' : ''}
          ORDER BY created_at DESC, id DESC LIMIT ?`,
    args: opts.before ? [conversationId, opts.before, limit] : [conversationId, limit]
  });
  return res.rows.map((r) => toMessage(r as unknown as Row, userId)).reverse();
}

export async function sendMessage(userId: string, conversationId: string, raw: unknown): Promise<ChatMessage> {
  await assertMember(conversationId, userId);
  const body = cleanMessage(raw, MESSAGE_MAX);
  if (!body) throw new ChatError(400, `Write a message of up to ${MESSAGE_MAX} characters.`);

  const client = await db();
  const since = new Date(Date.now() - 60_000).toISOString();
  const recent = await client.execute({
    sql: 'SELECT COUNT(*) AS n FROM chat_messages WHERE sender_id = ? AND created_at > ?',
    args: [userId, since]
  });
  if (Number((recent.rows[0] as unknown as Row)?.n ?? 0) >= RATE_PER_MINUTE) {
    throw new ChatError(429, 'You are sending messages too fast. Please wait a moment.');
  }

  const id = randomUUID();
  const now = new Date().toISOString();
  await client.batch(
    [
      { sql: 'INSERT INTO chat_messages (id, conversation_id, sender_id, body, created_at) VALUES (?, ?, ?, ?, ?)', args: [id, conversationId, userId, body, now] },
      { sql: 'UPDATE chat_conversations SET last_message_at = ? WHERE id = ?', args: [now, conversationId] },
      { sql: 'UPDATE chat_members SET last_read_at = ? WHERE conversation_id = ? AND user_id = ?', args: [now, conversationId, userId] }
    ],
    'write'
  );
  return { id, conversationId, mine: true, body, createdAt: now };
}

export async function markRead(userId: string, conversationId: string): Promise<void> {
  await assertMember(conversationId, userId);
  const client = await db();
  await client.execute({
    sql: `UPDATE chat_members SET last_read_at = ?
          WHERE conversation_id = ? AND user_id = ? AND (last_read_at IS NULL OR last_read_at < ?)`,
    args: [new Date().toISOString(), conversationId, userId, new Date().toISOString()]
  });
}

/** Members to start a chat with, by name or username. */
export async function searchPeople(userId: string, query: string): Promise<ChatPerson[]> {
  const q = query.trim().replace(/^@/, '').toLowerCase();
  if (q.length < 1) return [];
  const client = await db();
  const like = `%${q.replace(/[%_\\]/g, (c) => `\\${c}`)}%`;
  const res = await client.execute({
    sql: `SELECT username, display_name, avatar_url, location FROM site_profiles
          WHERE user_id != ? AND (lower(username) LIKE ? ESCAPE '\\' OR lower(display_name) LIKE ? ESCAPE '\\')
          ORDER BY CASE WHEN lower(username) = ? THEN 0 WHEN lower(username) LIKE ? ESCAPE '\\' THEN 1 ELSE 2 END, display_name
          LIMIT 8`,
    args: [userId, like, like, q, `${q.replace(/[%_\\]/g, (c) => `\\${c}`)}%`]
  });
  return res.rows.map((r) => person(r as unknown as Row));
}
