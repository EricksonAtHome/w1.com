/**
 * The technology registry (DIRACO 3.1 G2): open-source projects with their licence, repository health and the
 * integration lifecycle, plus imported software bills of materials. The server applies the licence policy and decides
 * every rule; approval for integration and licence acceptance are approval requests someone else decides.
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

export type TechnologyMethod = "library" | "service" | "tool" | "reference";
export type LicenceOutcome = "allowed" | "review" | "owner" | "forbidden";

export interface TechnologyAdvisory { id: string; severity: string; publishedAtUtc?: string | null; summary: string; url?: string | null }

export interface TechnologyLicence {
  expression?: string | null;
  class: string;
  classLabel: string;
  method: TechnologyMethod | string;
  outcome: LicenceOutcome | string;
  reason: string;
  /** The owner accepted this licence for this use (copyleft, source-available or commercial). */
  accepted: boolean;
  acceptedByEmail?: string | null;
  acceptedAtUtc?: string | null;
}

export interface TechnologyPendingApproval {
  id: string;
  operation: "technology.approve" | "technology.licence.accept" | string;
  title: string;
  approvalCount: number;
  requiredApprovals: number;
  requestedByEmail?: string | null;
}

export interface TechnologyProject {
  id: string;
  key: string;
  name: string;
  repositoryUrl?: string | null;
  language?: string | null;
  category: string;
  purpose: string;
  integrationLocation?: string | null;
  method: TechnologyMethod | string;
  /** evaluate, approved_integration, approved_reference or rejected. */
  classification: string;
  /** research … technical_proposal, approval (while a request waits), integration, testing, monitoring. */
  stage: string;
  licence: TechnologyLicence;
  licenceNotes?: string | null;
  version?: string | null;
  latestRelease?: string | null;
  latestReleaseAtUtc?: string | null;
  lastPushAtUtc?: string | null;
  isArchived: boolean;
  stars?: number | null;
  /** active, slow, stale, archived or unknown. */
  maintenanceStatus: string;
  /** none_published, older_only, recent_moderate, recent_high or unknown. */
  securityStatus: string;
  advisoryCount: number;
  advisories: TechnologyAdvisory[];
  inspectedAtUtc?: string | null;
  dependencies?: string | null;
  upgradePolicy?: string | null;
  owner?: string | null;
  decisionNotes?: string | null;
  approvedByEmail?: string | null;
  approvedAtUtc?: string | null;
  pendingApprovals: TechnologyPendingApproval[];
  /** What stops sending it for approval now; empty when it can be sent. */
  blockers: string[];
  canInspect: boolean;
  createdAtUtc: string;
  updatedAtUtc?: string | null;
}

export interface TechnologyCounts {
  total: number;
  byClassification: Record<string, number>;
  byLicenceClass: Record<string, number>;
  /** Archived or stale repositories, or a high or critical advisory in the last 12 months. */
  attention: number;
}

export interface TechnologyProjectList {
  items: TechnologyProject[];
  counts: TechnologyCounts;
  canCreate: boolean;
  canUpdate: boolean;
  canDelete: boolean;
  /** May send projects for approval or ask for licence acceptance. */
  canSubmit: boolean;
}

export interface TechnologyDecision {
  id: string;
  kind: string;
  fromStage?: string | null;
  toStage?: string | null;
  fromClassification?: string | null;
  toClassification?: string | null;
  note?: string | null;
  actorEmail?: string | null;
  actorType: string;
  approvalId?: string | null;
  createdAtUtc: string;
}

export interface TechnologyLicenceClass { key: string; label: string; rules: Record<TechnologyMethod, LicenceOutcome> }

export interface TechnologyCatalog {
  stages: string[];
  classifications: string[];
  methods: TechnologyMethod[];
  categories: string[];
  licenceClasses: TechnologyLicenceClass[];
  policyVersion: number;
}

/** What the signed-in person may do. canSubmit: may send for approval or ask for licence acceptance. */
export interface TechnologyAccess {
  canRead: boolean;
  canCreate: boolean;
  canUpdate: boolean;
  canDelete: boolean;
  canSubmit: boolean;
  canReadSbom: boolean;
  canImportSbom: boolean;
}

export interface TechnologyLicenceCheck { expression: string; class: string; classLabel: string; outcomes: Record<TechnologyMethod, LicenceOutcome> }

export interface TechnologyProjectInput {
  key?: string;
  name?: string;
  repositoryUrl?: string;
  language?: string;
  category?: string;
  purpose?: string;
  integrationLocation?: string;
  method?: TechnologyMethod | string;
  classification?: string;
  stage?: string;
  licenceExpression?: string;
  licenceNotes?: string;
  version?: string;
  dependencies?: string;
  upgradePolicy?: string;
  owner?: string;
  decisionNotes?: string;
  /** Why a stage or classification changes; kept in the history. */
  note?: string;
}

export interface SbomSnapshot {
  id: string;
  name: string;
  commit?: string | null;
  branch?: string | null;
  specVersion: string;
  generatedAtUtc?: string | null;
  componentCount: number;
  allowedCount: number;
  reviewCount: number;
  ownerCount: number;
  forbiddenCount: number;
  importedByEmail?: string | null;
  createdAtUtc: string;
}

export interface SbomComponent {
  ecosystem: string;
  name: string;
  version?: string | null;
  purl?: string | null;
  licenceExpression?: string | null;
  licenceClass: string;
  method: TechnologyMethod | string;
  outcome: LicenceOutcome | string;
}

export interface SbomSnapshotDetail { snapshot: SbomSnapshot; components: SbomComponent[]; total: number; byEcosystem: Record<string, number> }

export interface TechnologyProjectFilter { classification?: string; licenceClass?: string; stage?: string; q?: string }
export interface SbomComponentFilter { outcome?: string; ecosystem?: string; q?: string; page?: number; pageSize?: number }

export class TechnologyApi {
  constructor(private readonly request: Requester) {}

  catalog() { return this.request<TechnologyCatalog>("/api/v1/technology/catalog"); }
  access() { return this.request<TechnologyAccess>("/api/v1/technology/access"); }
  /** What the licence policy says about a licence expression, per use. */
  checkLicence(expression: string) { return this.request<TechnologyLicenceCheck>(`/api/v1/technology/licence-check${query({ expression })}`); }

  projects(filter: TechnologyProjectFilter = {}) {
    return this.request<TechnologyProjectList>(`/api/v1/technology/projects${query({ ...filter })}`);
  }
  project(key: string) { return this.request<TechnologyProject>(`/api/v1/technology/projects/${enc(key)}`); }
  history(key: string) { return this.request<TechnologyDecision[]>(`/api/v1/technology/projects/${enc(key)}/history`); }
  createProject(body: TechnologyProjectInput) { return this.request<TechnologyProject>("/api/v1/technology/projects", json("POST", body)); }
  updateProject(key: string, body: TechnologyProjectInput) {
    return this.request<TechnologyProject>(`/api/v1/technology/projects/${enc(key)}`, json("PATCH", body));
  }
  deleteProject(key: string) { return this.request<void>(`/api/v1/technology/projects/${enc(key)}`, { method: "DELETE" }); }
  /** Reads the repository's public metadata from GitHub (licence, activity, latest release, advisories). */
  inspect(key: string) { return this.request<TechnologyProject>(`/api/v1/technology/projects/${enc(key)}/inspect`, json("POST")); }
  /** Asks for approval for integration; someone else decides. */
  submit(key: string, reason?: string) {
    return this.request<CmsApproval>(`/api/v1/technology/projects/${enc(key)}/submit`, json("POST", { reason }));
  }
  /** Asks the owner to accept the licence terms for this use (critical: two people decide by default). */
  requestLicenceAcceptance(key: string, reason: string) {
    return this.request<CmsApproval>(`/api/v1/technology/projects/${enc(key)}/licence-acceptance`, json("POST", { reason }));
  }

  sboms() { return this.request<SbomSnapshot[]>("/api/v1/technology/sboms"); }
  sbom(id: string, filter: SbomComponentFilter = {}) {
    return this.request<SbomSnapshotDetail>(`/api/v1/technology/sboms/${enc(id)}${query({ ...filter })}`);
  }
  /** Imports a CycloneDX JSON SBOM (the file's text, at most 15 MB). */
  importSbom(cycloneDxJson: string, name?: string) {
    return this.request<SbomSnapshot>(`/api/v1/technology/sboms${query({ name })}`, { method: "POST", body: cycloneDxJson });
  }
}
