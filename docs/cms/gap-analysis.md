# Enterprise Website Operating System — gap analysis

Date: 10 December 2026. Scope: the 17 areas of the EWOS brief, measured against the code on branch `claude/intelligent-archimedes-ciivnu` (API in `src/`, admin in `apps/admin`, website in `apps/web`). The earlier CMS plan is in [architecture.md](architecture.md); progress is tracked in [progress.md](progress.md).

Legend: **Exists**: works today. **Partial**: something usable exists but misses key parts. **Missing**: nothing to build on.

## 1. Area by area

| # | Area | Status | What exists | What is missing |
|---|---|---|---|---|
| 1 | Universal control center, resource registry | Partial | One admin with sidebar, command palette, modules for news, podcasts, audio, radio, books, users, websites, media, payments, developers | No registry: menu, routes and permissions are hard-coded per screen. Modules can't be added, disabled or configured without code. No customers, companies, orders, domains, notifications management |
| 2 | Visual website studio | Partial | Block editor for corporate pages (hero, text, split, cards, contacts, collection, notice, call to action), translations | No live preview, no drag and drop, no tree, no style/spacing/typography inspector, no responsive editing, no undo/redo, no revisions, no templates |
| 3 | Component marketplace and studio | Missing | Fixed block types in code | No component schema, registry, versions, permissions or publishing |
| 4 | Universal dynamic data engine | Missing | `SiteEntry` has a free-form `FieldsJson` per entry, without schema or validation | No user-defined collections, field types, validation, relationships, generated API or admin screens, schema versioning |
| 5 | Workflow automation | Missing | Transactional outbox, background workers, webhooks for developer apps | No triggers, conditions, actions, workflow editor, history or retries for user-defined workflows |
| 6 | Business logic studio | Missing | — | No rule engine, rule definitions or execution logs |
| 7 | Universal search and command center | Partial | `Ctrl/⌘+K` palette: pages, quick actions, content search through the API | Not permission-aware, no collections, settings, logs or records, few contextual actions |
| 8 | AI administration assistant | Missing | — | Everything; needs an AI provider key in the environment and an approval/proposal flow |
| 9 | Permission and security center | Partial | JWT sign-in, fixed role enum and policies, rate limiting, security headers, upload validation, audit log, MFA services, device sessions | No custom roles, no resource/collection/field/document/environment permissions, no security dashboard, no login history screen |
| 10 | Environment and deployment manager | Missing | Separate `appsettings` per environment, health endpoints | Only one environment exists in practice (local); no hosting yet for the API |
| 11 | Database and system explorer | Partial | Background job screen, system health screen | No schema browser, migration history, query performance or storage overview |
| 12 | Performance and observability | Partial | Serilog logs, health checks, API usage events, metrics class | No dashboards, trends, alerts or error-rate views in the admin |
| 13 | Content operations | Partial | Articles: draft/published, scheduled publishing. Sites: published flag | No drafts for website content, no versions, compare, rollback, locking, approval chains, expiry, archiving or ownership |
| 14 | Plugin and extension architecture | Missing | — | No module registry, lifecycle, dependencies, configuration schema or compatibility checks |
| 15 | Universal dashboard | Partial | Dashboard with platform counters | Not customisable, no widgets, no automation/security/approval data |
| 16 | API-first architecture | Partial | Versioned REST API, Swagger, rate limiting, TypeScript SDK, consistent error shape from the exception middleware | No generic CRUD/filter/sort API, no schema endpoint, controllers return several error shapes |
| 17 | Admin design system | Partial | Design tokens with light and dark values, buttons, cards, tables, modal, palette | No dark-mode switch, few shared components (menus, toasts, empty/error states), no documented system |

## 2. Database relationships that matter for the platform

- `Users` is the hub: content (articles, podcasts, books), media, payments, sessions and audit rows point to it. Roles are an enum column on `Users`.
- `Sites` → `SitePages`, `SiteEntries` (cascade delete). Blocks, navigation and translations are JSON stored as **text**, so they can't be indexed or queried.
- `AuditLogs` is immutable (enforced in `SaveChangesAsync`) and indexed on time only.
- Developer platform: `DeveloperAccounts` → `DeveloperApplications` → `ApiKeys`, `WebhookEndpoints` → `WebhookDeliveries`.
- There are **no EF migrations**: tables are created from the model on an empty database, later tables with idempotent statements.

## 3. Authentication and API review

- Sign-in issues JWTs with the role as a claim; the admin trusts whatever role the API returns and lets any signed-in user open it; the API enforces access per endpoint with role policies. That stays as is; the new permission engine adds finer checks on top.
- Errors: the exception middleware returns `{ success: false, error: { code, message }, requestId }`, but many controllers return `BadRequest(new { error })` instead. New endpoints use the middleware shape and add field-level `details`.

## 4. Performance bottlenecks found

- The website calls the Sites API on every request for corporate pages, without caching.
- `sitemap.xml` makes four API calls (up to 300 items) on every request, without caching.
- JSON in website tables is plain text: no indexing, no filtering in the database.
- Audit log lookups by resource scan the table (index on time only).

## 5. Build order

Everything in the brief depends on four foundations: a way to change the database safely, a registry that new modules plug into, a permission engine every module uses, and a data engine that stores and serves structured content. Those come first.

| Priority | Capability | Why first |
|---|---|---|
| **P0 (this round)** | Versioned database migrations with history | Required by the brief and by every later module |
| P0 | Module and resource registry with lifecycle, dependencies, configuration schema and compatibility checks | Lets later modules plug in without changing the core |
| P0 | Permission engine: custom roles, resource and collection permissions, field-level rules, document conditions (attribute-based), environment limits, ownership | Every module and every API call needs it |
| P0 | Universal dynamic data engine: collections defined in the admin, field types, validation, relationships, schema versions and renames, generated API with search, filters, sort, pagination | The base for products, customers, orders, components and workflows data |
| P0 | Content operations for records: drafts, publish/unpublish, scheduled publishing, expiry, archiving, ownership, versions, compare, rollback, locking, bulk actions, audit | Needed before content can be managed safely |
| P1 | Media library, visual page studio with live preview, component registry, website globals (header, footer, theme), forms, SEO and redirects | Builds on P0 |
| P1 | Workflow engine (event triggers, conditions, actions, retries, history) | Uses P0 events and permissions |
| P2 | Business rules, security center screens, observability dashboards, database explorer, customisable dashboard, command center actions | Uses P0 and P1 data |
| P3 | AI assistant (proposals only, approval and rollback), environment and deployment manager | Needs an AI provider key and a hosted API; built on versions and audit |

Pages, layouts, headers, footers, themes and components are planned as collections and globals on the same engine, so they get permissions, versions and the API without separate infrastructure.
