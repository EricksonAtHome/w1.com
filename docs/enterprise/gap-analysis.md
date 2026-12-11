# DIRACO Enterprise Infrastructure 2.0: gap analysis

Date: 10 Dec 2026. Scope: every repository this platform consists of, checked on its newest branch:

| Repository | Newest work | What it is |
|---|---|---|
| `ArabicDiraco/ArabicDiraco` | `claude/intelligent-archimedes-ciivnu` (PR #3), ahead of `main` | Monorepo: .NET 9 API (`src/`), public website (`apps/web`), old corporate site (`apps/diraco`), admin (`apps/admin`), product portal (`apps/portal`), TypeScript SDK |
| `ArabicDiraco/ArabicDiraco.auth` | `claude/intelligent-archimedes-ciivnu` (PR #4) | Central identity at auth.diraco.com: Express + PostgreSQL backend, Angular frontend, SSO SDK |
| `ArabicDiraco/DIRACO-api` | `claude/intelligent-archimedes-ciivnu` (PR #1) | One-commit copy of the monorepo's API under its old `W1.*` names |
| `ArabicDiraco/ArabicDiraco.kitpack` | `claude/peaceful-ramanujan-b60icm` | Brand kit (logo, colours, fonts); no code this brief needs |

Related plans this analysis builds on: [CMS](../cms/architecture.md), [platform](../platform/architecture.md) (research of 27
projects in [research.md](../platform/research.md)), [multi-product](../products/architecture.md). Target architecture
for this brief: [architecture.md](architecture.md).

**Legend** for every requirement: **Done** (implemented and tested), **Partial**, **Missing**, **External** (needs an
outside provider or service), **Legal** (needs legal or regulatory review before it may be used). A requirement can
carry more than one.

## 1. Existing functionality inventory

**Identity (ArabicDiraco.auth):**
- Users with profile, role (`user`/`admin`) and active flag.
- Password login, password reset by code, and Auth0 login.
- SSO for registered applications: authorization code with PKCE, consent per application, user info, logout redirect.
- Login history and its own audit log.
- Admin user management (list, create, edit, delete).
- SDK `@arabicdiraco/sso`.
- **Not there:** MFA, organizations, refresh tokens, device or session management.

**API (monorepo `src/`):**

| Area | What exists |
|---|---|
| Content and media | News, podcasts, radio, audio, books, media upload and processing, moderation, social, search, recommendations |
| Website content | Sites, pages, entries, translations (the CMS behind diraco.com) |
| CMS engine (P0) | Collections designed in the admin, 16 field types, versions, drafts, scheduling, locks, bulk actions |
| Authorization and audit (platform phase 1) | Permission engine (roles, rules, field and record conditions), temporary roles, delegations, approvals, actors (user, AI, automation, system), tamper-evident audit chain, security events |
| Module registry | Platform modules with settings, dependencies, on/off |
| Products (phases 1–2) | Product and domain registry, domain and TLS checks, resolution by host, Product Management Center, portal |
| Developer platform | Developer accounts, OAuth applications, API keys, webhooks with deliveries, API usage events, idempotency records, request signatures |
| Money (inherited media platform) | `Payment`, `FinancialTransaction`, creator subscriptions, earnings, payouts, promotions; decimal amounts, single currency per row, no ledger |
| Users (API's own) | `Users` table with password login, refresh tokens, devices, playback sessions, preferences, notification preferences |
| Messaging | In-app notifications, push stub, email that only writes to the log |
| Operations | Outbox, background workers, feature flags (configuration), OpenTelemetry metrics meter, Serilog, health checks, 8 runbooks, CI (build, tests, vulnerable-package check, Docker images) |

**Front ends:**
- Public website `apps/web`.
- Admin `apps/admin`: the CMS, platform phase 1 screens and the Product Management Center.
- Portal `apps/portal`: serves every product by host name.
- `apps/diraco`: the old corporate site, now replaced by pages in `apps/web`.

## 2. Requirement classification

### 1. Enterprise financial core

| Requirement | Status | Notes |
|---|---|---|
| Double-entry bookkeeping, chart of accounts, journal entries, general ledger | Missing → **phase E2** | `FinancialTransaction` is a single-sided log |
| Accounts receivable / payable | Missing | Built on the ledger (E5) |
| Financial statements, reporting | Missing | Trial balance in E2; statements after receivables (E5) |
| Accounting periods, reconciliation | Missing (periods → E2) | `ReconciliationService` exists for the media economy only |
| Audit history | Partial | Audit chain exists; ledger postings use it from E2 |
| Customer payments, refunds, reversals, disputes, failed payments | Missing · External | No real payment provider is integrated (see §4) |
| Recurring payments, installments, payment schedules, outstanding balances | Missing | Belong to billing (E5) and the product engines (E7) |
| Multi-currency with original currency, rate and conversion metadata; minor units | Missing → **E2** | Existing rows are `decimal` with a currency string |
| Revenue, expense, cash-flow, receivables, profitability, customer financial reports | Missing | After E5 |

### 2. Product financial engines

| Requirement | Status | Notes |
|---|---|---|
| Car finance: applications, agreements, valuation, profit/interest, schedules, settlement, late payments, statements | Missing · Legal · External (valuation data) | E7; separate module and tables |
| Insurance: products, policies, renewals, premiums, coverage, claims, cancellations, refunds, documents, providers | Missing · Legal · External (insurers) | E7 |
| Investment: accounts, products, investor profiles, transactions, valuations, performance, statements, disclosures | Missing · Legal | E7. Note the current legal notice on diraco.com says DIRACO doesn't manage third-party funds or offer regulated services; an investment product for customers contradicts that and needs legal review first |
| Engines kept apart, balances only from verified records | Design rule | See architecture.md §3 |

### 3. CRM / Customer 360

| Requirement | Status | Notes |
|---|---|---|
| One customer profile across products | Missing | Needs the identity link (products phase 3) |
| Memberships, organizations, contracts, policies, vehicles, agreements, payments, tickets, documents | Missing | Assembled from the modules that own them (E3–E9) |
| Preferences | Partial | API has user and notification preferences |
| Consent records | Missing | E3 (needed before marketing) |
| Timeline across products | Partial | Audit chain records changes; a customer timeline view is missing |
| Segmentation, lifecycle (lead → customer → inactive) | Missing | E9 |
| Access by product and organization | Partial | Permission engine supports it; customer records don't exist yet |

### 4. Contract and document management

| Requirement | Status | Notes |
|---|---|---|
| Templates, generation, versioning, expiry, renewal reminders | Missing | E8 |
| Electronic signatures, signature status | Missing · External | Documenso as a separate, unmodified service, or a commercial provider (§8) |
| Permissions, sharing, secure downloads, audit | Partial | Media storage (S3) and the permission engine exist; no private documents with signed, expiring links |
| Linked to customer, organization, product, contract | Missing | E8 |

### 5. Compliance, KYC and risk

| Requirement | Status | Notes |
|---|---|---|
| Identity and business verification, KYC, AML, sanctions, PEP screening | Missing · External | Only through real providers; nothing is simulated |
| Risk classification, review queues, approvals, case management, escalation, reporting | Missing | E6; approvals engine exists |
| Record provider, status, time, reference, reviewer, decision, evidence | Missing | E6 data model |
| Policies per jurisdiction | Missing | Legal entities and jurisdictions → **E1** |
| Regulatory requirements register per product and jurisdiction; licence checks before launch | Missing → **E1** | Today any product can be put live with no check |

### 6. Risk and fraud detection

| Requirement | Status | Notes |
|---|---|---|
| Suspicious activity, payment patterns, failed payments, login anomalies, duplicates, account changes | Partial | `AbuseEvent`, security events and refusals are logged; no rules, scores or cases |
| Risk scoring, configurable rules, alerts, cases, review, escalation, resolution | Missing | E6 |
| AI recommends only; no automated high-impact decisions | Design rule | Approvals engine enforces it for AI actors |

### 7. Customer support

| Requirement | Status | Notes |
|---|---|---|
| Tickets, notes, assignment, routing, priority, SLA, escalation, attachments, history, resolution, surveys | Missing | E9 |
| Support per product, central oversight | Missing | Uses product resources (`product:{key}`) in the permission engine |

### 8. Marketing and sales

| Requirement | Status | Notes |
|---|---|---|
| Leads, pipeline, campaigns, segmentation, conversion, attribution, CAC | Missing | E9 |
| Landing pages | Partial | CMS pages and product portal render pages |
| Offers, discount rules, referrals | Partial | `Promotion` exists for the media platform only |
| Email campaigns, automation | Missing · External | Needs an email provider (E4) |
| Consent and unsubscribe | Missing | E3 |

### 9. Integration hub

| Requirement | Status | Notes |
|---|---|---|
| Registry, status, configuration, credential references, health | Missing → E4 | `ISecretProvider` reads environment variables only |
| Webhooks, subscriptions, delivery history, retries, error logs | Partial | Developer-platform webhooks with deliveries and retries exist |
| Rate limits | Partial | API rate limits exist; not per integration |
| Secrets never in front ends | Done | Rule followed; checked in reviews |
| Secret storage and rotation | Missing · External | Needs a vault (cloud secret manager); §9 |

### 10. Organization and employees

| Requirement | Status | Notes |
|---|---|---|
| Companies, departments, teams, employees, managers, positions | Missing | E10. Legal entities come first in **E1** |
| Internal permissions, temporary and delegated access | Done | Platform phase 1 |
| Department workspaces | Partial | Admin groups exist; workspaces per department in E10 |
| Onboarding, offboarding, internal notifications | Missing | E10 |

### 11. Business intelligence

| Requirement | Status | Notes |
|---|---|---|
| Dashboards (company, product, revenue, customers, retention, support, risk) | Partial | Content analytics only |
| Custom dashboards and reports, filters, export, scheduling | Missing | E11 |
| Analytics separated from operations, pipelines, permission-aware aggregates | Missing | E11; outbox events are the pipeline source |

### 12. AI business agents

| Requirement | Status | Notes |
|---|---|---|
| CFO, operations, compliance, customer intelligence, product architect agents | Missing | Platform phases 4–5 (model gateway, agents); need the data from E2–E9 |
| Through central authorization and audit | Done (foundation) | AI actors exist in the permission engine and audit |

### 13. Notifications

| Requirement | Status | Notes |
|---|---|---|
| In-app notifications, push | Partial | In-app works; push is a stub |
| Email, SMS | Missing · External | Email only writes to the log |
| Templates, languages, preferences, delivery status, retries, history, scheduling, per product | Partial | Preferences exist; the rest is E4 |

### 14. International

| Requirement | Status | Notes |
|---|---|---|
| Legal entities with their own business, accounting, permission and regulatory settings | Missing → **E1** | |
| Countries, currencies | Missing → E1 (countries), E2 (currencies) | |
| Languages, localized templates | Partial | English and Arabic content; localized documents missing |
| Localized domains | Done | Product domains (.com, .ae) |
| Tax configuration per country | Missing · Legal | E5 |
| Data residency | Missing · External | Hosting decision; one region today |

### 15. Billing and subscriptions

| Requirement | Status | Notes |
|---|---|---|
| Plans, one-time and recurring billing, invoices, credit notes, refunds, discounts, cycles, dunning, history | Missing · External | E5. Creator subscriptions exist but charged nothing until this change (§4) |
| Kept apart from loan schedules and insurance premiums | Design rule | Separate modules (architecture.md §3) |

### 16. Continuity and disaster recovery

| Requirement | Status | Notes |
|---|---|---|
| Runbooks, incident procedures | Partial | 8 runbooks |
| Backup monitoring and verified restores, RTO/RPO, failover, dependency map, continuity plan | Missing · External | E12; depends on the hosting choice |

### 17. Observability

| Requirement | Status | Notes |
|---|---|---|
| Metrics, structured logs | Partial | OpenTelemetry meter and Serilog |
| Traces, collector, dashboards, AI costs, workflow metrics | Missing | E12 with the OpenTelemetry Collector |

### 18. API governance

| Requirement | Status | Notes |
|---|---|---|
| Versioning, documentation | Partial | `/api/v1`, OpenAPI, API reference |
| Ownership, service registry, consumers per API, deprecation policy | Missing | E12 |
| Permissions, usage analytics, rate limits, webhook security | Partial | Developer platform covers API keys, usage events and signed webhooks |
| Service-to-service authentication | Missing | Needed when the portal calls private APIs (phase 3) |

### 19. Quality and releases

| Requirement | Status | Notes |
|---|---|---|
| Unit, integration tests; dependency scanning | Done | CI runs them |
| PostgreSQL test run in CI, end-to-end tests, migration validation, security tests | Partial | Run locally each phase; not in CI |
| Preview environments, controlled rollouts, rollbacks, deployment history, release approvals | Missing · External | Depends on hosting |
| Feature flags | Partial | Configuration-based flags |

### 20. Administration workspaces

| Workspace | Status |
|---|---|
| Domain management, product management | Done (phases 1–2) |
| User management, security center, database management (collections), global configuration (modules) | Partial |
| Template studio, organizations, Customer 360, finance, insurance, car finance, investment, contracts, compliance, risk, CRM, sales and marketing, support, integration hub, automation, AI agents, AI governance, BI, employees, API management, monitoring, backup and recovery, releases | Missing |
| Platform overview | Partial (dashboard) |

### 21. Open-source evaluation

See §8.

### 22. Governance rules

Most are in force already: one authorization engine, audit chain, approvals for high-impact actions, and identity
checks on the server only. Two gaps remain:
- **Client-supplied IDs:** this analysis found two places where the API trusted a client-supplied value or ID; both
  were fixed (§4).
- **Duplicate user systems:** see §3.

## 3. Duplicate functionality

| Duplicate | Risk | Recommendation |
|---|---|---|
| `DIRACO-api` repository is a copy of the monorepo API | Fixes made in one don't reach the other; the security fixes of §4 are only in the monorepo | Keep the monorepo as the single source; archive `DIRACO-api` or turn it into a build of the monorepo. **Owner decision** |
| Two user stores: auth service `users` and the API's `Users` (own passwords, refresh tokens) | Two places to attack and to keep in sync | Products phase 3 links API users to central identities; API password login is then switched off for customers |
| Two SSO packages: `@prysel/sso` (web) and `@arabicdiraco/sso` (auth repo) | Drift | Keep `@arabicdiraco/sso`; move the web app to it in phase 3 |
| Two audit logs in the API: legacy `AuditLog` and the CMS audit chain | Gaps in the tamper-evident trail | Write legacy audit events into the chain (platform phase 2) |
| Two role systems: `UserRole` policies and the permission engine | Inconsistent access | Planned in platform phase 2 |
| Three website front ends: `apps/web`, `apps/diraco`, `apps/portal` | Maintenance | `apps/diraco` is replaced; remove it once the owner confirms |
| Money: `Payment`/`FinancialTransaction` (media platform) and the new ledger | Two truths for balances | The media economy posts into the ledger once billing exists (E5); until then it records nothing in production |
| Two webhook mechanisms (developer platform, payments) | Different signing rules | Integration hub (E4) owns inbound and outbound webhooks |

## 4. Security gaps

**Found in existing code and fixed in this change:**

| Finding | Severity | Fix |
|---|---|---|
| `POST /api/v1/payments` marked any amount as paid without a payment provider, with the provider chosen by the client, and credited creator earnings that can be paid out | High | The server decides the provider. Without a connected provider, or in production with the simulated one, every payment is refused |
| Creator subscriptions recorded a charge and creator earnings without any payment | High | Same check before a subscription is created |
| `GET /api/v1/payments/{id}` returned any payment to any signed-in user | High (data exposure) | Only the payer, the creator paid, or an administrator; others get 404 |
| Payment webhooks accepted any signature except the literal text `invalid_signature` | High | HMAC-SHA256 with the configured secret, compared in constant time; production refuses webhooks without a secret |
| The MFA check accepted any six digits (unused, but a trap) | Medium | Always refuses; MFA belongs to the identity service |
| Email "sending" wrote password-reset and verification tokens to the log | High wherever logs are shared | Tokens are logged only in development and tests |

**Still open:**
- **Email:** no email provider is connected, so the API's own password reset can't reach users. Fix with the identity
  link (phase 3) and an email provider (E4).
- **Secrets:** they only come from environment variables, with no rotation. A vault is needed before payment,
  KYC or bank keys exist (E4).
- **Sensitive fields:** there's no field-level encryption, retention policy or data export. These are required before
  any customer financial or identity data is stored (E3, E6).
- **Legacy admin pages** still use role policies (platform phase 2).
- **`DIRACO-api` copy:** it hasn't received any of these fixes.
- **Auth service:** no MFA, no refresh-token rotation, no device list (phase 3, in the auth repository).

## 5. Financial architecture gaps

The platform has no accounting model. The `FinancialTransaction` table is a single-entry log with `decimal` amounts,
no account, no counter-entry, no period and no exchange-rate data. Everything in §1 of the brief needs a ledger first:

1. **Money:** each amount stores an integer in minor units and its currency (ISO 4217 exponent). An amount in
   another currency keeps its original value, the rate, the rate's source and its date.
2. **Ledger:** belongs to one legal entity, with one functional currency per entity. It has a chart of accounts with
   types (asset, liability, equity, income, expense).
3. **Journal entries:** each balances in the entity's currency. A posted entry is never edited; it's corrected only by
   a reversing entry. The database refuses updates and deletes of posted lines.
4. **Periods:** open, closed or locked. Nothing posts into a closed period.
5. **Product engines** (loans, policies, investments) and billing keep their own business records and post to the
   ledger through one service. The ledger never computes product logic, and no front end computes balances.

Phase E2 builds steps 1–4. Step 5 comes with each engine.

## 6. Product architecture gaps

- **Identity and membership:** products have no sign-in or membership yet (products phases 3–4). It's the
  prerequisite for every customer-facing engine.
- **Legal and regulatory:** products have no link to a legal entity, a jurisdiction or a regulatory review. Anyone
  allowed to publish could put "insurance" live (E1 closes this).
- **Business modules:** product modules exist as a concept (the content module); insurance, car finance and investment
  modules don't.
- **Theming:** template and theme switching is missing (products phase 5).

## 7. Integration opportunities

| Need | Approach |
|---|---|
| Payments | Provider adapter behind `IPaymentAvailability`/a payment gateway interface (Stripe, Checkout.com, Network International for the UAE) |
| KYC, AML, sanctions, PEP | Provider adapters with stored references and evidence (e.g. Sumsub, Onfido, ComplyAdvantage); choice depends on jurisdictions |
| E-signature | Documenso run unmodified as a separate service, or a commercial provider |
| Email and SMS | Provider adapters (e.g. Postmark/SES for email, Twilio/Unifonic for SMS) through the notification center |
| Vehicle valuation, insurers, banks | Per-jurisdiction adapters through the integration hub |
| Accounting export | Export of ledger journals to an external accounting system if the finance team keeps one |
| Analytics | Outbox events → analytics store; Superset for internal dashboards |
| Telemetry | OpenTelemetry Collector in front of whichever backend hosting provides |

## 8. Open-source evaluation

Earlier research: 27 projects in [platform/research.md](../platform/research.md); the products plan covered Vercel
Platforms, OpenFGA, Keycloak, Payload, n8n, LangGraph and Grafana. New for this brief (read 10 Dec 2026 from each
repository's licence file, releases and security advisories; licence readings are not legal advice):

| Project | Licence | Activity | Runs on | Advisories | Decision |
|---|---|---|---|---|---|
| Documenso | AGPL-3.0 | v2.22.0 (Nov 2026), active; outside contributions paused | TypeScript, Prisma, PostgreSQL, SMTP | 1 (High, Oct 2026) | **Run unmodified as a separate service** if self-hosted e-signature is wanted; never modify or embed it in the closed platform (AGPL §13). Compare with a commercial provider first |
| ERPNext | GPL-3.0 | v16.63 (Dec 2026), very active | Python/Frappe, MariaDB, heavy | ~150 (mostly Moderate, missing per-company checks) | **Not adopted.** A second ERP with its own users, permissions and ledger would duplicate the platform; its per-company authorization history is a poor fit for multi-entity finance. Use as a reference for chart-of-accounts and period design |
| Twenty | AGPL-3.0 core, commercial "Enterprise" files, MIT SDK | v2.70 (Dec 2026), very active | NestJS, PostgreSQL, Redis | ≥10, incl. two Critical in 2026 | **Not adopted.** Customer 360 must use the platform's identity, permissions and product isolation; a separate CRM would hold a second customer database. Reference for timeline and pipeline UX |
| Apache Superset | Apache-2.0 | Release 6.1 (May 2026), active master | Python/Flask, React, multi-service | 0 on GitHub | **Candidate for E11** internal dashboards, reading a separate analytics store with row-level security. Not for customer-facing figures |
| ClickHouse | Apache-2.0 | Very active | C++, single binary to cluster | 7 (latest Moderate, 2025) | **Candidate for E11** when event volume outgrows PostgreSQL. Start with PostgreSQL views and a read replica |
| Airbyte | Not verified (badges show MIT and ELv2) | Very active | Java/Python, Kubernetes, heavy | 2 (one Critical RCE, Oct 2026) | **Not adopted.** Licence unresolved, heavy, recent critical RCE; the outbox already delivers the platform's own events |
| Kill Bill | Apache-2.0 | 0.25.7 (Nov 2026), slow | JVM + relational DB, plugins | 0 | **Deferred to E5.** A separate JVM billing system would duplicate customers, invoices and the ledger; decide at E5 against building billing on the ledger. Its catalog and dunning model is the design reference |
| OpenTelemetry Collector | Apache-2.0 | v1.73 (Dec 2026), active | Go, single binary | 4 (High DoS Nov 2026, fixed in current release) | **Adopt in E12**, pinned to a patched release |
| OpenFGA | Apache-2.0 (earlier research) | Active | Go + database | n/a | **Not adopted now.** The permission engine already does RBAC/ABAC with approvals and audit; revisit if relationship-based sharing grows beyond it |
| n8n, LangGraph | See platform research | | | | n8n (Sustainable Use Licence): may be self-hosted for internal use and call the API, never embedded in the product. LangGraph (MIT): reference for the agent orchestrator, which is built in .NET so every tool call passes the permission engine |

## 9. Database architecture recommendations

- **One PostgreSQL** for operations, as today; no new database until E11 analytics.
- **Prefixed tables per bounded context** in the current schema, in the existing PascalCase naming:
  - `Ledger*` for the financial core.
  - `LegalEntities` and `RegulatoryRequirements` for the legal context.
  - Later `Compliance*`, `CarFinance*`, `Insurance*`, `Investment*`, `Billing*`, `Crm*`, `Support*`, `Document*`.
- **No generic table for unrelated business entities.** The CMS's JSON collections are for content and
  administrator-defined data, never for money, contracts or compliance evidence.
- **Money columns** are `bigint` minor units plus `char(3)` currency. Rates are `numeric(28,10)` with their source and
  date.
- **Immutability:**
  - Posted ledger lines, audit rows and compliance decisions are protected by database triggers as well as by the API
    (the audit chain already works this way).
  - Corrections are new rows.
- **Isolation:**
  - Every customer-facing row carries `legal_entity_id` and `product_id` where it applies.
  - Row-level security policies come in the production-readiness phase, in addition to the API checks.
- **Analytics** read a replica or an exported store, never the primary under load.
- **Migrations:**
  - They go through the versioned migrator (`CmsMigrator`), in order, and are recorded once each.
  - Destructive changes need a reviewed migration and a backup verified by restoring it.

## 10. Implementation roadmap

Priority order: security, data integrity, legal safety, then dependencies.

| Phase | Content | Depends on | Status |
|---|---|---|---|
| **E0** | Security fixes in existing payment, webhook, MFA and email code (§4) | — | **Done** (this change) |
| **E1** | Legal entities and jurisdictions; regulatory requirements register per product and jurisdiction; product launch blocked until every required item is approved | Products 1–2 | **Done** (this change) |
| **E2** | Financial core: currencies, chart of accounts per entity, periods, balanced journal entries in minor units with exchange-rate data, posting and reversal, trial balance and account ledger, database guard | E1 | **Done** (this change) |
| E3 | Identity link and product memberships (products 3–4), customer profile foundation, consent records, field encryption for personal data | Auth repository change (owner approval) | Next |
| E4 | Integration hub (registry, credential references in a vault, health), notification center with email/SMS providers | Vault choice | |
| E5 | Billing: payment provider, invoices, receivables, credit notes, refunds, dunning, tax per entity; media-platform payments post to the ledger | E2, E4, provider contract | |
| E6 | Compliance center (KYC/AML with real providers, cases, review queues) and risk rules, scores and cases | E3, E4, provider contracts | |
| E7 | Product engines: car finance, insurance, investment, each in its own module, posting to the ledger | E2, E5, E6, legal approval per product | |
| E8 | Documents and contracts: private storage, versions, templates, e-signature | E4 | |
| E9 | Support, CRM and marketing | E3, E4 | |
| E10 | Organization and employees, department workspaces | E1 | |
| E11 | BI: analytics store, dashboards, reports | E2–E9 data | |
| E12 | Observability, backup verification and DR, release management, API governance | Hosting choice | |
| E13 | AI business agents (proposals only, through approvals) | Platform phases 4–5, data from E2–E9 | |

**Owner decisions needed:**
- **E3:** approve the change to ArabicDiraco.auth.
- **Duplicate API:** decide what happens to `DIRACO-api`.
- **Providers:** choose payment, KYC, email/SMS and e-signature providers.
- **Hosting:** choose hosting, which settles data residency, backups and previews.
- **Legal review:** have counsel review each financial product and jurisdiction before E7.
