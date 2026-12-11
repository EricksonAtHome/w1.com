# DIRACO Enterprise Infrastructure 2.0: technical architecture

Status: living document, updated with every enterprise phase. Last update: 10 Dec 2026 (phases E0–E2).
Gap analysis and roadmap: [gap-analysis.md](gap-analysis.md). Progress per phase: [progress.md](progress.md).

This document describes the target architecture and the decisions behind it. It builds on the platform engine
([platform architecture](../platform/architecture.md)) and the product registry ([products](../products/architecture.md)),
and does not replace them.

## 1. Principles

1. **One platform, bounded contexts.** One API (`src/`), one PostgreSQL database, one admin. Inside it, each business
   area is a bounded context with its own tables, service, API routes, permissions and admin pages. Contexts talk
   through services and events, never by writing each other's tables.
2. **The API is the source of truth.** Balances, prices, eligibility, statuses and launch readiness are computed on
   the server. Front ends display what the API returns.
3. **One authorization engine.** Every request, approval, automation and AI action goes through
   `CmsAccessService` (roles, rules, conditions, temporary roles, delegations). No front-end-only checks.
4. **Everything important is audited** through `CmsAudit` into the tamper-evident audit chain, with before and after
   values where it makes sense.
5. **Money is never a float.** Amounts are integers in minor units with an ISO 4217 currency. Posted entries are
   immutable; corrections are new entries.
6. **Legal before launch.** Building a feature never makes DIRACO allowed to offer it. A product can only go live when
   its operating legal entity is set and its regulatory register is satisfied.
7. **Open source where it fits, as isolated services or libraries.** No complete competing platform runs inside the
   platform. Each choice is recorded in §9 with its reason.
8. **Additive changes.** Existing features, authentication and design stay as they are. New tables come through
   versioned migrations (`CmsMigrator`), each idempotent and recorded once.

## 2. Bounded contexts

| Context | Owns (tables) | Service / routes | Permission resources | Phase |
|---|---|---|---|---|
| Platform core | CMS, roles, grants, approvals, audit chain, modules | `Cms*Service`, `/api/v1/cms/*` | `system.*`, `collection:*`, `security.*` | Done |
| Products | `Products`, `ProductDomains` | `ProductService`, `/api/v1/products` | `products`, `product:{key}` | Done |
| **Legal** | `LegalEntities`, `RegulatoryRequirements`; `Products.LegalEntityId` | `LegalEntityService`, `RegulatoryService`, `/api/v1/legal-entities`, `/api/v1/regulatory` | `legal-entities`, `regulatory:{product}` | **E1** |
| **Ledger** | `LedgerCurrencies`, `LedgerAccounts`, `LedgerPeriods`, `LedgerJournalEntries`, `LedgerJournalLines` | `LedgerService`, `/api/v1/ledger` | `ledger.currencies`, `ledger:{entity}` | **E2** |
| Identity and membership | Shared identity link, `ProductMemberships`, consent | auth.diraco.com + API | `product:{key}.members` | E3 |
| Integrations and notifications | Integration registry, credential references, deliveries, templates | Integration hub | `integrations`, `notifications` | E4 |
| Billing | Plans, subscriptions, invoices, credit notes, refunds, dunning | Billing service | `billing:{entity}` | E5 |
| Compliance and risk | Verifications, screenings, cases, rules, scores | Compliance service | `compliance:{product}` | E6 |
| Car finance / Insurance / Investment | Own tables per engine (`CarFinance*`, `Insurance*`, `Investment*`) | One service per engine | `carfinance:{product}` etc. | E7 |
| Documents | Private storage, versions, templates, signatures | Document service | `documents:{product}` | E8 |
| Support, CRM, marketing | Tickets, interactions, leads, campaigns | One service each | per product | E9 |
| Organization | Departments, teams, positions, employees | Org service | `org.*` | E10 |
| Analytics | Separate analytics store fed by events | BI service | `analytics:*` | E11 |

The CMS's JSON collections stay for content and administrator-defined data. Money, contracts, compliance evidence and
customer financial records always get their own typed tables.

## 3. Legal entities and the regulatory gate (E1)

**Legal entity:** a company that operates products, for example DIRACO UAE or DIRACO Netherlands. Each has a key,
legal name, country (ISO 3166-1 alpha-2), registration and tax numbers, address, functional currency (ISO 4217),
fiscal year start month, time zone and status. A product is operated by exactly one legal entity
(`Products.LegalEntityId`). Each entity has its own ledger (E2) and, later, its own tax and billing settings.

**Regulatory register:** per product and jurisdiction (ISO 3166-1 alpha-2, optionally with a subdivision such as
`AE-DU`). Each requirement has a category (`licence`, `legal_review`, `registration`, `policy`, `other`), the
regulator, a reference, evidence reference, whether it's required for launch, a status and a review:

```
open ──decide──▶ approved | rejected | not_applicable ──edit──▶ in_review ──decide──▶ …
  ▲                          │
  └────── reopen (with a reason) ◀─┘
```

There is no separate submit step: a new item starts `open` and can be decided straight away. A decided item can't be
decided again (`ALREADY_DECIDED`); it is either reopened with a reason, or edited, which sends it to `in_review` and
clears the previous review.

- A requirement counts as **satisfied** when it is `approved` and not past `ValidUntilUtc`, or `not_applicable`.
- **Four eyes:** the person who decides can't be the one who created the requirement or last changed it, and the
  decision must be taken by a person, never an AI agent or an automation. Deciding and reopening need `manage` on
  `regulatory:{product}`; editing needs `update`. Rejecting or marking not applicable needs a note.
- The same second-person rule and `manage` apply to weakening the register: making a launch requirement optional,
  or removing one. An item that ever had a decision can't be removed (`REQUIREMENT_DECIDED`).

**Launch gate** (`ProductService.LaunchBlockers`), checked when a product moves to `active`:
1. An active primary domain (existing rule).
2. An active operating legal entity.
3. Every launch requirement satisfied.
4. If an enabled product module is marked `Regulated` (the future insurance, car finance and investment modules), an
   approved `legal_review` requirement for the product.

The admin shows the same list as a readiness checklist on the product, so nobody has to guess why a launch is refused.
Putting a live product into maintenance is never blocked. The gate is a control, not legal advice: the register
records that counsel reviewed the product; it doesn't decide that DIRACO may offer it.

## 4. Financial core (E2)

**Currencies** (`LedgerCurrencies`): ISO code, name, minor units (0–4), active. Seeded: AED, EUR, USD, GBP, SAR (2),
KWD, BHD (3), JPY (0). Administrators can add more.

**Chart of accounts** (`LedgerAccounts`): per legal entity, a unique code, name, type (`asset`, `liability`, `equity`,
`income`, `expense`), optional fixed currency, active flag. A starter chart can be created in one action, once, on an
empty chart (`CHART_EXISTS` otherwise). Creating or changing accounts and the starter chart need `manage` on
`ledger:{entity}`, so a bookkeeper who may post can't also reshape the chart. Balances are shown as debit − credit.

**Periods** (`LedgerPeriods`): one per entity and month. `open` → `closed` (can be reopened with `manage`) → `locked`
(final). A period opens on its own when the first entry posts into a month that has none, so nobody has to create
months in advance; administrators can also open one ahead. Nothing posts into a period that is closed or locked, and
a draft can't be dated in one either. A period with drafts can't be closed (`PERIOD_HAS_DRAFTS`).

**Journal entries** (`LedgerJournalEntries` and `LedgerJournalLines`):

- An entry belongs to one entity and one period, has a date, description, reference, an optional source
  (`manual` or a module and its record id) and a status (`draft` → `posted`).
- Each line has an account, a debit **or** a credit in minor units of the line's currency, and, when that currency
  differs from the entity's functional currency, the exchange rate (`numeric(28,10)`), its source and date. One line
  holds at most 10,000,000,000,000.00 in either currency; a conversion that would exceed it is refused with a field
  error, never an overflow.
- The functional amount of every line is computed on the server from the original amount and the rate, rounded half
  away from zero to the functional currency's minor units, and stored. The entry must balance in the functional
  currency; with one currency it must also balance in that currency.
- **Posting** assigns the entry number (per entity, gap-free in posting order), checks the period, the accounts and
  the balance, and freezes the entry. Posting needs `publish` on `ledger:{entity}`.
- **Corrections** are reversing entries: a new posted entry with every line's debit and credit swapped, linked to the
  original. An entry can be reversed once.
- **Database guard (PostgreSQL):** triggers refuse `UPDATE` and `DELETE` of posted entries and their lines, and
  inserting lines into a posted entry. Historical amounts and rates can't change, even by a direct database write.

**Reports, computed on the server:** trial balance per entity and date range (sums in functional currency, with
debit = credit check; every account with activity is listed, even when its balance is zero) and account ledger with
running balance. Later phases add statements (income statement,
balance sheet), receivables and payables.

**How other contexts will post (not built yet):** product engines and billing will keep their own business records
and call a `LedgerService.PostFromSourceAsync` with a source key and id, inside their own unit of work. Today only
manual entries exist. The ledger never contains product logic.

**API conventions:** create endpoints return `201 Created`; validation errors return `400` with a field map;
state conflicts return `409` with a code (`ENTRY_POSTED`, `ENTRY_REVERSED`, `PERIOD_LOCKED`, …).

## 5. Identity and data isolation (from E3)

- One DIRACO identity per person, held by auth.diraco.com; the API keeps a linked user row, never a second password
  store for customers. Requires the auth-repository change awaiting owner approval.
- Customer-facing rows carry `LegalEntityId` and `ProductId`. Every query in a customer context filters by the
  signed-in user's membership, decided on the server; client-supplied user or product ids are never trusted.
- PostgreSQL row-level security policies are added on customer tables in the production-readiness phase, as a
  second line behind the API checks.
- Sensitive personal fields are encrypted at the application level with keys from a key store.

## 6. Integration hub and events (E4)

- **Outbox:** the API already has an outbox table. Every context publishes domain events (`product.launched`,
  `ledger.entry.posted`, …) in the same transaction as its change; workers deliver them to webhooks, automations and
  the analytics feed.
- **Integration registry:** each external service (payments, banks, KYC, email, SMS, e-signature) is registered with
  its type, product scope, status and a **credential reference** to a secret store. Secrets are never stored in the
  database in clear text, never returned by the API and never sent to front ends.
- **Health:** each integration has a health check and a delivery log with retries.

## 7. Analytics separation (E11)

Analytics never run heavy queries on the operational database. Events and nightly extracts feed a separate store
(ClickHouse when volume needs it; a PostgreSQL read replica before that). Aggregates are computed per legal entity and
product and only shown to people allowed to read the underlying context.

## 8. Security model

- Authorization: one engine, deny by default, `not found` instead of `forbidden` where existence itself is sensitive
  (products, entries of entities a user can't read).
- Four eyes on regulatory decisions and, from E5, on payments and refunds above a threshold.
- AI agents use the same engine with their own actor type, can only propose, and every proposal goes through
  approvals (platform phases 4–5).
- Secrets come from environment variables or a secret store; the audit chain key must be set in production.

## 9. Technology decisions

| Decision | Choice | Reason |
|---|---|---|
| Ledger | Own implementation in the API | Needs to post atomically with product records in the same database and transaction; ERPNext (GPL-3.0, Python) and Kill Bill (Java service) would add a second system of record and a second copy of customers |
| Billing engine | Decide in E5: own billing tables first; Kill Bill (Apache-2.0) only if subscription complexity grows | Kill Bill is a separate JVM service with its own database |
| CRM | Own Customer 360 on platform data; Twenty not embedded | Twenty's core is AGPL and keeps its own customer database (duplicate user system) |
| E-signature | Documenso as a separate service or its hosted API, behind the integration hub | AGPL-3.0: run it unmodified as its own service; it never shares code with the API |
| BI | Apache Superset (Apache-2.0) as a separate service reading the analytics store | No AGPL obligations, mature permissions |
| Analytics store | PostgreSQL replica first, ClickHouse (Apache-2.0) when volume needs it | Avoids a new database until it's needed |
| Data pipelines | Outbox events and SQL extracts; Airbyte not adopted | Licence unclear (MIT / ELv2) and a critical advisory in Oct 2026 |
| Observability | OpenTelemetry SDK (already in the API) → OTel Collector (Apache-2.0) → Prometheus/Grafana; Sentry for errors | Standard, vendor-neutral |
| Authorization | Existing platform engine; OpenFGA evaluated again if relationship-based rules grow beyond it | Engine already covers RBAC, ABAC, delegation and approvals |
| Workflows and AI orchestration | Platform phases 3–5 own implementation; n8n not embedded (Sustainable Use licence), LangGraph concepts only | Licence and isolation |

## 10. Change log

- **10 Dec 2026, E0–E2 (admin):** admin pages for legal entities, the regulatory register, the product launch
  checklist and the general ledger; corrections above to match what was built (no submit step, `manage` for the
  chart, automatic periods, line limit, trial balance rows, 201 responses).
- **10 Dec 2026, E0–E2:** document created; legal entities, regulatory register and launch gate (E1); currencies,
  chart of accounts, periods, journal entries with posting, reversal, trial balance and database guard (E2).
