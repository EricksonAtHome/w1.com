import { createClient, type Client } from '@libsql/client';

let client: Client | null = null;
let schemaPromise: Promise<void> | null = null;

export function isTursoConfigured(): boolean {
  return Boolean(process.env.TURSO_DATABASE_URL && process.env.TURSO_AUTH_TOKEN);
}

export function getTurso(): Client {
  if (client) return client;

  const url = process.env.TURSO_DATABASE_URL;
  const authToken = process.env.TURSO_AUTH_TOKEN;
  if (!url || !authToken) {
    throw new Error('Turso is not configured. Set TURSO_DATABASE_URL and TURSO_AUTH_TOKEN.');
  }

  client = createClient({ url, authToken });
  return client;
}

export async function ensureSiteSchema(): Promise<void> {
  if (!isTursoConfigured()) return;
  if (!schemaPromise) {
    schemaPromise = applySchema().catch((err) => {
      schemaPromise = null;
      throw err;
    });
  }
  await schemaPromise;
}

async function applySchema(): Promise<void> {
  const db = getTurso();
  // Website data only. Identities, passwords and sign-in belong to the central auth platform;
  // user_id is always the central user id. Tables of the former local login (site_users,
  // site_sessions, site_preferences) are no longer used and are left as they are.
  const statements = [
    `CREATE TABLE IF NOT EXISTS auth_sessions (
      id TEXT PRIMARY KEY,
      user_id TEXT NOT NULL,
      token_hash TEXT NOT NULL UNIQUE,
      user_json TEXT NOT NULL,
      validated_at TEXT NOT NULL,
      expires_at TEXT NOT NULL,
      created_at TEXT NOT NULL,
      user_agent TEXT
    )`,
    `CREATE TABLE IF NOT EXISTS user_preferences (
      user_id TEXT PRIMARY KEY,
      autoplay_media INTEGER NOT NULL DEFAULT 1,
      personalized_recommendations INTEGER NOT NULL DEFAULT 1,
      updated_at TEXT
    )`,
    // Public profile on this website (/p/{username}). The username here is the site
    // address only; the DIRACO account keeps its own name.
    `CREATE TABLE IF NOT EXISTS site_profiles (
      user_id TEXT PRIMARY KEY,
      username TEXT NOT NULL UNIQUE COLLATE NOCASE,
      display_name TEXT NOT NULL,
      avatar_url TEXT,
      bio TEXT,
      location TEXT,
      website TEXT,
      interests TEXT NOT NULL DEFAULT '[]',
      created_at TEXT NOT NULL,
      updated_at TEXT NOT NULL,
      username_changed_at TEXT
    )`,
    // Former usernames, so old /p/ links keep working until someone else takes the name.
    `CREATE TABLE IF NOT EXISTS site_username_history (
      username TEXT PRIMARY KEY COLLATE NOCASE,
      user_id TEXT NOT NULL,
      changed_at TEXT NOT NULL
    )`,
    // Direct messages between members (one conversation per pair of users).
    `CREATE TABLE IF NOT EXISTS chat_conversations (
      id TEXT PRIMARY KEY,
      pair_key TEXT NOT NULL UNIQUE,
      created_at TEXT NOT NULL,
      last_message_at TEXT
    )`,
    `CREATE TABLE IF NOT EXISTS chat_members (
      conversation_id TEXT NOT NULL,
      user_id TEXT NOT NULL,
      last_read_at TEXT,
      PRIMARY KEY (conversation_id, user_id)
    )`,
    `CREATE TABLE IF NOT EXISTS chat_messages (
      id TEXT PRIMARY KEY,
      conversation_id TEXT NOT NULL,
      sender_id TEXT NOT NULL,
      body TEXT NOT NULL,
      created_at TEXT NOT NULL
    )`,
    `CREATE INDEX IF NOT EXISTS idx_chat_members_user ON chat_members(user_id)`,
    `CREATE INDEX IF NOT EXISTS idx_chat_messages_conv ON chat_messages(conversation_id, created_at)`,
    `CREATE INDEX IF NOT EXISTS idx_chat_messages_sender ON chat_messages(sender_id, created_at)`,
    `CREATE TABLE IF NOT EXISTS site_watchlist (
      user_id TEXT NOT NULL,
      kind TEXT NOT NULL CHECK (kind IN ('stock', 'crypto')),
      symbol TEXT NOT NULL,
      name TEXT NOT NULL,
      created_at TEXT NOT NULL,
      PRIMARY KEY (user_id, kind, symbol)
    )`,
    // Meetings and events. Each one is a Luma event (luma.com/{slug}); details are copied
    // from Luma so the pages work without asking Luma on every visit.
    `CREATE TABLE IF NOT EXISTS site_meetings (
      slug TEXT PRIMARY KEY COLLATE NOCASE,
      luma_event_id TEXT,
      url TEXT NOT NULL,
      name TEXT NOT NULL,
      description TEXT NOT NULL DEFAULT '',
      start_at TEXT NOT NULL,
      end_at TEXT,
      timezone TEXT,
      cover_url TEXT,
      online INTEGER NOT NULL DEFAULT 0,
      venue TEXT,
      city TEXT,
      country TEXT,
      organizer TEXT,
      price_label TEXT,
      latitude REAL,
      longitude REAL,
      source TEXT NOT NULL CHECK (source IN ('api', 'link')),
      hidden INTEGER NOT NULL DEFAULT 0,
      added_by TEXT,
      created_at TEXT NOT NULL,
      updated_at TEXT NOT NULL
    )`,
    `CREATE INDEX IF NOT EXISTS idx_site_meetings_start ON site_meetings(start_at)`,
    `CREATE INDEX IF NOT EXISTS idx_auth_sessions_user ON auth_sessions(user_id)`,
    `CREATE INDEX IF NOT EXISTS idx_auth_sessions_expires ON auth_sessions(expires_at)`
  ];

  for (const sql of statements) {
    await db.execute(sql);
  }

  // Columns added after a table was first created. SQLite has no ADD COLUMN IF NOT EXISTS,
  // so look at the table first.
  const added: [table: string, column: string, type: string][] = [
    ['site_meetings', 'latitude', 'REAL'],
    ['site_meetings', 'longitude', 'REAL']
  ];
  for (const [table, column, type] of added) {
    const cols = await db.execute(`PRAGMA table_info(${table})`);
    if (!cols.rows.some((r) => (r as unknown as { name: string }).name === column)) {
      await db.execute(`ALTER TABLE ${table} ADD COLUMN ${column} ${type}`);
    }
  }
}
