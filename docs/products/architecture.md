# DIRACO multi-product platform: integration plan

Status: 10 December 2026. This plan turns DIRACO into one platform that serves many products (diraco.com,
insure.diraco.com, car.diraco.com, invest.diraco.com, …), each with its own domain, design, customer portal and
business module, on a shared identity, administration, permission and audit foundation. It builds on the platform
work in [../platform/architecture.md](../platform/architecture.md) and records its progress in
[progress.md](progress.md).

## 1. What exists today

Inspected on 10 December 2026: every remote branch and open pull request of the four repositories. The newest work is
on the `claude/intelligent-archimedes-ciivnu` branches; `main` of the monorepo has not moved since 9 December.

| Repository | What it is | Relevance |
|---|---|---|
| `ArabicDiraco/ArabicDiraco` (monorepo) | .NET 9 API (`src/`), Arabic Diraco website with the DIRACO corporate pages (`apps/web`, SvelteKit), older DIRACO site in the retired style (`apps/diraco`), admin (`apps/admin`, Nuxt), SDKs (`packages/`) | Everything new is built here |
| `ArabicDiraco/ArabicDiraco.auth` | auth.diraco.com: Angular site, Express API (api.auth.diraco.com), PostgreSQL (Neon), Auth0 Universal Login, and the SSO SDK `@arabicdiraco/sso` | The central identity. Not replaced |
| `ArabicDiraco/DIRACO-api` | An older copy of the monorepo API under the former "W1" names | Out of date; this plan builds in the monorepo. Deploy the API from the monorepo, or re-import the copy, so the two don't drift |
| `ArabicDiraco/ArabicDiraco.kitpack` | Brand kit | Logos and fonts for product themes |

### Identity today

- **Central identity (auth.diraco.com).** Users sign in with Auth0 Universal Login or a local password; the service
  has password reset, profile, login history and audit. Each website is registered as an *SSO application* with an id,
  a hashed client secret and exact callback hosts (registered with a command-line script). The protocol is the
  service's own authorization-code flow: `state`, PKCE (S256 only), a consent screen that remembers grants, scopes
  `profile email phone role`, a `userinfo` call that reports revoked access or disabled accounts, and a central logout
  redirect. It is not OpenID Connect (no ID token, no discovery document) and issues no refresh tokens; apps re-check
  the user instead. MFA exists only as an Auth0 policy; the service has no MFA of its own.
- **apps/web** signs in through that SDK (still under its old package name `@prysel/sso`), keeps its own sessions in
  Turso keyed by the central user id, and re-checks the user every few minutes. It never sends a user identity to the
  API.
- **The .NET API** has its own `Users` table with password hashes and JWT sign-in, used by the admin panel and the
  seeded staff accounts. It has no link to the central identity.

### Content, permissions and hosts today

- The **Sites** module stores per-site settings, navigation, footer, SEO and translations (`Sites`), pages made of
  sections (`SitePages`) and entries (`SiteEntries`), keyed by a site key such as `diraco`.
- The **permission engine and tamper-evident audit** of platform phase 1 check every CMS call and record every change.
- The API accepts only `api.diraco.com` and `api.diraco.ae` as host names in production and allows a fixed list of
  browser origins.

## 2. Decisions

1. **auth.diraco.com stays the only place where people sign in.** No product gets a password form, user table or
   identity provider of its own. Products use the existing SDK, server-side.
2. **Each product is its own SSO application** at auth.diraco.com, with its own callback hosts and its own consent
   grant, so access to one product says nothing about another.
3. **One platform user per central identity, linked, not copied.** (Phase 3) The API's `Users` table gets
   `IdentityProvider` and `ExternalSubjectId` (the central user id). Such accounts have no password; their name and
   e-mail are refreshed from the central service, and they are closed when the central service reports access revoked.
   Staff accounts with passwords keep working and can be linked later. This matches the requested model
   (`User.identity_provider_id`) without a second identity store.
4. **The API, not the website, exchanges the sign-in code.** (Phase 3) A product site forwards the one-time code and
   PKCE verifier to `POST /api/v1/identity/sso/exchange`. The API checks that the callback address belongs to a
   verified domain of that product, exchanges the code at auth.diraco.com with the product's client secret, links the
   user, checks product membership and issues a short-lived access token for that product plus a rotating refresh
   token (the API already rotates refresh tokens). So the API never takes a website's word for who a user is, and
   client secrets never leave the API. Secrets are stored encrypted (ASP.NET Data Protection), never shown again.
5. **Membership is separate from identity.** (Phase 4) `ProductMemberships (user, product, status, role,
   permissions)`. Signing in to one product creates no membership anywhere else; a product decides whether a first
   sign-in creates a pending, active or no membership.
6. **One portal app serves every product domain.** `apps/portal` (SvelteKit, server-rendered) reads the host name of
   each request, resolves the product through the API, and renders that product's template. It keeps one session
   per product domain in host-only cookies and calls the API server-to-server (backend for frontend), so browsers on
   product domains never call the API directly and no per-domain CORS is needed. `apps/web` stays the Arabic Diraco
   site; diraco.com and other existing sites can be listed in the registry as products served by their own app.
7. **No hard-coded domains.** Every host is a row in the domain registry. The match is exact after normalising
   (lower case, port and trailing dot removed, international names in punycode). A product can have several domains;
   one is primary and the others can redirect to it.
8. **Domain check proves routing and TLS.** The API requests `https://{host}/.well-known/diraco-portal`, which the
   portal answers with the product it resolved for that host. A match proves DNS points at the portal; the TLS
   handshake gives certificate validity, issuer and expiry. A background worker re-checks every six hours. Proof of
   ownership by a DNS TXT record is not built: domains are added by DIRACO's own administrators, and it would need a
   DNS library.
9. **Templates and themes are versioned data, components are code.** (Phase 5) A template defines layout regions,
   navigation, dashboard layout and which compiled component variant fills each slot; a theme is a set of design tokens
   (colours, type, radii, shadows, motion). Both have drafts, published versions and rollback. A product pins a
   template version and a theme version, so publishing a new version never changes an approved product until it is
   moved to that version. The portal's base components follow the structure of `DESIGN.md`; each product's colours
   and fonts come from its theme. No uploaded code runs.
10. **Business modules use typed tables, not the generic CMS collections.** (Phase 7) Insurance (policies, coverage,
    claims, premiums, providers) and car finance (vehicles, agreements, instalments, payments, settlement quotes) get
    their own tables, services, endpoints, permissions and admin screens. Every row carries `ProductId` and the
    customer's user id. Money is `numeric`, balances are computed by backend services from an append-only ledger in
    database transactions, never in a browser.
11. **One authorization engine.** Products, memberships and modules become resources of the phase 1 engine
    (`products`, `product:{key}`, `product:{key}:{module}`). Product administrators get rules limited to their
    products. Every customer query is filtered by product and owner on the server, and a record that isn't yours
    answers 404, so ids can't be probed.

## 3. Layers

| Layer (from the brief) | Component | Phase |
|---|---|---|
| 1. Domain resolution | Domain registry, `GET /api/v1/products/resolve`, portal `hooks.server.ts` | 1 |
| 2. Central identity | auth.diraco.com + identity link and code exchange in the API | 3 |
| 3. Product registry | `Products`, `ProductDomains`, product settings, module catalogue | 2 |
| 4. Templates and themes | Versioned templates and themes, theme studio in the admin | 5 |
| 5. Shared UI components | Component library compiled into the portal, tokens per theme | 5 |
| 6. Business modules | Insurance, car finance; later investment and finance | 7 |
| 7. Customer portal engine | `apps/portal` dashboards per product | 6 |
| 8. Central authorization | Phase 1 permission engine + product memberships | 4 |
| 9. API and service layer | Existing REST API with typed SDK (`client.products.*`) | all |
| 10. Central administration | Product Management Center and product workspaces in `apps/admin` | 2, 8 |
| 11. AI and automation | Platform phases 3–5; AI product generator | 9 |
| 12. Monitoring and audit | Phase 1 audit; domain and SSL checks; platform phase 7 | 1, 10 |

## 4. Data model

Phase 1–2 (built now):

- `Products`: `Id`, `Key` (unique, e.g. `insure`), `Name`, `Description`, `Status` (draft, active, maintenance,
  retired), `TemplateKey`, `ThemeKey`, `DashboardKey`, `SiteKey` (content from the Sites module), `AuthAppId` (the
  product's SSO application), `ModulesJson`, `SettingsJson` (SEO defaults, analytics, support contacts, languages),
  `MaintenanceMessage`, timestamps and who changed it.
- `ProductDomains`: `Id`, `ProductId`, `Host` (unique), `IsPrimary`, `RedirectToPrimary`, `Kind` (platform subdomain
  or custom), `Status` (active, disabled), check results (`CheckStatus`, `CheckedAtUtc`, `CheckError`,
  `ConnectedAtUtc`), TLS (`SslStatus`, `SslExpiresAtUtc`, `SslIssuer`).

Later phases: `Users.IdentityProvider` and `ExternalSubjectId` (3); `ProductSsoClients` (3, encrypted secret);
`ProductSessions` (3); `ProductMemberships` (4); `ProductTemplates`, `ProductTemplateVersions`, `ProductThemes`,
`ProductThemeVersions` (5); module tables (7).

## 5. Security

| Risk | Measure |
|---|---|
| Forged `Host` header | Only registered, active domains resolve; anything else gets a 404 page. The API's own host list is unchanged because the portal calls it by the API's name |
| Session theft across products | Host-only, `Secure`, `HttpOnly`, `SameSite=Lax` cookies per product domain; nothing is set on `.diraco.com`, so a weaker sibling subdomain can't read another product's session |
| Open redirects after sign-in | Callbacks only on verified domains of the same product; return paths are relative |
| One customer reading another's data | Server-side product, membership and owner filters on every query; 404 for other people's records; audit on changes and on document downloads; PostgreSQL row-level security on module tables as a second line (phase 10) |
| Wrong balances | Calculations only in backend services over the ledger, inside transactions; money as `numeric`; ledger rows append-only |
| Leaked client secrets | Kept in the API, encrypted at rest, shown once; never sent to a browser |
| Design changes breaking a live product | Products pin template and theme versions; changing them is audited and can need approval |

## 6. Research additions

The projects of the platform brief are compared in [../platform/research.md](../platform/research.md) (Payload, n8n,
LangGraph, Keycloak, Grafana and others). Two references are new for this brief (read 10 December 2026):

| Project | Licence | Latest | Security advisories | Decision | Why |
|---|---|---|---|---|---|
| vercel/platforms | No licence file (the LICENSE link answers 404 and the sidebar shows none) | No releases; about 405 commits | not reviewed | **Build** (concepts only, no code) | Without a licence nothing may be copied. Its idea, a request hook that maps the host or subdomain to a tenant record, is the same as decision 7; it keeps tenants in Redis and relies on Vercel for custom domains, which we don't use |
| OpenFGA | Apache-2.0 | v1.23.1, 10 Dec 2026 | 4 pages; 23 Nov 2026: incorrect authorization during timeouts (High), with conditional wildcards (Moderate), in ListUsers with exclusions (Moderate) | **Build** (reference) | A strong relationship-based engine with a .NET SDK, but it would be a second authorization server next to the phase 1 engine, while the brief asks for one engine. Its model (user — relation — object, e.g. member of product) is how memberships are designed in phase 4 |

Keycloak and ZITADEL remain rejected as identity providers: auth.diraco.com stays the identity, as the brief requires.

## 7. Roadmap

The phases of this brief come first, because they define the people and product model the remaining platform phases
build on. Each phase ends with tests on the in-memory database and PostgreSQL, a browser run, an entry in
[progress.md](progress.md), and a commit to the pull request.

| Order | Phase | Includes |
|---|---|---|
| 1 | **Products 1–2: domain engine and product registry** | Registry, resolution, domain and TLS checks, Product Management Center, portal app that serves products by host name |
| 2 | Products 3–4: identity and membership | Identity link, code exchange, product sessions, refresh rotation, central logout, memberships and product permissions. Also the user parts of platform phase 2: suspension, sessions and devices, sign-in history (read from the auth service), data export. Needs a small change in ArabicDiraco.auth: an authenticated endpoint to register product SSO applications |
| 3 | Products 5: templates and themes | Versioned templates and themes, theme studio, preview on desktop and phone |
| 4 | Products 6–8: portals, modules, workspaces | Customer dashboards, insurance and car finance modules, product admin workspaces, product switcher |
| 5 | Platform 3–5, Products 9 | Automation engine, model gateway, agents; the AI product generator (proposals only, approval before anything is created) |
| 6 | Platform 6–9 | AI developer workflow, monitoring and recovery, knowledge, business operations |
| 7 | Products 10 + Platform 10 | Row-level security, load and security tests, backups, governance overview |

## 8. Open points for the owner

- **Hosting the portal.** The portal needs a Node server (or serverless functions) and TLS for every product domain.
  Nothing is deployed until you say so.
- **Auth service change.** Registering a product's SSO application from the admin needs a new, authenticated endpoint
  in ArabicDiraco.auth (phase 3). Until then an application is registered with its existing script.
- **No example products.** Neither the demo data nor migrations create products: each one is created in the admin, so
  nothing in the registry is invented.
