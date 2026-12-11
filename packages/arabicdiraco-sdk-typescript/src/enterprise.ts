/**
 * Enterprise foundations: legal entities, the regulatory register per product, and the general ledger per entity.
 * Every check (permissions, the second-person rule, balances, periods) happens on the server; amounts travel as
 * decimal text in the currency's decimals plus whole minor units. Never compute a balance in the browser.
 */

type Requester = <T>(path: string, init?: RequestInit) => Promise<T>;

const enc = encodeURIComponent;
const json = (method: string, body?: unknown): RequestInit => ({ method, body: JSON.stringify(body ?? {}) });

function query(params: Record<string, string | number | null | undefined>): string {
  const parts = Object.entries(params)
    .filter(([, v]) => v !== undefined && v !== null && v !== "")
    .map(([k, v]) => `${enc(k)}=${enc(String(v))}`);
  return parts.length ? `?${parts.join("&")}` : "";
}

// ------------------------------------------------------------------ Legal entities

export interface LegalEntityProduct { key: string; name: string; status: string }

export interface LegalEntity {
  id: string;
  key: string;
  name: string;
  legalName: string;
  countryCode: string;
  registrationNumber?: string | null;
  taxNumber?: string | null;
  address?: string | null;
  functionalCurrency: string;
  fiscalYearStartMonth: number;
  timeZone: string;
  status: "active" | "inactive" | string;
  /** The currency and fiscal year are fixed once the ledger has entries. */
  currencyLocked: boolean;
  products: LegalEntityProduct[];
  createdAtUtc: string;
  updatedAtUtc?: string | null;
  access: { canUpdate: boolean; canReadLedger: boolean };
}

export interface LegalEntityList { items: LegalEntity[]; canCreate: boolean }

export interface LegalEntityInput {
  key?: string;
  name?: string;
  legalName?: string;
  countryCode?: string;
  registrationNumber?: string | null;
  taxNumber?: string | null;
  address?: string | null;
  functionalCurrency?: string;
  fiscalYearStartMonth?: number;
  timeZone?: string;
  status?: "active" | "inactive";
}

export class LegalEntitiesApi {
  constructor(private readonly request: Requester) {}

  list() { return this.request<LegalEntityList>("/api/v1/legal-entities"); }
  get(key: string) { return this.request<LegalEntity>(`/api/v1/legal-entities/${enc(key)}`); }
  create(body: LegalEntityInput) { return this.request<LegalEntity>("/api/v1/legal-entities", json("POST", body)); }
  /** The key can't change. */
  update(key: string, body: LegalEntityInput) { return this.request<LegalEntity>(`/api/v1/legal-entities/${enc(key)}`, json("PATCH", body)); }
}

// ------------------------------------------------------------------ Regulatory register

export type RegulatoryStatus = "open" | "in_review" | "approved" | "rejected" | "not_applicable";
export type RegulatoryDecision = "approved" | "rejected" | "not_applicable";

export interface RegulatoryRequirement {
  id: string;
  productKey: string;
  productName: string;
  /** AE, AE-DU or EU. */
  jurisdiction: string;
  category: string;
  title: string;
  description?: string | null;
  regulator?: string | null;
  reference?: string | null;
  evidenceReference?: string | null;
  isRequiredForLaunch: boolean;
  status: RegulatoryStatus | string;
  /** Approved and not expired, or not applicable. */
  satisfied: boolean;
  expired: boolean;
  validUntilUtc?: string | null;
  reviewedByEmail?: string | null;
  reviewedAtUtc?: string | null;
  reviewNote?: string | null;
  createdAtUtc: string;
  updatedAtUtc?: string | null;
  access: {
    canUpdate: boolean;
    canDecide: boolean;
    canDelete: boolean;
    /** Why this user can't decide (for example: they wrote or last changed the item). */
    decideBlockedBecause?: string | null;
  };
}

export interface RegulatoryList { items: RegulatoryRequirement[]; canCreate: boolean }

export interface RegulatoryProductSummary {
  productKey: string;
  productName: string;
  productStatus: string;
  total: number;
  /** Launch requirements not satisfied yet. */
  blocking: number;
  satisfied: number;
  open: number;
  inReview: number;
  rejected: number;
  expired: number;
  expiringSoon: number;
  canCreate: boolean;
}

export interface RegulatoryCatalog { categories: string[]; statuses: string[]; decisions: string[] }

export interface RegulatoryRequirementInput {
  jurisdiction?: string;
  category?: string;
  title?: string;
  description?: string | null;
  regulator?: string | null;
  reference?: string | null;
  evidenceReference?: string | null;
  isRequiredForLaunch?: boolean;
  validUntilUtc?: string | null;
  clearValidUntil?: boolean;
}

export class RegulatoryApi {
  constructor(private readonly request: Requester) {}

  catalog() { return this.request<RegulatoryCatalog>("/api/v1/regulatory/catalog"); }
  /** Counts per product whose register the user may read. */
  overview() { return this.request<RegulatoryProductSummary[]>("/api/v1/regulatory"); }
  list(product: string) { return this.request<RegulatoryList>(`/api/v1/regulatory/${enc(product)}`); }
  create(product: string, body: RegulatoryRequirementInput) {
    return this.request<RegulatoryRequirement>(`/api/v1/regulatory/${enc(product)}`, json("POST", body));
  }
  /** Changing a decided item sends it back for review. */
  update(product: string, id: string, body: RegulatoryRequirementInput) {
    return this.request<RegulatoryRequirement>(`/api/v1/regulatory/${enc(product)}/${enc(id)}`, json("PATCH", body));
  }
  /** Needs manage and a person other than the one who wrote or last changed the item. */
  decide(product: string, id: string, decision: RegulatoryDecision, note?: string | null, validUntilUtc?: string | null) {
    return this.request<RegulatoryRequirement>(`/api/v1/regulatory/${enc(product)}/${enc(id)}/decision`, json("POST", { decision, note, validUntilUtc }));
  }
  reopen(product: string, id: string, reason: string) {
    return this.request<RegulatoryRequirement>(`/api/v1/regulatory/${enc(product)}/${enc(id)}/reopen`, json("POST", { reason }));
  }
  /** Only items that were never reviewed. */
  delete(product: string, id: string) { return this.request<void>(`/api/v1/regulatory/${enc(product)}/${enc(id)}`, { method: "DELETE" }); }
}

// ------------------------------------------------------------------ General ledger

export type LedgerAccountType = "asset" | "liability" | "equity" | "income" | "expense";

export interface LedgerCurrency { id: string; code: string; name: string; minorUnits: number; isActive: boolean; inUse: boolean }
export interface LedgerCurrencyList { items: LedgerCurrency[]; canCreate: boolean; canUpdate: boolean }
export interface LedgerCurrencyInput { code?: string; name?: string; minorUnits?: number; isActive?: boolean }

export interface LedgerEntityAccess { canCreate: boolean; canUpdate: boolean; canPost: boolean; canManage: boolean; postNeedsApproval: boolean }

export interface LedgerEntitySummary {
  key: string;
  name: string;
  countryCode: string;
  functionalCurrency: string;
  functionalMinorUnits: number;
  status: string;
  accountCount: number;
  draftCount: number;
  postedCount: number;
  access: LedgerEntityAccess;
}

export interface LedgerAccount {
  id: string;
  code: string;
  name: string;
  type: LedgerAccountType | string;
  /** Set when the account only takes one currency. */
  currency?: string | null;
  description?: string | null;
  isActive: boolean;
  /** Code, type and currency are fixed once the account has lines. */
  hasEntries: boolean;
}

export interface LedgerAccountInput {
  code?: string;
  name?: string;
  type?: LedgerAccountType;
  /** Empty string: any currency. */
  currency?: string | null;
  description?: string | null;
  isActive?: boolean;
}

export interface LedgerPeriod {
  id: string;
  year: number;
  month: number;
  status: "open" | "closed" | "locked" | string;
  closedAtUtc?: string | null;
  postedCount: number;
  draftCount: number;
}

export interface LedgerLineInput {
  accountId: string;
  description?: string | null;
  /** Decimal text, such as "1250.50"; fill in either debit or credit. */
  debit?: string | null;
  credit?: string | null;
  /** Empty: the account's currency, else the entity's functional currency. */
  currency?: string | null;
  /** Needed when the line's currency isn't the functional currency: functional units per one unit of the line's currency. */
  exchangeRate?: string | null;
  rateSource?: string | null;
  rateDate?: string | null;
}

export interface LedgerEntryInput { entryDate: string; description: string; reference?: string | null; lines: LedgerLineInput[] }

export interface LedgerLine {
  lineNumber: number;
  accountId: string;
  accountCode: string;
  accountName: string;
  description?: string | null;
  debitMinor: number;
  creditMinor: number;
  debit: string;
  credit: string;
  currency: string;
  exchangeRate: string;
  rateSource?: string | null;
  rateDate?: string | null;
  functionalDebitMinor: number;
  functionalCreditMinor: number;
  functionalDebit: string;
  functionalCredit: string;
}

export interface LedgerEntryTotals { debitMinor: number; creditMinor: number; debit: string; credit: string; difference: string; balanced: boolean }

export interface LedgerEntry {
  id: string;
  entityKey: string;
  number?: number | null;
  entryDate: string;
  status: "draft" | "posted" | string;
  description: string;
  reference?: string | null;
  sourceType: string;
  sourceId?: string | null;
  reversalOfId?: string | null;
  reversalOfNumber?: number | null;
  reversedById?: string | null;
  reversedByNumber?: number | null;
  functionalCurrency: string;
  lines: LedgerLine[];
  totals: LedgerEntryTotals;
  periodLabel?: string | null;
  postedAtUtc?: string | null;
  createdAtUtc: string;
  updatedAtUtc?: string | null;
  /** needsApproval: actions the user may only ask for (publish = post or reverse). */
  access: { canEdit: boolean; canPost: boolean; canReverse: boolean; needsApproval: string[] };
}

export interface LedgerEntrySummary {
  id: string;
  number?: number | null;
  entryDate: string;
  status: string;
  description: string;
  reference?: string | null;
  sourceType: string;
  total: string;
  lineCount: number;
  balanced: boolean;
  reversalOfId?: string | null;
  reversed: boolean;
  postedAtUtc?: string | null;
}

export interface LedgerEntryList { items: LedgerEntrySummary[]; total: number; page: number; pageSize: number }

export interface LedgerEntryQuery {
  status?: "draft" | "posted";
  from?: string;
  to?: string;
  account?: string;
  search?: string;
  page?: number;
  pageSize?: number;
}

export interface LedgerTrialBalanceRow {
  accountId: string;
  code: string;
  name: string;
  type: string;
  debitMinor: number;
  creditMinor: number;
  debit: string;
  credit: string;
  /** Debit minus credit. */
  balanceMinor: number;
  balance: string;
}

export interface LedgerTrialBalance {
  entityKey: string;
  functionalCurrency: string;
  from?: string | null;
  to: string;
  rows: LedgerTrialBalanceRow[];
  totalDebitMinor: number;
  totalCreditMinor: number;
  totalDebit: string;
  totalCredit: string;
  balanced: boolean;
  entryCount: number;
}

export interface LedgerAccountLine {
  entryId: string;
  number: number;
  entryDate: string;
  description: string;
  lineDescription?: string | null;
  reference?: string | null;
  debit: string;
  credit: string;
  balance: string;
  balanceMinor: number;
  /** The amount in the line's own currency, such as "1000.00 USD". */
  originalAmount: string;
  currency: string;
}

export interface LedgerAccountStatement {
  account: LedgerAccount;
  functionalCurrency: string;
  from?: string | null;
  to: string;
  opening: string;
  openingMinor: number;
  lines: LedgerAccountLine[];
  closing: string;
  closingMinor: number;
  /** More lines exist than were returned: narrow the dates. */
  truncated: boolean;
}

export class LedgerApi {
  constructor(private readonly request: Requester) {}

  currencies() { return this.request<LedgerCurrencyList>("/api/v1/ledger/currencies"); }
  createCurrency(body: LedgerCurrencyInput) { return this.request<LedgerCurrency>("/api/v1/ledger/currencies", json("POST", body)); }
  updateCurrency(code: string, body: LedgerCurrencyInput) {
    return this.request<LedgerCurrency>(`/api/v1/ledger/currencies/${enc(code)}`, json("PATCH", body));
  }

  /** Legal entities whose ledger the user may read. */
  entities() { return this.request<LedgerEntitySummary[]>("/api/v1/ledger/entities"); }
  entity(entity: string) { return this.request<LedgerEntitySummary>(`/api/v1/ledger/${enc(entity)}`); }

  accounts(entity: string) { return this.request<LedgerAccount[]>(`/api/v1/ledger/${enc(entity)}/accounts`); }
  createAccount(entity: string, body: LedgerAccountInput) {
    return this.request<LedgerAccount>(`/api/v1/ledger/${enc(entity)}/accounts`, json("POST", body));
  }
  /** A small starter chart for an entity without accounts. */
  createStarterChart(entity: string) { return this.request<LedgerAccount[]>(`/api/v1/ledger/${enc(entity)}/accounts/starter`, json("POST")); }
  updateAccount(entity: string, id: string, body: LedgerAccountInput) {
    return this.request<LedgerAccount>(`/api/v1/ledger/${enc(entity)}/accounts/${enc(id)}`, json("PATCH", body));
  }
  statement(entity: string, account: string, from?: string, to?: string) {
    return this.request<LedgerAccountStatement>(`/api/v1/ledger/${enc(entity)}/accounts/${enc(account)}/statement${query({ from, to })}`);
  }

  periods(entity: string) { return this.request<LedgerPeriod[]>(`/api/v1/ledger/${enc(entity)}/periods`); }
  openPeriod(entity: string, year: number, month: number) {
    return this.request<LedgerPeriod>(`/api/v1/ledger/${enc(entity)}/periods`, json("POST", { year, month }));
  }
  /** closed (update); open again or locked (manage). Locked is final. */
  setPeriodStatus(entity: string, id: string, status: "open" | "closed" | "locked") {
    return this.request<LedgerPeriod>(`/api/v1/ledger/${enc(entity)}/periods/${enc(id)}/status`, json("POST", { status }));
  }

  entries(entity: string, q: LedgerEntryQuery = {}) {
    return this.request<LedgerEntryList>(`/api/v1/ledger/${enc(entity)}/entries${query({ ...q })}`);
  }
  entry(entity: string, id: string) { return this.request<LedgerEntry>(`/api/v1/ledger/${enc(entity)}/entries/${enc(id)}`); }
  /** Saves a draft; drafts may be out of balance. */
  createEntry(entity: string, body: LedgerEntryInput) { return this.request<LedgerEntry>(`/api/v1/ledger/${enc(entity)}/entries`, json("POST", body)); }
  updateEntry(entity: string, id: string, body: LedgerEntryInput) {
    return this.request<LedgerEntry>(`/api/v1/ledger/${enc(entity)}/entries/${enc(id)}`, json("PUT", body));
  }
  deleteEntry(entity: string, id: string) { return this.request<void>(`/api/v1/ledger/${enc(entity)}/entries/${enc(id)}`, { method: "DELETE" }); }
  /** May answer APPROVAL_REQUIRED: then ask with operation "ledger.post" and input { entity, entry }. */
  post(entity: string, id: string) { return this.request<LedgerEntry>(`/api/v1/ledger/${enc(entity)}/entries/${enc(id)}/post`, json("POST")); }
  /** May answer APPROVAL_REQUIRED: then ask with operation "ledger.reverse" and input { entity, entry, entryDate, description }. */
  reverse(entity: string, id: string, body: { entryDate?: string | null; description?: string | null } = {}) {
    return this.request<LedgerEntry>(`/api/v1/ledger/${enc(entity)}/entries/${enc(id)}/reverse`, json("POST", body));
  }

  trialBalance(entity: string, from?: string, to?: string) {
    return this.request<LedgerTrialBalance>(`/api/v1/ledger/${enc(entity)}/trial-balance${query({ from, to })}`);
  }
}
