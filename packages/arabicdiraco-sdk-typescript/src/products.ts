/**
 * Multi-product platform: the registry of DIRACO products and the domains that serve them.
 * Every check (permissions, validation, host rules) happens on the server; these are typed calls only.
 */
import type { CmsActivity, CmsData, CmsField } from "./cms.js";

export type ProductStatus = "draft" | "active" | "maintenance" | "retired";
export type ProductCheckStatus = "pending" | "connected" | "not_connected" | "wrong_product";
export type ProductSslStatus = "unknown" | "valid" | "expiring" | "invalid" | "none";

export interface ProductDomain {
  id: string;
  host: string;
  /** The host as people read it (international names decoded). */
  displayHost: string;
  isPrimary: boolean;
  redirectToPrimary: boolean;
  /** platform: a subdomain of a DIRACO domain; custom: any other domain. */
  kind: "platform" | "custom" | string;
  status: "active" | "disabled" | string;
  checkStatus: ProductCheckStatus | string;
  checkedAtUtc?: string | null;
  checkError?: string | null;
  connectedAtUtc?: string | null;
  sslStatus: ProductSslStatus | string;
  sslExpiresAtUtc?: string | null;
  sslIssuer?: string | null;
  createdAtUtc: string;
}

export interface ProductModuleState { key: string; name: string; settings: CmsData }

export interface ProductAccess {
  canUpdate: boolean;
  canPublish: boolean;
  /** May retire the product. */
  canRetire: boolean;
  /** May delete it now (only drafts that never went live). */
  canDelete: boolean;
  /** Actions the user may only ask for (publish, delete). */
  needsApproval: string[];
}

export interface Product {
  id: string;
  key: string;
  name: string;
  description?: string | null;
  status: ProductStatus | string;
  maintenanceMessage?: string | null;
  modules: ProductModuleState[];
  settings: CmsData;
  domains: ProductDomain[];
  createdAtUtc: string;
  updatedAtUtc?: string | null;
  launchedAtUtc?: string | null;
  /** The company that operates the product; needed to go live. */
  legalEntity?: { key: string; name: string; countryCode: string; status: string } | null;
  /** The launch checklist, computed by the server: domain, legal entity, regulatory register, legal review. */
  readiness: ProductReadiness;
  access: ProductAccess;
}

export interface ProductReadinessItem { key: "domain" | "legalEntity" | "register" | "legalReview" | string; label: string; ok: boolean; detail?: string | null }
export interface ProductReadiness { ready: boolean; items: ProductReadinessItem[] }

export interface ProductSummary {
  id: string;
  key: string;
  name: string;
  description?: string | null;
  status: ProductStatus | string;
  primaryHost?: string | null;
  domainCount: number;
  connectedCount: number;
  /** Active domains that don't reach the portal or whose certificate is invalid or expiring. */
  problemCount: number;
  modules: string[];
  createdAtUtc: string;
  updatedAtUtc?: string | null;
}

export interface ProductList { items: ProductSummary[]; canCreate: boolean }

export interface ProductModuleCatalogItem {
  key: string;
  name: string;
  description: string;
  settingsFields: CmsField[];
  /** Offers a regulated service: going live needs an approved legal review in the register. */
  regulated: boolean;
}

export interface ProductCatalog {
  modules: ProductModuleCatalogItem[];
  settingsFields: CmsField[];
  /** Where product domains should point (the DNS target). */
  portalTarget?: string | null;
  platformDomains: string[];
  statuses: string[];
}

export interface ProductCreateInput { key: string; name: string; description?: string | null; host?: string | null }

export interface ProductUpdateInput {
  name?: string;
  description?: string;
  /** Empty string clears it. */
  maintenanceMessage?: string;
  /** Keys left out keep their value; null clears one. */
  settings?: CmsData;
  /** The full list of enabled modules; left out keeps them as they are. */
  modules?: { key: string; settings?: CmsData }[];
  /** The operating legal entity's key; empty string clears it (not while live). */
  legalEntityKey?: string;
}

export interface ProductDomainInput { host: string; isPrimary?: boolean; redirectToPrimary?: boolean }
export interface ProductDomainUpdateInput { isPrimary?: boolean; redirectToPrimary?: boolean; status?: "active" | "disabled" }

/** What a product website learns about the product behind its host (public). */
export interface ResolvedProduct {
  host: string;
  primaryHost: string;
  /** This host should send visitors to the primary host. */
  redirect: boolean;
  product: { key: string; name: string; description?: string | null; status: string; maintenanceMessage?: string | null };
  settings: CmsData;
  modules: { key: string; settings: CmsData }[];
}

type Requester = <T>(path: string, init?: RequestInit) => Promise<T>;
const enc = encodeURIComponent;
const json = (method: string, body?: unknown): RequestInit => ({ method, body: JSON.stringify(body ?? {}) });

export class ProductsApi {
  constructor(private readonly request: Requester) {}

  list() { return this.request<ProductList>("/api/v1/products"); }
  catalog() { return this.request<ProductCatalog>("/api/v1/products/catalog"); }
  get(key: string) { return this.request<Product>(`/api/v1/products/${enc(key)}`); }
  create(body: ProductCreateInput) { return this.request<Product>("/api/v1/products", json("POST", body)); }
  /** The product's latest changes and domain checks, from the audit trail. */
  activity(key: string) { return this.request<CmsActivity[]>(`/api/v1/products/${enc(key)}/activity`); }
  update(key: string, body: ProductUpdateInput) { return this.request<Product>(`/api/v1/products/${enc(key)}`, json("PATCH", body)); }
  /** Live, maintenance, back to draft, or retired. May answer APPROVAL_REQUIRED: then ask with operation "products.status". */
  setStatus(key: string, status: ProductStatus) { return this.request<Product>(`/api/v1/products/${enc(key)}/status`, json("POST", { status })); }
  /** Deletes a draft that never went live; confirm must be the product's key. */
  delete(key: string, confirm: string) { return this.request<void>(`/api/v1/products/${enc(key)}?confirm=${enc(confirm)}`, { method: "DELETE" }); }

  addDomain(key: string, body: ProductDomainInput) { return this.request<Product>(`/api/v1/products/${enc(key)}/domains`, json("POST", body)); }
  updateDomain(key: string, id: string, body: ProductDomainUpdateInput) {
    return this.request<Product>(`/api/v1/products/${enc(key)}/domains/${enc(id)}`, json("PATCH", body));
  }
  removeDomain(key: string, id: string) { return this.request<Product>(`/api/v1/products/${enc(key)}/domains/${enc(id)}`, { method: "DELETE" }); }
  /** Checks now whether the domain reaches the portal, and its certificate. */
  checkDomain(key: string, id: string) { return this.request<ProductDomain>(`/api/v1/products/${enc(key)}/domains/${enc(id)}/check`, json("POST")); }

  /** The live product behind a host (public; used by the portal). */
  resolve(host: string) { return this.request<ResolvedProduct>(`/api/v1/products/resolve?host=${enc(host)}`); }
}
