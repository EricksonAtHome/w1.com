/**
 * The menu bar and footer shared by every DIRACO website. Administrators edit one document and choose per link the
 * sites it is hidden on; each website asks the API for its own view. All checks happen on the server.
 */

type Requester = <T>(path: string, init?: RequestInit) => Promise<T>;

const enc = encodeURIComponent;

/** The main website's site key; products use their own key. */
export const NAVIGATION_MAIN_SITE = "main";

export interface NavigationLink {
  id: string;
  label: string;
  /** Labels in other languages by two-letter code, e.g. { ar: "…" }. */
  labels?: Record<string, string> | null;
  /** A path (/news), a full address (https://…), mailto: or tel:. */
  href: string;
  /** For a path: a page of whichever site the visitor is on, not of the main website. */
  local: boolean;
  /** Sites the link is not shown on ("main" or product keys). */
  hiddenOn: string[];
}

export interface NavigationGroup {
  id: string;
  title: string;
  titles?: Record<string, string> | null;
  links: NavigationLink[];
  hiddenOn: string[];
}

export interface NavigationDocument {
  /** Address of the main website (https://name.tld); paths of the main website point here on product sites. */
  mainSiteUrl?: string | null;
  header: NavigationLink[];
  footer: NavigationGroup[];
}

export interface NavigationSite {
  key: string;
  name: string;
  kind: "main" | "product";
  status?: string | null;
  host?: string | null;
}

export interface NavigationAdmin {
  document: NavigationDocument;
  /** Send it back when saving; a save based on an older revision is refused (409 REVISION_CHANGED). */
  revision: number;
  /** Nothing saved yet: the websites use the default. */
  isDefault: boolean;
  defaultDocument: NavigationDocument;
  sites: NavigationSite[];
  updatedAtUtc?: string | null;
  updatedBy?: string | null;
  canEdit: boolean;
}

export interface PublicNavigationLink { label: string; href: string; external: boolean }
export interface PublicNavigationGroup { title: string; links: PublicNavigationLink[] }
export interface PublicNavigation {
  site: string;
  header: PublicNavigationLink[];
  footer: PublicNavigationGroup[];
  /** The main website's address (https://name.tld), when an administrator has set it. */
  mainSiteUrl?: string | null;
}

export class NavigationApi {
  constructor(private readonly request: Requester) {}

  /** The document, the sites and whether the user may change it (needs site.navigation). */
  get() { return this.request<NavigationAdmin>("/api/v1/navigation"); }
  /** Replaces the whole document. */
  update(document: NavigationDocument, revision: number) {
    return this.request<NavigationAdmin>("/api/v1/navigation", { method: "PUT", body: JSON.stringify({ document, revision }) });
  }
  /** What one website shows; open to everyone. */
  forSite(site: string = NAVIGATION_MAIN_SITE, lang?: string) {
    return this.request<PublicNavigation>(`/api/v1/navigation/public?site=${enc(site)}${lang ? `&lang=${enc(lang)}` : ""}`);
  }
}
