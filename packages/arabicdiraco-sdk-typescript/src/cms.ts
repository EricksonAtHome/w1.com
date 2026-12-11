/**
 * Website operating system API: collections designed in the admin, their records, roles and modules.
 * Every check (validation, permissions, locks) happens on the server; these are typed calls only.
 */

export type CmsFieldType =
  | "text" | "textarea" | "email" | "url" | "slug" | "color" | "number" | "boolean" | "date" | "datetime"
  | "select" | "relationship" | "image" | "json" | "group" | "array";

export interface CmsFieldOption { value: string; label: string }

export interface CmsFieldCondition { field: string; equalsValue?: unknown; notEmpty?: boolean | null }

export interface CmsField {
  name: string;
  label?: string | null;
  type: CmsFieldType | string;
  description?: string | null;
  placeholder?: string | null;
  width?: "full" | "half" | "third" | string | null;
  required?: boolean;
  unique?: boolean;
  readOnly?: boolean;
  private?: boolean;
  searchable?: boolean | null;
  defaultValue?: unknown;
  min?: number | null;
  max?: number | null;
  integer?: boolean | null;
  minLength?: number | null;
  maxLength?: number | null;
  pattern?: string | null;
  patternMessage?: string | null;
  options?: CmsFieldOption[] | null;
  hasMany?: boolean;
  relationTo?: string | null;
  from?: string | null;
  fields?: CmsField[] | null;
  minRows?: number | null;
  maxRows?: number | null;
  condition?: CmsFieldCondition | null;
}

export interface CmsCollectionSettings {
  titleField?: string | null;
  drafts?: boolean;
  publicRead?: boolean;
  listColumns?: string[] | null;
  defaultSort?: string | null;
  maxVersions?: number;
}

export type CmsAction = "read" | "create" | "update" | "delete" | "publish" | "manage";

export interface CmsCollectionSummary {
  id: string;
  slug: string;
  name: string;
  pluralName: string;
  description?: string | null;
  icon?: string | null;
  group?: string | null;
  schemaVersion: number;
  isSystem: boolean;
  recordCount: number;
  statusCounts: Record<string, number>;
  allowedActions: string[];
  createdAtUtc: string;
  updatedAtUtc?: string | null;
}

export interface CmsCollection {
  id: string;
  slug: string;
  name: string;
  pluralName: string;
  description?: string | null;
  icon?: string | null;
  group?: string | null;
  fields: CmsField[];
  settings: CmsCollectionSettings;
  schemaVersion: number;
  isSystem: boolean;
  recordCount: number;
  allowedActions: string[];
  canEditSchema: boolean;
  canDeleteCollection: boolean;
  createdAtUtc: string;
  updatedAtUtc?: string | null;
}

export interface CmsCollectionInput {
  slug?: string;
  name: string;
  pluralName?: string;
  description?: string | null;
  icon?: string | null;
  group?: string | null;
  fields: CmsField[];
  settings?: CmsCollectionSettings;
  /** old field name → new field name; stored values move along */
  renames?: Record<string, string>;
  note?: string;
  expectedSchemaVersion?: number;
}

export interface CmsSchemaChanges {
  added: string[];
  removed: string[];
  renamed: { from: string; to: string }[];
  typeChanged: { field: string; from: string; to: string }[];
  nowRequired: string[];
  recordsUpdated: number;
}

export interface CmsCollectionVersion {
  version: number;
  note?: string | null;
  authorEmail?: string | null;
  createdAtUtc: string;
  changes?: unknown;
  fields?: CmsField[] | null;
}

export type CmsRecordStatus = "draft" | "published" | "changed" | "archived";

export interface CmsRecordAccess {
  canUpdate: boolean;
  canDelete: boolean;
  canPublish: boolean;
  canCreate: boolean;
  readOnlyFields: string[];
  hiddenFields: string[];
  /** Actions allowed only through an approval request (delete, publish). */
  needsApproval?: string[] | null;
}

export interface CmsLock { userId: string; userEmail?: string | null; expiresAtUtc: string; isMine: boolean }

export interface CmsRelation { id: string; collection: string; title: string; slug?: string | null; status: string }

export type CmsData = Record<string, unknown>;

export interface CmsRecord {
  id: string;
  collection: string;
  title: string;
  slug?: string | null;
  status: CmsRecordStatus;
  revision: number;
  data: CmsData;
  publishedData?: CmsData | null;
  ownerId?: string | null;
  createdById?: string | null;
  updatedById?: string | null;
  createdAtUtc: string;
  updatedAtUtc?: string | null;
  publishedAtUtc?: string | null;
  scheduledPublishAtUtc?: string | null;
  expiresAtUtc?: string | null;
  archivedAtUtc?: string | null;
  sortOrder: number;
  isExpired: boolean;
  access?: CmsRecordAccess | null;
  lock?: CmsLock | null;
  relations?: Record<string, CmsRelation> | null;
}

export interface CmsRecordList {
  items: CmsRecord[];
  total: number;
  page: number;
  pageSize: number;
  relations: Record<string, CmsRelation>;
}

/** A condition ({ field, op, value }) or a group ({ and: [...] } / { or: [...] }). */
export interface CmsFilter {
  field?: string;
  op?: "equals" | "not_equals" | "in" | "not_in" | "contains" | "gt" | "gte" | "lt" | "lte" | "exists";
  value?: unknown;
  and?: CmsFilter[];
  or?: CmsFilter[];
}

export interface CmsRecordQuery {
  q?: string;
  filter?: CmsFilter | null;
  /** field name, "-" in front for descending */
  sort?: string;
  /** all (without archived), draft, published, changed, archived, scheduled, expired */
  status?: string;
  page?: number;
  pageSize?: number;
}

export interface CmsRecordInput {
  data?: CmsData;
  publish?: boolean;
  baseRevision?: number;
  note?: string;
  scheduledPublishAt?: string;
  expiresAt?: string;
  ownerId?: string;
  sortOrder?: number;
}

export interface CmsRecordMetaInput {
  scheduledPublishAt?: string | null;
  clearSchedule?: boolean;
  expiresAt?: string | null;
  clearExpiry?: boolean;
  ownerId?: string | null;
  sortOrder?: number | null;
}

export type CmsBulkAction = "publish" | "unpublish" | "archive" | "unarchive" | "delete" | "set";

export interface CmsBulkResult {
  succeeded: number;
  failed: number;
  results: { id: string; ok: boolean; error?: string | null }[];
}

export interface CmsVersion {
  number: number;
  kind: string;
  note?: string | null;
  authorId?: string | null;
  authorEmail?: string | null;
  createdAtUtc: string;
  data?: CmsData | null;
}

export interface CmsDiffEntry { path: string; change: "added" | "removed" | "changed"; before?: unknown; after?: unknown }

export interface CmsCompare { from: string; to: string; changes: CmsDiffEntry[] }

export interface CmsActivity { action: string; userEmail?: string | null; timestampUtc: string; details?: unknown }

export interface CmsPermissionRule {
  resource: string;
  actions: string[];
  scope?: "all" | "own";
  conditions?: CmsFilter[] | null;
  denyRead?: string[] | null;
  denyUpdate?: string[] | null;
  environments?: string[] | null;
  /** Actions (delete, publish) this rule allows only through an approved request. */
  requireApproval?: string[] | null;
}

export interface CmsPermissionDocument { all?: boolean; rules: CmsPermissionRule[] }

export interface CmsRole {
  id: string;
  key: string;
  name: string;
  description?: string | null;
  permissions: CmsPermissionDocument;
  isSystem: boolean;
  editable: boolean;
  assignedUsers: number;
}

export interface CmsRoleInput { key?: string; name: string; description?: string | null; permissions: CmsPermissionDocument }

export interface CmsRoleAssignment { role: string; expiresAtUtc?: string | null; reason?: string | null; approvalId?: string | null }

export interface CmsUserAccess {
  userId: string;
  email: string;
  displayName: string;
  accountRole: string;
  /** Roles in effect now. */
  roles: string[];
  explicit: boolean;
  defaultRole?: string | null;
  /** Explicit roles that haven't ended, with their end date if temporary. */
  assignments?: CmsRoleAssignment[] | null;
}

// ---------------------------------------------------------------- Approvals, delegations, audit

export type CmsApprovalStatus = "pending" | "approved" | "rejected" | "cancelled" | "expired" | "executed" | "failed";
export type CmsApprovalKind = "policy" | "access" | "proposal";

export interface CmsApproval {
  id: string;
  operation: string;
  kind: CmsApprovalKind;
  resource: string;
  action: string;
  title: string;
  summary?: string | null;
  reason?: string | null;
  before?: unknown;
  after?: unknown;
  input: Record<string, unknown>;
  requestedById: string;
  requestedByEmail?: string | null;
  requestedByActorType: string;
  requestedByActorId?: string | null;
  status: CmsApprovalStatus;
  decidedById?: string | null;
  decidedByEmail?: string | null;
  decidedAtUtc?: string | null;
  decisionNote?: string | null;
  executedAtUtc?: string | null;
  result?: unknown;
  error?: string | null;
  createdAtUtc: string;
  expiresAtUtc: string;
  canDecide: boolean;
  canCancel: boolean;
  isMine: boolean;
  /** Impact class when the request was made. */
  impact: CmsImpact;
  /** Different people who must approve before it runs (dual authorization when 2 or more). */
  requiredApprovals: number;
  approvalCount: number;
  votes: CmsApprovalVote[];
  /** The signed-in user already decided on it. */
  hasMyVote: boolean;
}

export interface CmsApprovalVote { userId: string; userEmail?: string | null; decision: "approve" | "reject"; note?: string | null; createdAtUtc: string }

export interface CmsApprovalCount { inbox: number; mine: number }

/** Execution governance (DIRACO 3.0 §20). */
export type CmsImpact = "low" | "medium" | "high" | "critical";

export interface CmsGovernanceRule {
  impact: CmsImpact;
  requiredApprovers: number;
  /** Fewest approvers the policy may ask for. */
  floor: number;
  max: number;
  description: string;
  updatedAtUtc?: string | null;
}

export interface CmsGovernanceOperation { key: string; label: string; kind: CmsApprovalKind; impact: CmsImpact; requiredApprovers: number }

export interface CmsGovernancePolicy {
  rules: CmsGovernanceRule[];
  operations: CmsGovernanceOperation[];
  actions: { action: string; impact: CmsImpact }[];
  canManage: boolean;
}

export interface CmsGovernanceUpdate { impact: CmsImpact; requiredApprovers: number; reason?: string | null }

/** applied = false: fewer approvers became a critical approval request. */
export interface CmsGovernanceUpdateResult { applied: boolean; policy: CmsGovernancePolicy; approval?: CmsApproval | null }

export interface CmsApprovalInput { operation: string; input: Record<string, unknown>; reason?: string | null }

export interface CmsDelegation {
  id: string;
  userId: string;
  userEmail?: string | null;
  grantedById: string;
  grantedByEmail?: string | null;
  rules: CmsPermissionRule[];
  reason: string;
  startsAtUtc: string;
  expiresAtUtc: string;
  revokedAtUtc?: string | null;
  status: "active" | "scheduled" | "expired" | "revoked";
  canRevoke: boolean;
  /** False when the delegator no longer holds what was lent; the engine then counts nothing of it. */
  backedByDelegator: boolean;
}

export interface CmsDelegationInput { userId: string; rules: CmsPermissionRule[]; startsAt?: string | null; expiresAt: string; reason: string }

export interface CmsAuditQuery {
  q?: string;
  actorType?: string;
  userId?: string;
  /** Matches actions starting with this, e.g. "cms.record". */
  action?: string;
  entity?: string;
  entityId?: string;
  outcome?: string;
  approvalId?: string;
  from?: string;
  to?: string;
  page?: number;
  pageSize?: number;
}

export interface CmsAuditItem {
  id: string;
  timestampUtc: string;
  actorType: string;
  actorId?: string | null;
  userId?: string | null;
  userEmail?: string | null;
  onBehalfOfUserId?: string | null;
  action: string;
  entityName: string;
  entityId?: string | null;
  outcome: "success" | "denied" | "failed" | string;
  approvalId?: string | null;
  ipAddress?: string | null;
  sequence?: number | null;
  hasChanges: boolean;
}

export interface CmsAuditChainStatus {
  keyed: boolean;
  keyId: string;
  sealedCount: number;
  unsealedCount: number;
  headSequence?: number | null;
  headHash?: string | null;
  lastSealedAtUtc?: string | null;
  /** The database itself refuses changes to audit records (PostgreSQL triggers). */
  databaseGuard: boolean;
}

export interface CmsAuditChainCheck {
  intact: boolean;
  checked: number;
  sealedWithOtherKey: number;
  lastSequence: number;
  lastHash: string;
  brokenAtSequence?: number | null;
  brokenAuditLogId?: string | null;
  problem?: string | null;
}

export interface CmsAuditChainReport { status: CmsAuditChainStatus; check: CmsAuditChainCheck; verifiedAtUtc: string }

export interface CmsAuditPage { items: CmsAuditItem[]; total: number; page: number; pageSize: number; chain: CmsAuditChainStatus }

export interface CmsAuditDetail {
  item: CmsAuditItem;
  details?: unknown;
  before?: unknown;
  after?: unknown;
  changes: CmsDiffEntry[];
  userAgent?: string | null;
  hash?: string | null;
  previousHash?: string | null;
  approval?: { id: string; title: string; status: string; requestedByEmail?: string | null; decidedByEmail?: string | null; decidedAtUtc?: string | null } | null;
}

export interface CmsNavItem { label: string; path: string; icon: string; group: string; module: string; keywords?: string | null }

export interface CmsResource { key: string; label: string; group: string; module: string; actions: string[]; allowedActions: string[] }

export interface CmsRegistryCollection { slug: string; name: string; pluralName: string; icon?: string | null; group?: string | null; allowedActions: string[] }

export interface CmsRegistry {
  coreVersion: string;
  environment: string;
  roles: string[];
  navigation: CmsNavItem[];
  resources: CmsResource[];
  collections: CmsRegistryCollection[];
  enabledModules: string[];
}

export interface CmsModule {
  key: string;
  name: string;
  description: string;
  version: string;
  requiresCore: string;
  dependencies: Record<string, string>;
  canDisable: boolean;
  enabled: boolean;
  compatible: boolean;
  problems: string[];
  configFields: CmsField[];
  config: CmsData;
  resources: { key: string; label: string; group: string; actions: string[] }[];
}

export interface CmsSearchHit { collection: string; collectionName: string; id: string; title: string; status: CmsRecordStatus; changedAtUtc: string }

export interface CmsMigration { id: string; description: string; appliedAtUtc: string; mode: string }

export interface CmsPublicRecord { id: string; slug?: string | null; title: string; data: CmsData; publishedAtUtc?: string | null; updatedAtUtc?: string | null }

export interface CmsPublicList { items: CmsPublicRecord[]; total: number; page: number; pageSize: number; relations: Record<string, CmsRelation> }

type Requester = <T>(path: string, init?: RequestInit) => Promise<T>;
type Downloader = (path: string) => Promise<{ blob: Blob; fileName: string | null }>;

function auditQuery(q: CmsAuditQuery, extra: Record<string, string> = {}): string {
  const qs = new URLSearchParams();
  for (const [k, v] of Object.entries(q)) if (v !== undefined && v !== null && v !== "") qs.set(k, String(v));
  for (const [k, v] of Object.entries(extra)) qs.set(k, v);
  const s = qs.toString();
  return s ? `?${s}` : "";
}

const enc = encodeURIComponent;

function query(params: CmsRecordQuery): string {
  const qs = new URLSearchParams();
  if (params.q) qs.set("q", params.q);
  if (params.filter) qs.set("filter", JSON.stringify(params.filter));
  if (params.sort) qs.set("sort", params.sort);
  if (params.status) qs.set("status", params.status);
  if (params.page) qs.set("page", String(params.page));
  if (params.pageSize) qs.set("pageSize", String(params.pageSize));
  const s = qs.toString();
  return s ? `?${s}` : "";
}

const json = (method: string, body?: unknown): RequestInit => ({ method, body: JSON.stringify(body ?? {}) });

/** Calls of the website operating system, available as <c>client.cms</c>. */
export class CmsApi {
  constructor(private readonly request: Requester, private readonly download?: Downloader) {}

  // Platform
  registry() { return this.request<CmsRegistry>("/api/v1/cms/registry"); }
  modules() { return this.request<CmsModule[]>("/api/v1/cms/modules"); }
  updateModule(key: string, body: { enabled?: boolean; config?: CmsData }) {
    return this.request<CmsModule>(`/api/v1/cms/modules/${enc(key)}`, json("PATCH", body));
  }
  migrations() { return this.request<CmsMigration[]>("/api/v1/cms/migrations"); }
  /** Records of every collection the user may read whose searchable fields match. */
  search(q: string, perCollection = 3) {
    return this.request<CmsSearchHit[]>(`/api/v1/cms/search?q=${enc(q)}&perCollection=${perCollection}`);
  }

  // Roles
  roles() { return this.request<CmsRole[]>("/api/v1/cms/roles"); }
  createRole(body: CmsRoleInput) { return this.request<CmsRole>("/api/v1/cms/roles", json("POST", body)); }
  updateRole(id: string, body: CmsRoleInput) { return this.request<CmsRole>(`/api/v1/cms/roles/${enc(id)}`, json("PUT", body)); }
  deleteRole(id: string) { return this.request<void>(`/api/v1/cms/roles/${enc(id)}`, { method: "DELETE" }); }
  accessUsers(q?: string) { return this.request<CmsUserAccess[]>(`/api/v1/cms/access/users${q ? `?q=${enc(q)}` : ""}`); }
  /** expiresAt: an end time per role key for temporary roles; roles not listed are permanent. */
  setUserRoles(userId: string, roles: string[], options: { expiresAt?: Record<string, string | null>; reason?: string | null } = {}) {
    return this.request<CmsUserAccess>(`/api/v1/cms/access/users/${enc(userId)}`, json("PUT", { roles, ...options }));
  }
  /** Whether the signed-in user may do an action, and whether it needs approval (the API checks again on every call). */
  checkAccess(resource: string, action: string) {
    return this.request<{ resource: string; action: string; allowed: boolean; requiresApproval: boolean }>(
      `/api/v1/cms/access/check?resource=${enc(resource)}&action=${enc(action)}`);
  }

  // Approvals
  /** scope: inbox (waiting for me), mine (asked by me) or all */
  approvals(scope: "inbox" | "mine" | "all" = "inbox", status?: string) {
    return this.request<CmsApproval[]>(`/api/v1/cms/approvals?scope=${scope}${status ? `&status=${enc(status)}` : ""}`);
  }
  approvalCount() { return this.request<CmsApprovalCount>("/api/v1/cms/approvals/count"); }
  approvalOperations() { return this.request<string[]>("/api/v1/cms/approvals/operations"); }
  approval(id: string) { return this.request<CmsApproval>(`/api/v1/cms/approvals/${enc(id)}`); }
  requestApproval(body: CmsApprovalInput) { return this.request<CmsApproval>("/api/v1/cms/approvals", json("POST", body)); }
  approve(id: string, note?: string) { return this.request<CmsApproval>(`/api/v1/cms/approvals/${enc(id)}/approve`, json("POST", { note })); }
  reject(id: string, note?: string) { return this.request<CmsApproval>(`/api/v1/cms/approvals/${enc(id)}/reject`, json("POST", { note })); }
  cancelApproval(id: string) { return this.request<CmsApproval>(`/api/v1/cms/approvals/${enc(id)}/cancel`, json("POST")); }

  // Execution governance
  governance() { return this.request<CmsGovernancePolicy>("/api/v1/cms/governance"); }
  updateGovernance(body: CmsGovernanceUpdate) { return this.request<CmsGovernanceUpdateResult>("/api/v1/cms/governance", json("PUT", body)); }

  // Delegations
  delegations(scope: "mine" | "all" = "mine") { return this.request<CmsDelegation[]>(`/api/v1/cms/delegations?scope=${scope}`); }
  delegate(body: CmsDelegationInput) { return this.request<CmsDelegation>("/api/v1/cms/delegations", json("POST", body)); }
  revokeDelegation(id: string) { return this.request<CmsDelegation>(`/api/v1/cms/delegations/${enc(id)}/revoke`, json("POST")); }

  // Audit trail
  audit(q: CmsAuditQuery = {}) { return this.request<CmsAuditPage>(`/api/v1/cms/audit${auditQuery(q)}`); }
  auditRecord(id: string) { return this.request<CmsAuditDetail>(`/api/v1/cms/audit/${enc(id)}`); }
  auditChain() { return this.request<CmsAuditChainStatus>("/api/v1/cms/audit/chain"); }
  /** Seals pending records and checks the whole chain. */
  verifyAuditChain() { return this.request<CmsAuditChainReport>("/api/v1/cms/audit/chain/verify", json("POST")); }
  /** The matching records as a CSV or JSON file (at most 50,000). The export is itself recorded. */
  exportAudit(q: CmsAuditQuery = {}, format: "csv" | "json" = "csv") {
    if (!this.download) throw new Error("Downloads are not available in this client.");
    return this.download(`/api/v1/cms/audit/export${auditQuery({ ...q, page: undefined, pageSize: undefined }, { format })}`);
  }

  // Collections
  collections() { return this.request<CmsCollectionSummary[]>("/api/v1/cms/collections"); }
  collection(slug: string) { return this.request<CmsCollection>(`/api/v1/cms/collections/${enc(slug)}`); }
  createCollection(body: CmsCollectionInput) { return this.request<CmsCollection>("/api/v1/cms/collections", json("POST", body)); }
  updateCollection(slug: string, body: CmsCollectionInput) {
    return this.request<{ collection: CmsCollection; changes: CmsSchemaChanges }>(`/api/v1/cms/collections/${enc(slug)}`, json("PUT", body));
  }
  /** confirm must repeat the slug */
  deleteCollection(slug: string, confirm: string) {
    return this.request<void>(`/api/v1/cms/collections/${enc(slug)}?confirm=${enc(confirm)}`, { method: "DELETE" });
  }
  collectionVersions(slug: string) { return this.request<CmsCollectionVersion[]>(`/api/v1/cms/collections/${enc(slug)}/versions`); }

  // Records
  private rec(slug: string, id?: string, suffix = "") {
    return `/api/v1/cms/collections/${enc(slug)}/records${id ? `/${enc(id)}` : ""}${suffix}`;
  }
  records(slug: string, params: CmsRecordQuery = {}) { return this.request<CmsRecordList>(this.rec(slug) + query(params)); }
  record(slug: string, id: string) { return this.request<CmsRecord>(this.rec(slug, id)); }
  createRecord(slug: string, body: CmsRecordInput) { return this.request<CmsRecord>(this.rec(slug), json("POST", body)); }
  updateRecord(slug: string, id: string, body: CmsRecordInput) { return this.request<CmsRecord>(this.rec(slug, id), json("PUT", body)); }
  deleteRecord(slug: string, id: string) { return this.request<void>(this.rec(slug, id), { method: "DELETE" }); }
  publishRecord(slug: string, id: string, note?: string) { return this.request<CmsRecord>(this.rec(slug, id, "/publish"), json("POST", { note })); }
  unpublishRecord(slug: string, id: string) { return this.request<CmsRecord>(this.rec(slug, id, "/unpublish"), json("POST")); }
  archiveRecord(slug: string, id: string) { return this.request<CmsRecord>(this.rec(slug, id, "/archive"), json("POST")); }
  unarchiveRecord(slug: string, id: string) { return this.request<CmsRecord>(this.rec(slug, id, "/unarchive"), json("POST")); }
  updateRecordMeta(slug: string, id: string, body: CmsRecordMetaInput) { return this.request<CmsRecord>(this.rec(slug, id, "/meta"), json("PATCH", body)); }
  duplicateRecord(slug: string, id: string) { return this.request<CmsRecord>(this.rec(slug, id, "/duplicate"), json("POST")); }
  recordVersions(slug: string, id: string) { return this.request<CmsVersion[]>(this.rec(slug, id, "/versions")); }
  recordVersion(slug: string, id: string, n: number) { return this.request<CmsVersion>(this.rec(slug, id, `/versions/${n}`)); }
  restoreVersion(slug: string, id: string, n: number) { return this.request<CmsRecord>(this.rec(slug, id, `/versions/${n}/restore`), json("POST")); }
  /** from/to: a version number, "current" or "published" */
  compare(slug: string, id: string, from: string | number, to: string | number) {
    return this.request<CmsCompare>(this.rec(slug, id, `/compare?from=${enc(String(from))}&to=${enc(String(to))}`));
  }
  lock(slug: string, id: string, force = false) { return this.request<CmsLock>(this.rec(slug, id, `/lock${force ? "?force=true" : ""}`), json("POST")); }
  unlock(slug: string, id: string) { return this.request<void>(this.rec(slug, id, "/lock"), { method: "DELETE" }); }
  activity(slug: string, id: string) { return this.request<CmsActivity[]>(this.rec(slug, id, "/activity")); }
  bulk(slug: string, body: { ids: string[]; action: CmsBulkAction; field?: string; value?: unknown }) {
    return this.request<CmsBulkResult>(this.rec(slug, undefined, "/bulk"), json("POST", body));
  }

  // Public (no sign-in; only collections that allow public reading)
  publicRecords(slug: string, params: CmsRecordQuery = {}) { return this.request<CmsPublicList>(`/api/v1/cms/public/${enc(slug)}${query(params)}`); }
  publicRecord(slug: string, idOrSlug: string) {
    return this.request<{ record: CmsPublicRecord; relations: Record<string, CmsRelation> }>(`/api/v1/cms/public/${enc(slug)}/${enc(idOrSlug)}`);
  }
}
