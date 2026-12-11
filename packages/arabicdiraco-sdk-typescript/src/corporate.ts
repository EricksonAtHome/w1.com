/**
 * The corporate record of the group (DIRACO 3.0 §2): shareholdings with history, officers, board and shareholders'
 * resolutions and the governance calendar. Each legal entity is its own resource (`corporate:{entity}`); a reader sees
 * only the companies they may read, and owners they may not see only as a percentage. A resolution becomes adopted only
 * through an approval request (`corporate.resolution.adopt`) that someone else approves; after that it can't change.
 */

import type { CmsApproval } from "./cms.js";

type Requester = <T>(path: string, init?: RequestInit) => Promise<T>;

const enc = encodeURIComponent;
const json = (method: string, body?: unknown): RequestInit => ({ method, body: JSON.stringify(body ?? {}) });

function query(params: Record<string, string | number | boolean | null | undefined>): string {
  const parts = Object.entries(params)
    .filter(([, v]) => v !== undefined && v !== null && v !== "" && v !== false)
    .map(([k, v]) => `${enc(k)}=${enc(String(v))}`);
  return parts.length ? `?${parts.join("&")}` : "";
}

export type CorporateRole =
  | "director" | "chair" | "managing_director" | "secretary" | "authorized_representative" | "auditor" | "supervisory_director";
export type CorporateSigning = "none" | "sole" | "joint";
export type ResolutionBody = "board" | "shareholders";
export type ResolutionStatus = "draft" | "adopted" | "withdrawn";
export type CalendarKind =
  | "board_meeting" | "shareholders_meeting" | "filing" | "licence_renewal" | "audit" | "tax" | "other"
  | "appointment_ends" | "regulatory_expires";
export type CalendarRecurrence = "none" | "monthly" | "quarterly" | "yearly";
export type CalendarStatus = "open" | "done" | "cancelled";

export interface CorporateEntityRef {
  key: string;
  name: string;
  countryCode: string;
  status: string;
}

export interface CorporateParty {
  id: string;
  kind: "person" | "organization" | string;
  name: string;
  countryCode?: string | null;
  registrationNumber?: string | null;
  notes?: string | null;
  status: "active" | "inactive" | string;
  holdings: number;
  appointments: number;
  createdAtUtc: string;
  updatedAtUtc?: string | null;
}

export interface CorporatePartyList {
  items: CorporateParty[];
  canCreate: boolean;
  canUpdate: boolean;
}

export interface CorporatePartyInput {
  kind?: string;
  name?: string;
  countryCode?: string | null;
  registrationNumber?: string | null;
  notes?: string | null;
  status?: string;
}

export interface CorporateProfile {
  legalForm?: string | null;
  incorporatedOn?: string | null;
  /** Issued share capital as decimal text in its currency. */
  shareCapital?: string | null;
  shareCapitalCurrency?: string | null;
  purpose?: string | null;
  structureVersion: number;
  updatedAtUtc?: string | null;
}

export interface CorporateProfileInput {
  legalForm?: string | null;
  incorporatedOn?: string | null;
  clearIncorporatedOn?: boolean;
  shareCapital?: string | null;
  shareCapitalCurrency?: string | null;
  clearShareCapital?: boolean;
  purpose?: string | null;
}

/** A shareholding. When the reader may not see the owning entity, `ownerHidden` is true and only the percentage shows. */
export interface CorporateOwnership {
  id: string;
  heldEntity: string;
  ownerType: "entity" | "party";
  ownerEntity?: CorporateEntityRef | null;
  ownerParty?: CorporateParty | null;
  ownerHidden: boolean;
  sharesPercent: number;
  votingPercent?: number | null;
  shareClass?: string | null;
  effectiveFrom: string;
  /** The first day the holding no longer applies. */
  effectiveTo?: string | null;
  current: boolean;
  evidenceReference?: string | null;
  createdAtUtc: string;
  updatedAtUtc?: string | null;
}

export interface CorporateOwnershipInput {
  /** Key of the owning entity of the group; or `ownerPartyId`. */
  ownerEntity?: string | null;
  ownerPartyId?: string | null;
  sharesPercent?: number;
  votingPercent?: number | null;
  clearVotingPercent?: boolean;
  shareClass?: string | null;
  effectiveFrom?: string;
  evidenceReference?: string | null;
}

export interface CorporateEndInput {
  /** The first day the holding or office no longer applies. Today when left out. */
  endsOn?: string;
  evidenceReference?: string | null;
}

export interface CorporateAppointment {
  id: string;
  entity: string;
  role: CorporateRole | string;
  title?: string | null;
  party?: CorporateParty | null;
  holderEntity?: CorporateEntityRef | null;
  holderHidden: boolean;
  responsibilities?: string | null;
  signingAuthority: CorporateSigning | string;
  startsOn: string;
  endsOn?: string | null;
  current: boolean;
  evidenceReference?: string | null;
  createdAtUtc: string;
  updatedAtUtc?: string | null;
}

export interface CorporateAppointmentInput {
  partyId?: string | null;
  /** Key of another entity of the group that holds the office. */
  holderEntity?: string | null;
  role?: string;
  title?: string | null;
  responsibilities?: string | null;
  signingAuthority?: string;
  startsOn?: string;
  evidenceReference?: string | null;
}

export interface BoardResolution {
  id: string;
  entity: string;
  body: ResolutionBody | string;
  title: string;
  text: string;
  meetingOn?: string | null;
  effectiveOn?: string | null;
  status: ResolutionStatus | string;
  number?: number | null;
  adoptedAtUtc?: string | null;
  adoptedApprovalId?: string | null;
  /** The approval request waiting to record it as adopted. */
  pendingApprovalId?: string | null;
  createdAtUtc: string;
  updatedAtUtc?: string | null;
  access: { canEdit: boolean; canRequestAdoption: boolean; adoptionBlockedBecause?: string | null };
}

export interface BoardResolutionInput {
  body?: string;
  title?: string;
  text?: string;
  meetingOn?: string | null;
  clearMeetingOn?: boolean;
  effectiveOn?: string | null;
  clearEffectiveOn?: boolean;
}

export interface GovernanceCalendarItem {
  /** Empty for items derived from other registers, such as an expiring regulatory approval. */
  id?: string | null;
  entity: string;
  entityName: string;
  title: string;
  kind: CalendarKind | string;
  dueOn: string;
  recurrence: CalendarRecurrence | string;
  notes?: string | null;
  ownerEmail?: string | null;
  status: CalendarStatus | string;
  overdue: boolean;
  derived: boolean;
  /** Admin path of the record a derived item comes from. */
  link?: string | null;
  completedAtUtc?: string | null;
  nextItemId?: string | null;
  canUpdate: boolean;
}

export interface GovernanceCalendar {
  from: string;
  to: string;
  items: GovernanceCalendarItem[];
}

export interface GovernanceCalendarInput {
  title?: string;
  kind?: string;
  dueOn?: string;
  recurrence?: string;
  notes?: string | null;
  ownerEmail?: string | null;
}

export interface CorporateEntityRecord {
  entity: CorporateEntityRef;
  legalName: string;
  registrationNumber?: string | null;
  profile: CorporateProfile;
  owners: CorporateOwnership[];
  /** Total of the current shareholdings, visible or not. */
  currentSharesPercent: number;
  /** What this entity holds in other entities the reader may read. */
  holdings: CorporateOwnership[];
  appointments: CorporateAppointment[];
  resolutions: BoardResolution[];
  calendar: GovernanceCalendarItem[];
  access: { canUpdate: boolean; canRequestAdoption: boolean; canReadParties: boolean; canCreateParties: boolean };
}

export interface CorporateStructureNode {
  entity: CorporateEntityRef;
  legalForm?: string | null;
  isTopParent: boolean;
  ownedByVisibleEntitiesPercent: number;
  ownedByPartiesPercent: number;
  /** Held by entities of the group the reader may not see. */
  ownedByHiddenEntitiesPercent: number;
  /** Look-through interest of each visible top parent. */
  groupInterest: { topParent: string; percent: number }[];
  directors: number;
  openCalendarItems: number;
}

export interface CorporateStructureEdge {
  id: string;
  owner: string;
  held: string;
  sharesPercent: number;
  votingPercent?: number | null;
}

export interface CorporateStructure {
  asOf: string;
  nodes: CorporateStructureNode[];
  edges: CorporateStructureEdge[];
  someEntitiesHidden: boolean;
}

export interface CorporateCatalog {
  roles: CorporateRole[];
  signing: CorporateSigning[];
  bodies: ResolutionBody[];
  calendarKinds: CalendarKind[];
  recurrences: CalendarRecurrence[];
  partyKinds: string[];
}

export class CorporateApi {
  constructor(private readonly request: Requester) {}

  catalog() { return this.request<CorporateCatalog>("/api/v1/corporate/catalog"); }
  /** The group chart on a day (today when left out). */
  structure(asOf?: string) { return this.request<CorporateStructure>(`/api/v1/corporate/structure${query({ asOf })}`); }

  parties(search?: string) { return this.request<CorporatePartyList>(`/api/v1/corporate/parties${query({ query: search })}`); }
  createParty(input: CorporatePartyInput) { return this.request<CorporateParty>("/api/v1/corporate/parties", json("POST", input)); }
  updateParty(id: string, input: CorporatePartyInput) { return this.request<CorporateParty>(`/api/v1/corporate/parties/${enc(id)}`, json("PUT", input)); }

  entity(key: string) { return this.request<CorporateEntityRecord>(`/api/v1/corporate/entities/${enc(key)}`); }
  updateProfile(key: string, input: CorporateProfileInput) {
    return this.request<CorporateProfile>(`/api/v1/corporate/entities/${enc(key)}/profile`, json("PUT", input));
  }

  addOwnership(key: string, input: CorporateOwnershipInput) {
    return this.request<CorporateOwnership>(`/api/v1/corporate/entities/${enc(key)}/ownership`, json("POST", input));
  }
  updateOwnership(key: string, id: string, input: CorporateOwnershipInput) {
    return this.request<CorporateOwnership>(`/api/v1/corporate/entities/${enc(key)}/ownership/${enc(id)}`, json("PUT", input));
  }
  endOwnership(key: string, id: string, input: CorporateEndInput = {}) {
    return this.request<CorporateOwnership>(`/api/v1/corporate/entities/${enc(key)}/ownership/${enc(id)}/end`, json("POST", input));
  }

  addAppointment(key: string, input: CorporateAppointmentInput) {
    return this.request<CorporateAppointment>(`/api/v1/corporate/entities/${enc(key)}/appointments`, json("POST", input));
  }
  updateAppointment(key: string, id: string, input: CorporateAppointmentInput) {
    return this.request<CorporateAppointment>(`/api/v1/corporate/entities/${enc(key)}/appointments/${enc(id)}`, json("PUT", input));
  }
  endAppointment(key: string, id: string, input: CorporateEndInput = {}) {
    return this.request<CorporateAppointment>(`/api/v1/corporate/entities/${enc(key)}/appointments/${enc(id)}/end`, json("POST", input));
  }

  resolutions(key: string) { return this.request<BoardResolution[]>(`/api/v1/corporate/entities/${enc(key)}/resolutions`); }
  createResolution(key: string, input: BoardResolutionInput) {
    return this.request<BoardResolution>(`/api/v1/corporate/entities/${enc(key)}/resolutions`, json("POST", input));
  }
  updateResolution(key: string, id: string, input: BoardResolutionInput) {
    return this.request<BoardResolution>(`/api/v1/corporate/entities/${enc(key)}/resolutions/${enc(id)}`, json("PUT", input));
  }
  withdrawResolution(key: string, id: string) {
    return this.request<BoardResolution>(`/api/v1/corporate/entities/${enc(key)}/resolutions/${enc(id)}/withdraw`, json("POST"));
  }
  /** Asks someone else to approve recording the draft as adopted. There is no way to adopt without that approval. */
  requestAdoption(key: string, id: string, reason?: string) {
    return this.request<CmsApproval>("/api/v1/cms/approvals", json("POST", { operation: "corporate.resolution.adopt", input: { entity: key, resolution: id }, reason }));
  }

  calendar(filter: { from?: string; to?: string; entity?: string; includeDone?: boolean } = {}) {
    return this.request<GovernanceCalendar>(`/api/v1/corporate/calendar${query({ ...filter })}`);
  }
  createCalendarItem(key: string, input: GovernanceCalendarInput) {
    return this.request<GovernanceCalendarItem>(`/api/v1/corporate/entities/${enc(key)}/calendar`, json("POST", input));
  }
  updateCalendarItem(id: string, input: GovernanceCalendarInput) {
    return this.request<GovernanceCalendarItem>(`/api/v1/corporate/calendar/${enc(id)}`, json("PUT", input));
  }
  /** Marks an item done; a recurring item adds the next one. */
  completeCalendarItem(id: string) { return this.request<GovernanceCalendarItem>(`/api/v1/corporate/calendar/${enc(id)}/complete`, json("POST")); }
  cancelCalendarItem(id: string) { return this.request<GovernanceCalendarItem>(`/api/v1/corporate/calendar/${enc(id)}/cancel`, json("POST")); }
}
