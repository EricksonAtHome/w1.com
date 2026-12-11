/**
 * The event registry (DIRACO 3.0 §16): event types with versioned JSON Schemas, the event log with one delivery per
 * consumer, retries, the dead-letter list and replay. Modules publish events inside their own database transactions;
 * the server decides who may read payloads (personal and financial ones need manage) and who may replay. A delivered
 * event means a consumer handled it, never that money moved.
 */

import type { CmsApproval } from "./cms.js";

type Requester = <T>(path: string, init?: RequestInit) => Promise<T>;

const enc = encodeURIComponent;
const json = (method: string, body?: unknown): RequestInit => ({ method, body: JSON.stringify(body ?? {}) });

function query(params: Record<string, string | number | null | undefined>): string {
  const parts = Object.entries(params)
    .filter(([, v]) => v !== undefined && v !== null && v !== "")
    .map(([k, v]) => `${enc(k)}=${enc(String(v))}`);
  return parts.length ? `?${parts.join("&")}` : "";
}

export type PlatformEventStatus = "pending" | "delivered" | "dead_letter" | "no_consumers";
export type PlatformDeliveryStatus = "pending" | "succeeded" | "dead_letter";
export type PlatformEventClassification = "public" | "internal" | "personal" | "financial";

export interface PlatformEventAccess {
  canRead: boolean;
  /** May read personal and financial payloads. */
  canReadSensitive: boolean;
  canReplay: boolean;
  /** May ask for a replay through an approval request. */
  canRequestReplay: boolean;
}

export interface PlatformEventType {
  type: string;
  version: number;
  title: string;
  description: string;
  source: string;
  classification: PlatformEventClassification | string;
  classificationLabel: string;
  deprecated: boolean;
  isPublic: boolean;
  /** JSON Schema (draft-07) of the payload. */
  schema: Record<string, unknown>;
  consumers: string[];
  count: number;
  lastOccurredAtUtc?: string | null;
}

export interface PlatformEventCatalogue {
  types: PlatformEventType[];
  classifications: { key: string; label: string }[];
  /** Types found in the log that this build's catalogue doesn't describe. */
  unknown: { type: string; version: number; count: number; lastOccurredAtUtc?: string | null }[];
}

export interface PlatformEventConsumer {
  name: string;
  description: string;
  maxAttempts: number;
  installed: boolean;
  /** type@version it receives. */
  types: string[];
  succeeded: number;
  pending: number;
  deadLetters: number;
}

export interface PlatformEventStats {
  total: number;
  events: Record<PlatformEventStatus, number>;
  deliveries: Record<PlatformDeliveryStatus, number>;
  publishedLast24h: number;
  failingLast24h: number;
  oldestPendingSeconds?: number | null;
  lastEventAtUtc?: string | null;
}

export interface PlatformEventFilter {
  type?: string;
  status?: PlatformEventStatus | string;
  source?: string;
  consumer?: string;
  correlation?: string;
  eventId?: string;
  from?: string;
  to?: string;
  page?: number;
  pageSize?: number;
}

export interface PlatformEventSummary {
  id: string;
  eventId: string;
  type: string;
  version: number;
  source: string;
  classification: string;
  status: PlatformEventStatus | string;
  occurredAtUtc: string;
  correlationId?: string | null;
  deliveryCount: number;
  succeededCount: number;
  deadLetterCount: number;
  error?: string | null;
}

export interface PlatformEventList { items: PlatformEventSummary[]; total: number; page: number; pageSize: number }

export interface PlatformEventDelivery {
  id: string;
  consumer: string;
  status: PlatformDeliveryStatus | string;
  attempts: number;
  maxAttempts: number;
  lastError?: string | null;
  lastAttemptAtUtc?: string | null;
  nextAttemptAtUtc?: string | null;
  succeededAtUtc?: string | null;
  deadLetteredAtUtc?: string | null;
  replayCount: number;
  lastDurationMs?: number | null;
}

export interface PlatformEventDetail {
  id: string;
  eventId: string;
  type: string;
  version: number;
  source: string;
  classification: string;
  title?: string | null;
  status: PlatformEventStatus | string;
  occurredAtUtc: string;
  correlationId?: string | null;
  actorUserId?: string | null;
  actorEmail?: string | null;
  idempotencyKey?: string | null;
  /** Left out (null) when the payload is personal or financial and the reader may not manage events. */
  data?: Record<string, unknown> | null;
  dataHidden: boolean;
  error?: string | null;
  attempts: number;
  processedAtUtc?: string | null;
  deadLetteredAtUtc?: string | null;
  nextRetryAtUtc?: string | null;
  deliveries: PlatformEventDelivery[];
}

export interface PlatformDeadLetter {
  deliveryId: string;
  consumer: string;
  attempts: number;
  maxAttempts: number;
  lastError?: string | null;
  lastAttemptAtUtc?: string | null;
  deadLetteredAtUtc?: string | null;
  replayCount: number;
  eventId: string;
  type: string;
  version: number;
  occurredAtUtc: string;
}

export class PlatformEventsApi {
  constructor(private readonly request: Requester) {}

  access() { return this.request<PlatformEventAccess>("/api/v1/platform/events/access"); }
  catalogue() { return this.request<PlatformEventCatalogue>("/api/v1/platform/events/catalogue"); }
  consumers() { return this.request<PlatformEventConsumer[]>("/api/v1/platform/events/consumers"); }
  stats() { return this.request<PlatformEventStats>("/api/v1/platform/events/stats"); }
  list(filter: PlatformEventFilter = {}) { return this.request<PlatformEventList>(`/api/v1/platform/events${query({ ...filter })}`); }
  get(eventId: string) { return this.request<PlatformEventDetail>(`/api/v1/platform/events/${enc(eventId)}`); }
  deadLetters(filter: { consumer?: string; type?: string } = {}) {
    return this.request<PlatformDeadLetter[]>(`/api/v1/platform/events/dead-letters${query({ ...filter })}`);
  }
  /** Sends a dead-lettered delivery back to its consumer. The reason (10–500 characters) goes into the audit trail. */
  replay(deliveryId: string, reason: string) {
    return this.request<PlatformEventDetail>(`/api/v1/platform/events/deliveries/${enc(deliveryId)}/replay`, json("POST", { reason }));
  }
  /** For someone who may only replay with approval: asks for an events.replay approval request. */
  requestReplay(deliveryId: string, reason: string) {
    return this.request<CmsApproval>("/api/v1/cms/approvals", json("POST", { operation: "events.replay", input: { delivery: deliveryId, reason }, reason }));
  }
}
