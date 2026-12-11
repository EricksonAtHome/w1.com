# Enterprise operating system: architecture and roadmap

Status: 10 December 2026. This document extends [`docs/cms/architecture.md`](../cms/architecture.md) (the content and
data engine, phase P0) with the platform-wide design asked for in the "Autonomous AI Enterprise Operating System" brief.
Technology choices and licences are in [`research.md`](research.md). What has been built and tested is recorded in
[`implementation-log.md`](implementation-log.md).

## 1. Repository audit

| Area | What exists today | Where |
|---|---|---|
| Public website | SvelteKit app, house style in `DESIGN.md` | `apps/web` |
| Corporate site (DIRACO) | SvelteKit app, content from the API's Sites module | `apps/diraco` |
| Admin panel | Nuxt 4 / Vue 3, sidebar, command palette (Ctrl/⌘K), CMS screens | `apps/admin` |
| SDKs | TypeScript (used by the admin and sites), Python, Kotlin, Swift; SSO helper | `packages/` |
| API | .NET 9, Clean Architecture (Domain, Application, Infrastructure, Api), about 35 controllers under `/api/v1` | `src/` |
| Database | PostgreSQL through EF Core 9; in-memory provider for the demo and tests | `ArabicDiracoDbContext` |
| Schema changes | `EnsureCreated` for the original tables; versioned `CmsMigrator` (recorded in `CmsSchemaMigrations`) for everything new | `Infrastructure/Persistence/Cms` |
| Sign-in | Email and password (BCrypt), JWT access tokens with a role claim, refresh tokens, email confirmation, password reset | `AuthAndUsersControllers`, `User`, `RefreshToken` |
| Account roles | `UserRole` enum: User, Creator, Journalist, Editor, Moderator, Admin, SuperAdmin. `UserStatus`: Active, Suspended, Banned | `Domain/Enums` |
| Authorization | Six ASP.NET role policies (`AdminOnly`, `Editorial`, …) on the original controllers; the CMS permission engine (roles, rules, field and record access, environments) on the CMS controllers | `Program.cs`, `Application/Cms/CmsPermissions.cs` |
| Audit | `AuditLog` table written by 14 services through `IAuditService` and by the CMS through `CmsAudit`; developer platform has its own `DeveloperAuditLog` | `GovernanceEntities.cs` |
| Developer platform | Developer accounts, applications, API keys, OAuth codes and tokens, webhook endpoints and deliveries, API usage, idempotency | `DeveloperPlatformEntities.cs` |
| Background work | Six hosted services: scheduled publishing, media processing, ecosystem jobs, outbox, webhook delivery, CMS scheduler | `Api/BackgroundServices` |
| Rate limiting | Per-route ASP.NET limiters (`public`, `admin`, `cms`, …) | `Program.cs` |
| Monitoring | Health and status endpoints; Serilog to console and file | `StatusController`, `Program.cs` |
| AI | None | |

### Gaps against the brief

| Brief section | Present | Missing |
|---|---|---|
| §8 central permission engine | RBAC, resource, field, record conditions (ABAC), environments, for CMS resources | Temporary, delegated and approval-based permissions; one engine for the original controllers, AI tools and automations; organization scope |
| §13 audit and approvals | Who, what, when, IP | Actor type (user, AI, automation, system), before and after values, outcome, approval reference, tamper evidence, filtering, export. The admin's audit page calls the log "immutable", but nothing enforced that |
| §7 user control | Roles, status, password reset, refresh tokens with IP and user agent, last sign-in | Sign-in history, session list and revoke per device, MFA, lockout policy, invitations, organizations and teams, data export, retention. Refresh tokens are stored as plain values; they should be stored hashed |
| §6 automation | Outbox and webhook delivery workers | Triggers, conditions, steps, retries, history, a visual builder |
| §3–5 AI | — | Everything |
| §9–10 monitoring and recovery | Health endpoint, logs | Metrics, alerts, incidents, recovery policies |
| §11 database control | CMS schema versions, migration history | Relationship explorer, import and export, backup status |
| §12 knowledge | — | Everything |
| §15 governance | Module registry (P0) | Overview across modules, agents, workflows, credentials, schedules |

## 2. Architecture map

```
                        ┌──────────────────────── Admin panel (Nuxt) ─────────────────────────┐
                        │ command center · dashboards · data · security · approvals · audit   │
                        └───────────────▲───────────────────────────────▲─────────────────────┘
                                        │ REST /api/v1 (typed SDK)       │
┌───────────────────────────────────────┴────────────────────────────────┴───────────────────────┐
│ API (ASP.NET)  authentication (JWT) → rate limit → authorization → controllers                  │
│                                                                                                 │
│  Platform kernel (Application/Cms)                                                              │
│   ├─ Request context: who acts (user · AI agent · automation · system), for whom, environment   │
│   ├─ Permission engine: roles + temporary roles + delegations + approval rules                   │
│   ├─ Approval engine: requests → decision → execution by a registered operation                  │
│   ├─ Audit: one table, hash-chained, guarded by the database                                     │
│   ├─ Module registry: modules declare resources, menus, config, dependencies                     │
│   └─ Event bus (Phase 3): domain events → automations, webhooks, AI                             │
│                                                                                                 │
│  Modules                                                                                        │
│   data engine (P0) · security center · user control (2) · automation (3) · model gateway (4)    │
│   agents (5) · developer workflow (6) · monitoring (7) · knowledge (8) · business ops (9)       │
│                                                                                                 │
│  Existing services (news, media, podcasts, sites, developer platform, …) keep working as before │
└──────────────────────────────────────────────┬──────────────────────────────────────────────────┘
                                               │ EF Core
                                   ┌───────────▼───────────┐       optional, separate services:
                                   │ PostgreSQL (+pgvector)│       Prometheus/Grafana, Ollama,
                                   └───────────────────────┘       n8n/Activepieces, OpenHands sandbox
```

**One rule ties it together:** every way of doing something — an admin click, an API call, an automation step, an AI
tool call, an approved request — runs through the same request context, the same permission engine and the same audit
writer. AI agents and automations are actors with their own identity and least-privilege roles; they never borrow
"system" rights.

## 3. Security assessment

| Risk | Control |
|---|---|
| Privilege escalation through role editing | Only Super Administrators can create roles with full access or give out administrator roles; nobody can remove their own administrator role (P0). Delegations can never exceed what the delegator holds, and stop working when the delegator loses access (Phase 1). |
| Insider changes without a second person | Approval rules: a role can be allowed an action only with someone else's approval. Requesters cannot approve their own requests (Phase 1). |
| Tampering with history | Audit rows are chained with HMAC-SHA-256 over their content and the previous row's hash, keyed with a secret from configuration. PostgreSQL refuses to delete audit rows or change their content (Phase 1). |
| AI acting beyond its brief | Agents call only registered tools; each tool is checked as the agent's own identity, limited to the requesting user's permissions; changes become proposals that a person approves (Phases 4–5). |
| Prompt injection from content | Content read by agents is data; tools that change data always go through approval; agents never see secrets. |
| SSRF from automations | HTTP actions refuse private, loopback, link-local and IPv4-mapped addresses after DNS resolution (Phase 3). |
| Running untrusted code | No user-written code runs on the server. Modules are compiled in; conditions and transformations are declarative. The AI developer's code runs only in an isolated sandbox and arrives as a pull request (Phase 6). |
| Secrets exposure | Secrets come from environment variables or a secret store; the admin shows only names and last-four characters; audit details never include secrets. |
| Session theft | Phase 2 stores refresh tokens hashed, lists sessions per device and allows revoking them. |
| Personal data in audit | Email, IP and user agent can still be anonymised when an account is erased; they are excluded from the hash so erasure does not break the chain. |

Findings from this audit that are already fixed or scheduled:
- The audit page claimed immutability without enforcement → fixed in Phase 1.
- Refresh tokens stored as plain values → Phase 2.
- The API does not read forwarded client addresses, so behind a proxy all visitors share the proxy's address for rate
  limits → Phase 7, with trusted proxies configured explicitly (never "trust all").

## 4. Integration architecture

- **Kernel first.** New capabilities are modules (`ICmsModule`) compiled into the API. Each declares resources and
  actions; the permission engine, admin menu, command palette and governance overview pick them up automatically.
- **Original controllers** keep their role policies (backward compatible). A `[RequirePermission(resource, action)]`
  attribute lets any endpoint use the central engine; new endpoints use it, and old ones move over one by one as they
  are touched.
- **Events.** Phase 3 adds a domain-event table written in the same transaction as the change (outbox pattern, reusing
  the existing outbox worker's approach). Automations, webhooks and AI triggers subscribe to it.
- **External services** are optional and reached through adapters with timeouts, retries and health checks. The
  platform works without any of them.
- **Admin** talks only to the REST API through the typed SDK; business rules live in the API (the API is the source of
  truth).

## 5. Database impact

All changes are additive and applied by versioned migrations (`CmsMigrator`), each in its own transaction, recorded in
`CmsSchemaMigrations` and visible under System → Modules.

| Phase | Changes |
|---|---|
| 1 | `AuditLogs`: new nullable columns (actor type and id, on-behalf-of, outcome, before/after, approval id) and guard triggers. New append-only table `AuditChainEntries` (the hash chain). `CmsUserRoles`: expiry and reason. New tables `CmsAccessGrants` (delegations) and `CmsApprovalRequests`. |
| 2 | Sign-in history, sessions (hashed refresh tokens with device data), MFA factors (secrets encrypted), organizations, memberships, teams, invitations, retention policies. |
| 3 | Workflows, workflow versions, runs, step runs, domain events, schedules. |
| 4 | AI providers (no keys stored in plain text), models, usage and budgets. |
| 5 | Agents, agent tools, tasks, task steps, agent memory. |
| 6 | Change proposals and their reviews. |
| 7 | Metrics rollups, alert rules, alerts, incidents, recovery policies and runs. |
| 8 | Knowledge sources, documents, chunks with vector embeddings (pgvector). |
| 9 | Business operations built as collections and workflows (customers, orders, invoices), plus rules. |

Existing tables are only extended with nullable columns; no column is renamed or removed.

## 6. Roadmap

Each phase ends with unit and integration tests (in-memory and PostgreSQL), a browser check of the admin screens, an
entry in the implementation log, and a commit to the pull request.

| Phase | Scope | Depends on |
|---|---|---|
| **1. Authorization and audit** | Temporary roles, delegations, approval rules and requests with registered operations, permission attribute for any endpoint, denied-access security events, hash-chained audit with database guard, audit search and export, admin screens | P0 |
| 2. User control center | Users, invitations, suspension, sessions and devices, sign-in history, MFA, lockout, organizations and teams, data export and retention | 1 |
| 3. Automation engine | Event bus, triggers (event, schedule, webhook), conditions, steps, loops, parallel branches, retries, timeouts, approval steps, run history, visual builder | 1 |
| 4. Model gateway | Providers and models, keys from the secret store, usage and budgets, fallback, health | 1 |
| 5. Agents | Agent registry, tool registry, planner, delegation between agents, memory, proposals and approvals, the six agents from the brief | 1, 3, 4 |
| 6. AI developer workflow | Proposal → design → sandboxed development → tests → review → approval → deployment through CI | 5 |
| 7. Monitoring and recovery | Metrics, traces, alerts, incidents, predefined recovery policies, approvals for high-impact actions | 1, 3 |
| 8. Knowledge | Indexed documentation, schemas and history with permissions, retrieval with sources | 4 |
| 9. Business operations | Customers, orders, invoices and rules on the data and automation engines | 3 |
| 10. Governance | One overview of modules, agents, workflows, credentials, schedules, deployments and approvals | all |

## 7. Phase 1 design (central authorization and audit)

### Request context

`ICmsRequestContext` gains `ActorType` (`user`, `ai`, `automation`, `system`), `ActorId` (agent or workflow key) and
`OnBehalfOfUserId`. HTTP requests are `user`. Background work and approved operations run inside an
`ICmsActorScope`, so the same services can run as another actor with the same checks.

### Permission engine additions

- **Temporary roles.** A role assignment can have an end date. Expired assignments are ignored by the engine and
  shown as expired in the admin.
- **Delegations.** A user can give another user some of their own permissions until a date, with a reason. The engine
  adds a delegation's rules only while the person who gave it still holds the same access; if the delegator loses it,
  the delegation stops working at once. Record conditions of both sides apply together. Delegating access that the
  delegator has only for their own records is refused.
- **Approval rules.** A rule can list actions that need approval. When every rule that allows an action requires
  approval, the API answers `APPROVAL_REQUIRED` with what was attempted, and the admin offers "Request approval".
- **Any endpoint.** `[RequirePermission("resource", "action")]` and `CmsAccessService.RequireAsync` are the same
  check.
- **Security events.** Every refused check is written to the audit trail with outcome `denied`, limited to one row per
  user, resource and action per minute so a loop cannot flood the log.

### Approvals

An approval request stores the operation key, its input, a readable summary, the before and after preview, who asked
(and as which actor), when it expires, and the decision. Operations are registered in code
(`ICmsApprovalOperation`): Phase 1 registers record delete, record publish, collection delete and temporary role
access. On approval the operation runs as the requester, with the approval attached, so its permission checks still
apply and the audit rows point to the approval. Rules:
- A requester cannot approve their own request, except a proposal made by an AI agent for that same person.
- The approver must be allowed the action without approval, or hold `security.approvals: manage`.
- Requests expire after seven days by default.

### Tamper-evident audit

- Existing writers keep working; new rows get actor, outcome and approval data from the request context.
- A sealer (background every 10 seconds, with a full pass every hour, and before every verification or export) takes
  unsealed rows in time order, under a PostgreSQL advisory lock, and appends one row per audit record to a separate
  table, `AuditChainEntries`: `Sequence`, `AuditLogId`, `PreviousHash`, `KeyId` and
  `Hash = HMAC-SHA-256(key, canonical(row) | PreviousHash)`. The audit rows themselves are never updated, which keeps
  the existing rule that the application never modifies an audit row. The key comes from `Audit:ChainKey`; without
  it the hash is plain SHA-256 and the audit screen says so. `KeyId` is a fingerprint of the key, so a key change
  shows up as entries "sealed with another key" instead of breaking the chain.
- PostgreSQL triggers refuse `DELETE` and `TRUNCATE` on audit rows, any `UPDATE` that changes their content, and any
  change at all to chain entries. Only the personal fields (email, IP, user agent) may be cleared for erasure; they
  are outside the hash.
- Verification walks the chain and reports the first broken row. Search filters by actor, actor type, action, resource,
  record, outcome and date; export gives CSV or JSON, and the export itself is audited.
