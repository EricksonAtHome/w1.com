# DIRACO 3.0: architecture audit, technology evaluation and roadmap

Date: 10 Dec 2026. Covers two briefs received together:

- **DIRACO 3.0, Autonomous Enterprise Intelligence & Global Operating System** (21 sections).
- **Ultimate Open-Source Enterprise Platform Integration** (17 sections, including the mandatory GitHub Technology
  Registry in §13 and licence governance with an SBOM in §14).

Both extend what is already built. This audit builds on, and does not repeat, the earlier analyses:

| Earlier document | What it covers |
|---|---|
| [`docs/cms/architecture.md`](../cms/architecture.md) | CMS engine (collections, fields, versions, media, pages) |
| [`docs/platform/architecture.md`](../platform/architecture.md), [`research.md`](../platform/research.md) | Operating-system brief; research of 27 open-source projects |
| [`docs/products/architecture.md`](../products/architecture.md) | Multi-domain, multi-product platform; Vercel Platforms, OpenFGA, Keycloak |
| [`docs/enterprise/gap-analysis.md`](../enterprise/gap-analysis.md) | Enterprise 2.0 brief; ERPNext, Twenty, Documenso, Superset, ClickHouse, Airbyte, Kill Bill, OpenTelemetry |

Repositories checked on their newest branches: `ArabicDiraco/ArabicDiraco` (PR #3, ahead of `main`),
`ArabicDiraco/ArabicDiraco.auth` (PR #4), `ArabicDiraco/DIRACO-api` (PR #1), `ArabicDiraco/ArabicDiraco.kitpack`
(brand kit only).

## 1. Status legend (implementation register)

The briefs ask for these statuses. They are used in every table below.

| Status | Meaning here |
|---|---|
| **Not started** | Nothing exists yet |
| **In progress** | Some parts exist; listed under "what is missing" |
| **Implemented** | Code exists and builds, but is not covered by tests and a browser run |
| **Tested** | API, database, permission checks, admin screens and automated tests exist and pass, plus a local browser run on desktop and phone |
| **Production ready** | Tested **and** running on real hosting with backups verified by a restore, monitoring and real providers. **Nothing is production ready yet**: the platform runs nowhere (hosting not chosen) |
| **Blocked** | Needs an owner decision, an outside provider or a legal review first |

## 2. What exists today (inventory)

| Area | What works | Status |
|---|---|---|
| Identity (auth.diraco.com) | Users, password and Auth0 login, password reset, SSO with PKCE for registered apps, consent, login history | Tested in its own repo; no MFA, organizations, refresh tokens or sessions. Linking products to it is **Blocked** (owner approval of the auth repo change) |
| Permission engine | Roles, rules with field and record conditions, temporary roles, delegations, approvals, actors (user, AI, automation, system), one check for every endpoint | Tested |
| Audit | Before/after values, actor, approval id, tamper-evident HMAC chain, database guards, search and CSV/JSON export | Tested |
| **Execution governance (new, G1)** | Impact classes, approvers per class, dual authorization, final votes guarded in the database | Tested (see §6) |
| CMS | Collections designed in the admin, 16 field types, versions, drafts, scheduling, locks, media, pages and blocks, shared menu and footer | Tested |
| Products and domains | Product and domain registry, domain/TLS checks, host resolution, portal app, page templates | Tested |
| Legal entities | Entities, jurisdictions, regulatory register, launch gate with four-eyes approval | Tested |
| General ledger | Currencies, chart of accounts per entity, periods, balanced entries in minor units with FX data, posting, reversal, trial balance, account statements, database guard | Tested |
| Module registry | Modules with settings, dependencies, on/off | Tested |
| Developer platform | OAuth apps, API keys, webhooks with deliveries, usage events, idempotency, request signatures | Implemented (older code, partly tested) |
| Events | Transactional outbox with background workers | Implemented; no schema registry, versions or dead-letter view |
| Search | Content search (news, podcasts, books) | Implemented; not permission-aware across modules, no semantic search |
| Operations | Health checks, OpenTelemetry meter, Serilog, 8 runbooks, CI (build, tests, vulnerable-package check, Docker images) | Implemented; no hosting, no restore tests |

## 3. DIRACO 3.0 requirements against what exists

| § | Requirement | Status | What exists / what is missing |
|---|---|---|---|
| 1 | Executive Intelligence Center | Not started | Data sources partly exist (entities, products, ledger, approvals, audit). An executive view must come **after** the data it summarizes; every figure must link to its source rows. AI summary needs the model gateway (§6) |
| 2 | Corporate governance and holding | In progress | Legal entities and regulatory register exist. Missing: parent/subsidiary hierarchy with ownership percentages, directors, shareholders, representatives, board resolutions (can reuse approvals), governance calendar, intercompany agreements, consolidation |
| 3 | Global treasury | Not started; **Blocked** for bank feeds | Ledger gives cash accounts per entity. Missing: bank account registry (no credentials stored), cash position, forecasts with labelled assumptions. Bank integrations need a licensed provider (owner choice) |
| 4 | Decision intelligence | Not started | Needs data (E5–E9) and the model gateway. Recommendations must be stored apart from decisions, with sources, assumptions and confidence |
| 5 | Scenario simulator | Not started | Must run on copies, never on the ledger. Depends on ledger and billing data |
| 6 | AI agent organization | In progress | Actor type `ai`, AI proposals through approvals and the permission engine exist. Missing: agent registry (identity, purpose, tools, budgets, model config), model gateway, orchestration, cost tracking |
| 7 | Autonomous operations | In progress | Scheduler, outbox, approvals exist. Missing: workflow engine (platform phase 3), process discovery |
| 8 | Partners and suppliers | Not started | Needs organizations in identity (E3) for a partner portal |
| 9 | Digital identity and wallet | **Blocked** | Depends on E3 (auth repo change, owner approval) and private document storage (E8) |
| 10 | Data governance | In progress | Field-level permissions, audit, personal-data erasure on audit rows exist. Missing: data catalog, classification labels enforced in API and AI tools, lineage, retention jobs, consent records |
| 11 | Product lifecycle | In progress | Product statuses (draft, live, maintenance, retired) and launch gate exist. Missing: stages Idea → … → Retirement with owner, business case, assumptions |
| 12 | Enterprise risk register | Not started | Missing entirely; no outside provider needed |
| 13 | Security Operations Center | In progress | Security events, access-denied logging, vulnerable-package check in CI. Missing: SOC dashboard, access reviews, vulnerability tracking, incident records, secret scanning |
| 14 | Enterprise service management | Not started | Approvals can carry change requests; no tickets or SLAs |
| 15 | Enterprise search | In progress | Content search exists. Missing: one permission-filtered index across modules; semantic search |
| 16 | Event bus | **Tested** (G5) | Event catalogue with versioned JSON Schemas, 9 events from 6 modules, one delivery per consumer, retries, dead letters, audited replay, Event log in the admin. See `docs/platform/events.md` |
| 17 | Platform simulator | Not started | Needs a separate environment with synthetic data; depends on hosting |
| 18 | Global administrator experience | In progress | Admin has CMS, security, products, legal, ledger. Switching between holding and subsidiaries comes with §2 |
| 19 | Open-source research | Tested | Earlier documents plus §5 below |
| **20** | **Execution governance** | **Tested (G1)** | See §6 |
| 21 | Implementation rules and register | In progress | This document is the register; kept up to date per phase |

## 4. Open-source integration brief against what exists

| § | Requirement | Status | Notes |
|---|---|---|---|
| 1 | Multi-domain infrastructure | Tested | Products phases 1–2, portal, templates |
| 2 | Central identity | **Blocked** | E3 needs the auth repo change. OpenFGA, Casbin, Keycloak, ZITADEL, Logto evaluated; none replaces the existing auth service |
| 3 | CMS and visual builder | In progress | CMS tested; visual drag-and-drop studio not built |
| 4 | Automation engine | Not started | Platform phase 3 |
| 5 | AI agent infrastructure | In progress | See DIRACO 3.0 §6 |
| 6 | ERP and CRM | Not started | E9, E10 |
| 7 | Financial infrastructure | In progress | Ledger tested; billing (E5) and product engines (E7) not started |
| 8 | Documents and contracts | Not started | E8 |
| 9 | Compliance and security | In progress | Regulatory register tested; KYC/AML **Blocked** on provider choice |
| 10 | BI and data | Not started | E11 |
| 11 | Monitoring | In progress | Health checks and metrics meter; no collector or dashboards (needs hosting) |
| 12 | Global administration | In progress | One admin app; product workspaces come with E7 |
| **13** | **GitHub Technology Registry** | **Tested (G2, 11 Dec 2026)** | Admin `/technology`; approvals for integration and licence acceptance |
| **14** | **Licence governance and SBOM** | **Tested (G2, 11 Dec 2026)** | CycloneDX SBOM and licence gate in CI; SBOM import in the admin |
| 15 | Platform architecture layers | Tested (core), others in progress | Core, Business, Experience, Intelligence, Infrastructure map to the phases below |
| 16–17 | Development rules and execution | Followed | Migrations, tests, docs, no unapproved deploys |

## 5. Technology evaluation (projects not covered before)

Read on 10 Dec 2026 from each repository's licence file, releases and published security advisories, through a read
-only web fetch. Nothing was cloned, installed or run. Licence readings are not legal advice. Projects already
evaluated are in the documents listed at the top.

**Decisions:** **Build** = implement inside the platform, the project is only a reference; **Connect** = may run as a
separate, unmodified service behind an API; **Adopt** = add as a library behind our own interface; **Reject** = not
suitable now.

| Project | Licence | Latest release | Advisories (most recent) | Runs on | Decision | Why |
|---|---|---|---|---|---|---|
| refine | MIT | @refinedev/core 5.0.12 (Apr 2026) | none published | React admin framework | **Reject** | Our admin is Nuxt/Vue; a second admin framework would duplicate it |
| Logto | MPL-2.0 | v1.47.0 (7 Dec 2026) | 4 pages; High 7 Dec 2026 (password-hash DoS) | Node + PostgreSQL | **Reject** | Would be a second identity service next to auth.diraco.com, which must be kept |
| Odoo | LGPL-3.0 (community) | branch 20.0, no GitHub releases | none on GitHub | Python + own database | **Reject** | Second ERP with its own users, permissions and ledger |
| Chatwoot | MIT core; `enterprise/` under a commercial licence | v4.20.3 (2 Dec 2026) | 4; Moderate Jul 2026 | Rails | **Connect** (candidate for E9 support inbox) | Only the MIT core, unmodified, as a separate service; customer identity stays in the platform |
| Plane | AGPL-3.0 | v1.5.1 (25 Nov 2026) | 13 pages; High 30 Nov 2026 (stored XSS) | Django, Node, PostgreSQL, Redis, RabbitMQ | **Reject** | Project management is not in scope; AGPL and a heavy stack |
| Lago | AGPL-3.0 | v1.58.0 (8 Dec 2026) | none published | Ruby, Go, PostgreSQL, Redis, Kafka | **Reference** for E5 | AGPL; billing must post to our ledger. Its usage-metering model is a design reference |
| Actual | MIT | v26.12.0 (1 Dec 2026) | Moderate 5 Dec 2026 (logs bank credentials) | Node | **Reject** | Personal budgeting app, not enterprise finance. Its advisory confirms our rule: never log or store bank credentials |
| DocuSeal | AGPL-3.0 with §7(b) terms | 3.4.2 (7 Dec 2026) | High 19 Nov 2026 (DoS in Docker images) | Rails | **Connect** (E8 alternative to Documenso) | Only unmodified, as a separate service; compare with a commercial e-signature provider first |
| Wazuh | GPL-2.0, parts AGPL-3.0 | v4.14.11 (25 Nov 2026) | 12 pages; High 9 Dec 2026 (file write via syslog) | C/C++, Python, Wazuh Indexer | **Connect** (later, SOC) | Host security monitoring needs hosting first; run unmodified and patched |
| DefectDojo | BSD-3-Clause | 3.6.0 (7 Dec 2026) | 10 pages; High 3 Dec 2026 (cross-product findings) | Django, PostgreSQL, Celery | **Reference** | The SOC vulnerability list is small enough to build on the existing engine; its cross-product advisory is our isolation checklist |
| TruffleHog | AGPL-3.0 | v3.100.1 (23 Nov 2026) | Moderate 8 Oct 2026 (CI command injection) | Go CLI | **Replaced by gitleaks** (MIT, G2) | Planned as a CI tool; gitleaks does the same history scan under MIT, so no AGPL tool is needed |
| Infisical | MIT except `ee/` | v0.167.23 (4 Dec 2026) | none published | Docker + PostgreSQL | **Candidate** for E4 vault | Store integration credentials outside the app database. Decide with hosting (a cloud secret manager may be simpler) |
| OWASP ASVS | CC-BY-SA-4.0 | 5.0.0 (May 2025) | n/a | Standard | **Adopt as checklist** | Security verification checklist for the production-readiness phase |
| Metabase | AGPL-3.0; `enterprise/` commercial | v0.65.9 (8 Dec 2026) | Critical 28 Oct 2026, High 19 Nov 2026 | JVM | **Reject** | Superset (Apache-2.0) was already chosen as the E11 candidate |
| Langfuse | MIT except `ee/` | v4.97.0 (10 Dec 2026) | 4; Moderate Jan 2026 | Web + worker, ClickHouse, PostgreSQL, Redis | **Candidate** (AI phase) | LLM tracing and cost tracking; first store usage in our own tables, connect Langfuse only if needed |
| Qdrant | Apache-2.0 | v1.20.3 (1 Dec 2026) | Critical 22 Oct 2026 | Rust, single container | **Deferred** | Start semantic search with pgvector inside PostgreSQL; consider Qdrant when volume needs it, on a patched release |
| Elasticsearch | AGPL-3.0 / SSPL / Elastic Licence 2.0 | 9.6.0 (7 Dec 2026) | none on GitHub | JVM, heavy | **Reject** | Licence choice and weight; PostgreSQL full-text covers current needs |
| Meilisearch | MIT core; BUSL-1.1 enterprise parts | v1.60.1 (10 Dec 2026) | none published | Rust binary | **Deferred** | Only the MIT core could be used; not needed while PostgreSQL search suffices |
| pgvector | PostgreSQL licence (permissive) | no GitHub releases | n/a | PostgreSQL extension | **Adopt later** (search phase) | Semantic search in the existing database, so permissions and row filters apply in one place |

**Licence rule for every future integration:** AGPL, SSPL, BUSL and "enterprise" folders may never be linked into or
modified inside the closed platform. They may only run unmodified as separate services, and only after the owner
accepts the licence terms. This rule becomes a check in the Technology Registry (G2).

## 6. G1: execution governance (DIRACO 3.0 §20) — Tested

**What it does:**
- **Impact classes:** every operation that can need approval has a fixed class in code: low, medium, high or critical.
  An administrator can't lower an operation's class by changing data.
  - Critical: delete a collection with all its records; lower the approvers for a class.
  - High: post or reverse a journal entry; change a product's status; delete a draft product; delete a record; give a
    role for a limited time.
  - Medium: publish, unpublish, archive and unarchive a record.
  - Ordinary actions: read → low; create and edit → medium; publish, manage and delete → high.
- **Approvers per class:** each class says how many different people must approve (1–3). Critical can never go below
  2. The person who asked never counts. Two or more is dual authorization.
- **Stricter applies at once, looser needs others:** raising the number applies straight away and is audited with
  before and after. Lowering it needs a reason and becomes a critical approval request that two other people must
  approve.
- **Votes:** each approver's decision is a separate row. One rejection ends the request. The same person can't vote
  twice (unique index plus a check), and two people deciding at the same moment can't both "finish" it (concurrency
  token). Votes can't be changed or deleted, also not directly in the database (PostgreSQL triggers).
- **Requests keep their rules:** a request stores its class and the number of approvers it needs when it is made.
  Requests made before this change got their operation's class (migration backfill) and keep one approver.
- **Only a person decides:** an AI agent, an automation or the system may propose a change, but can't approve or
  reject one, even when acting for someone who could. Such an attempt is refused and audited.
- **Every step is audited:** request, each vote, execution, policy change.

**Where:** `Application/Cms/CmsGovernance.cs` (classes, policy service, the "lower" operation),
`Application/Cms/CmsApprovals.cs` (votes, impact on requests), migration `20261210_08_execution_governance`, API
`GET/PUT /api/v1/cms/governance`, admin pages `security/governance` and `security/approvals`, permission resource
`security.governance` (read, manage; never delegated).

**Tests:**
- 349 unit tests (adds floors, action classes, every operation has a valid class and a readable label).
- 121 integration tests on the in-memory database and 121 on PostgreSQL 16. New: the policy lists every operation and
  keeps the floors; stricter applies at once and looser waits for two other people; one rejection ends a request;
  three approvers can be required; an AI agent or automation acting for the super admin can't decide; direct UPDATE,
  DELETE and TRUNCATE of votes are refused on PostgreSQL.
- Admin: 6 unit tests; type check at the 12 old errors in untouched files.
- Browser run on desktop and iPhone size, three people: super admin raised "high" to 2; admin asked to lower it (no
  reason → refused; with reason → critical request); admin could not approve their own request; super admin approved
  (1 of 2); a third person with the Governance role approved → applied. A listener got "You do not have permission".
  No sideways scrolling on the phone.

**Not done in G1:**
- Ordinary role rules ("needs approval for publish") still use one approver unless their action maps to a class with
  more; per-collection classes are not configurable.
- Payments, transfers and identity-policy changes are in the critical class description but those operations don't
  exist yet; they must register as critical when they are built.
- Approval notifications are in-app only (no email; no email provider yet).

## 7. Duplicate infrastructure

| Duplicate | Risk | Recommendation |
|---|---|---|
| `DIRACO-api` repository (copy of the API under old names) | Security fixes made here are not in it | **Owner decision:** archive it, or keep it in sync. Recommended: archive |
| Users in the API and users in auth.diraco.com | Two places for identity | E3 links them: auth.diraco.com stays the identity, the API keeps a profile per identity |
| `apps/diraco` (old corporate site) | Its pages now live in `apps/web` | Remove after the owner confirms nothing there is still used |
| Approvals and the future service desk | Two request systems | Service requests (G7) reuse approvals for anything that changes data |

## 8. Security review (new points)

- **Governance itself is governed:** lowering approvers is critical and needs two others; raising is immediate. The
  governance permission can't be lent through delegations.
- **No AI shortcut:** AI and automation proposals still go through approvals; an AI or automation actor can't approve
  or reject (checked in the service, tested, audited when tried).
- **Concurrency:** two approvers at the same moment can't double-execute a request.
- **Open-source intake:** advisories read for this audit show recurring patterns we already guard against: cross
  -tenant data in findings (DefectDojo), stored XSS in editors (Plane), credentials in logs (Actual), command injection
  in CI output (TruffleHog). The Technology Registry (G2) will require an advisory check before any integration.
- **Still open from before:** hosting, backups with restore tests, secret vault, MFA in identity, real email provider.

## 9. Prioritized roadmap

Order: security and governance first, then data integrity, then things that need no outside party, then the rest.
Phases from the earlier plans (E3–E13, platform phases 2–10, products phases 3–10) keep their content; the G phases
are the DIRACO 3.0 additions, slotted in by dependency.

| Phase | Content | Depends on | Status |
|---|---|---|---|
| **G1** | Execution governance: impact classes, approvers per class, dual authorization, final votes | Approvals | **Tested** |
| **G2** | GitHub Technology Registry (repos, licences, releases, advisories, classification, integration lifecycle with approvals) and SBOM generated in CI; secret scanning in CI | G1 | **Tested** |
| **G3** | Corporate structure: holding hierarchy, ownership, directors, shareholders, representatives, board resolutions through approvals, governance calendar (switching between holding and subsidiaries, intercompany and consolidation follow in G3b) | E1, G1 | **Tested** |
| G4 | Enterprise risk register: risks with owner, severity, probability, impact, mitigation, review dates, evidence; dashboard per entity and product | G3 | |
| **G5** | Event registry on the outbox: event types with versioned schemas, idempotent consumers, dead-letter view, history | — | **Tested** |
| G6 | Data governance: catalog of collections and tables, classification labels enforced by the API and AI tools, retention jobs, consent | E3 for consent | |
| E3 | Identity link and product memberships, organizations | **Owner approval of the auth repo change** | Blocked |
| G7 | Service management: internal requests, incidents, change requests (reusing approvals), SLAs | G5 | |
| E4–E8 | Integration hub and vault, notifications, billing, compliance and risk scoring, product engines, documents | Provider choices, legal review | Blocked on owner decisions |
| G8 | Partners and suppliers, partner portal | E3 | |
| G9 | Treasury: bank account registry, cash position from the ledger, forecasts with labelled assumptions; transfers only through critical approvals | E2, E5, bank provider | |
| G10 | Scenario simulator on copies, never writing the ledger | E2, E5 | |
| G11 | AI agent registry, model gateway, orchestration, budgets and cost tracking | Platform phases 4–5, an AI provider key | |
| G12 | Decision intelligence and executive center, every figure linked to its source | Data from E5–E9, G11 | |
| G13 | Search across modules (PostgreSQL full-text, then pgvector), permission-filtered | G6 | |
| G14 | Platform simulator, SOC dashboard, observability, backups with restore tests | Hosting | Blocked on hosting |

## 10. Owner decisions needed

1. **Auth repository change** for E3 (asked several times; not done without approval).
2. **`DIRACO-api`:** archive or keep in sync.
3. **Providers:** payments, KYC/AML, email/SMS, e-signature, bank data, AI model.
4. **Hosting:** decides data residency, backups, monitoring and the simulator.
5. **Legal review** per financial product and jurisdiction before E7, G9 and any payment or investment feature.
6. **Licence acceptance** for any AGPL or source-available service before it is connected.
