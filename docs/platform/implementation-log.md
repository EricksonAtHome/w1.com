# Enterprise operating system: implementation log

Newest phase first. Read with [architecture.md](architecture.md) (design and roadmap) and
[research.md](research.md) (technology selection). The CMS foundation (P0) is logged in
[../cms/progress.md](../cms/progress.md).

A phase is marked **done** only when its API, database work, permission checks, admin screens and tests exist and
pass. Every entry lists what was not built.

---

## 10 Dec 2026: new Arabic Diraco logo from the brand kit — done

- Source: brand kit repository `ArabicDiraco.kitpack`, branch `claude/elegant-maxwell-d9740e` (kit PR #1, not yet merged into the kit's `main`). New mark: a man with ghutra and agal whose cloth flows into palm leaves, no globe.
- Replaced `brand/arabic-diraco-logo.svg` (kit `logo/svg/arabic-diraco-logo.svg`, 1218×320) in `apps/web`, `apps/portal` (stays byte-equal, checked by `brand.test.ts`) and `apps/admin`. Header `width` attributes 151 → 152 for the new aspect ratio.
- Admin compact sidebar shows only the mark (34 px box): the image moves 2 px left there so the face is not cut off; the phone drawer resets this.
- `apps/diraco`: the share and structured-data fallback image `diraco-globe-*.png` (old globe with falcon) is replaced by `arabic-diraco-mark-96/640/1280.png`, made from the kit's `icon/png/arabic-diraco-mark-2048.png` on a transparent square.
- Not changed: favicons and app icons (kit `monogram/`, the Di monogram, unchanged in the kit), the DIRACO wordmark, and the user picture chosen earlier (`icons/user.png`).
- The auth site (`ArabicDiraco.auth`, PR #4) got the same logo and `logo.png` (kit `arabic-diraco-logo-1200.png`).
- Tests: portal vitest 48/48, svelte-check 0/0, diraco vitest 19/19; web, portal, admin and auth builds pass. Browser check on desktop and iPhone size: logo loads on the main site, insure and pay product sites, admin login, admin sidebar (open, compact, phone drawer) and the auth login and register pages; no sideways scrolling, no page errors.

---

## 10 Dec 2026: DIRACO 3.0 audit and phase G1 (execution governance) — done

The DIRACO 3.0 and open-source integration briefs start with an audit, a technology evaluation of 18 projects not
covered before, an implementation register and a roadmap: [`docs/diraco3/audit.md`](../diraco3/audit.md).

Phase G1 implements §20 of DIRACO 3.0:
- **Impact classes:** every approval operation has a fixed class (low, medium, high, critical).
- **Approvers per class:** 1–3 different people, at least 2 for critical; dual authorization from 2.
- **Policy changes:** stricter applies at once; looser becomes a critical request with a reason.
- **Votes:** one row per decision, one rejection ends a request, no double votes or double execution, votes guarded
  by PostgreSQL triggers; only a person can decide.
- **Admin:** new Security → Governance page; approvals show the class, "x of y approvals" and every vote.

Database: migration `20261210_08_execution_governance` (columns `Impact`, `RequiredApprovals`, `Revision` on
`CmsApprovalRequests`; tables `CmsApprovalVotes` and `CmsGovernanceRules`; vote guard triggers; backfill of the class
for older requests). API: `GET` and `PUT /api/v1/cms/governance`; approval responses gain `impact`,
`requiredApprovals`, `approvalCount`, `votes` and `hasMyVote`. New permission resource `security.governance`.

Tests: 349 unit, 121 integration on the in-memory database and 121 on PostgreSQL 16, 6 admin; browser run on desktop
and iPhone size with three people. Limits are listed in the audit, §6.

## Phase 1: central authorization and tamper-evident audit — done (10 December 2026)

### What was built

| Part | What works | Where |
|---|---|---|
| Actors | Every request runs as an actor: `user`, `ai`, `automation` or `system`, with an optional "on behalf of" user. Background work and approved operations run in an actor scope, through the same services and checks | `Application/Cms/CmsCore.cs` (`ICmsRequestContext`, `ICmsActorScope`), `Api/Services/CmsRequestContext.cs` |
| Temporary roles | A role assignment can end on a date (at most 365 days; super-admin can't be temporary) and has a reason. Expired assignments are ignored by the engine. Temporary roles add to a person's account role | `CmsSecurityServices.cs`, `CmsUserRole` |
| Delegations | A person lends some of their own access (one collection or resource, chosen actions) to someone else until a date, at most 90 days, with a reason. The engine only honours it while the lender still has that access; conditions on both sides apply together; lending access you have only for your own records is refused | `Application/Cms/CmsDelegations.cs` |
| Approval rules | A role rule can mark delete and publish as needing approval. If every rule that allows an action requires approval, the API answers `APPROVAL_REQUIRED` and the admin offers "Ask to delete" / "Ask to publish" | `CmsPermissions.cs` (`RequireApproval`), `CmsAccessService` |
| Approval requests | Operations are registered in code: record delete, publish, unpublish, archive and unarchive; collection delete; temporary role request. A request stores the input, a summary, a before/after preview, who asked and as which actor, expiry (7 days) and the decision with a note. On approval the operation runs as the requester with the approval attached, so its own checks still apply. Nobody approves their own request; the approver needs the action without approval or `security.approvals: manage`. Expired requests are closed by the scheduler | `Application/Cms/CmsApprovals.cs`, `Api/BackgroundServices/CmsSchedulerWorker.cs` |
| One check for every endpoint | `[RequirePermission(resource, action)]` runs the same engine as the CMS services; legacy role-policy refusals go through `AuditingAuthorizationResultHandler` | `Api/Authorization/PlatformAuthorization.cs` |
| Security events | Every refusal, by the engine or by a legacy role policy, is written to the audit trail as `security.access_denied`, at most one row per actor, resource and action per minute | `CmsAccessService`, `AuditingAuthorizationResultHandler` |
| Tamper-evident audit | Audit rows carry actor type and id, on-behalf-of, outcome, approval id and before/after values. A sealer appends one entry per audit row to `AuditChainEntries`: `HMAC-SHA-256(key, row \| previous hash)`, key from `Audit:ChainKey`, every 10 seconds plus a full pass hourly, under an advisory lock. PostgreSQL triggers refuse delete, truncate and content updates on audit rows and any change to chain entries; only personal fields (e-mail, IP, browser) may be cleared for erasure and they are outside the hash. Verification reports the first broken, missing or rewritten entry | `CmsAuditChainService.cs`, `Api/BackgroundServices/AuditChainWorker.cs`, migration `20261210_03` |
| Audit search and export | Filters by actor, actor type, action or action group, resource, record, approval, outcome, dates and free text; detail with before/after; CSV and JSON export (itself audited, needs `system.audit: read`) | `CmsAuditTrail.cs`, `CmsGovernanceController` |
| Admin: audit trail | Chain status with "Check chain", search, filters kept in the address, table with links to approvals, detail popup with seal and changes, CSV/JSON download | `apps/admin/app/pages/system/audit.vue` |
| Admin: approvals | Tabs "Waiting for me", "My requests", "All"; cards with what would change; approve or reject with a note; cancel; "Ask for access" popup for a temporary role; badge and alert in the top bar | `apps/admin/app/pages/security/approvals.vue` |
| Admin: roles | "Needs someone's approval for" per rule; temporary assignment with end date and reason; "until" shown per person; Delegations tab with "Lend access" popup and revoke | `apps/admin/app/pages/security/roles.vue` |
| Admin: record editor | Buttons follow what the API allows: "Ask to publish" and "Ask to delete" when approval is needed; a refused action with `APPROVAL_REQUIRED` opens the request popup | `apps/admin/app/pages/data/[slug]/[id].vue` |

### Fixes made along the way

- **Demo data on PostgreSQL:** the demo seeder created a playback session for a media file that doesn't exist, so the
  foreign key stopped the seed halfway. The session is now only created with real media, and progress for unknown
  media returns 400 instead of 500. This was the known issue from P0.
- **Record access flags:** `canDelete` and `canPublish` were true when the action needed approval; they now mean
  "can do it directly", and `needsApproval` lists the actions that need a request. Bulk delete/publish follows the same
  rule.
- **Admin menu and dashboard:** ten menu pages (media library, processing jobs, users, creator verification,
  subscriptions, payments, payouts, analytics, developers, background jobs) were shown to editors although the API
  only opens them for administrators. They are now hidden for non-administrators, as is "Upload media" in the New
  menu. The dashboard loaded administrator counters for everyone; non-administrators now see shortcuts to what they
  may open and their approval requests. Signed in as the editor and as the super admin, no menu page gets a 403.

### Database changes

Migration `20261210_03_platform_authorization_audit` (additive, PostgreSQL and in-memory):
- `AuditLogs`: nullable `ActorType`, `ActorId`, `OnBehalfOfUserId`, `Outcome`, `BeforeJson`, `AfterJson`, `ApprovalId`,
  plus the guard triggers `TR_AuditLogs_guard` and `TR_AuditLogs_no_truncate`.
- New `AuditChainEntries` (append-only; triggers `TR_AuditChainEntries_append_only`,
  `TR_AuditChainEntries_no_truncate`).
- `CmsUserRoles`: `ExpiresAtUtc`, `Reason`, `ApprovalId` (the request that granted it).
- New `CmsAccessGrants` (delegations) and `CmsApprovalRequests`.

No existing column was renamed or removed.

### API changes (new, under `/api/v1/cms`)

- `GET access/check?resource=&action=`
- `GET audit`, `GET audit/{id}`, `GET audit/export?format=csv|json`, `GET audit/chain`, `POST audit/chain/verify`
- `GET approvals?scope=inbox|mine|all&status=`, `GET approvals/count`, `GET approvals/operations`, `POST approvals`,
  `GET approvals/{id}`, `POST approvals/{id}/approve|reject|cancel`
- `GET delegations?scope=`, `POST delegations`, `POST delegations/{id}/revoke`
- Changed: `PUT access/users/{userId}` takes `expiresAt` and `reason` per role; record `access` adds `needsApproval`;
  rules add `requireApproval`.

The TypeScript SDK has all of these as `client.cms.*`, including `exportAudit()` returning a file.

### Tests

| Suite | Result (10 Dec 2026) |
|---|---|
| Unit tests (adds 9 for approval rules, access union and intersection, and the audit chain: tampering, deleted rows, gaps, rewritten links, erasure, forged and changed keys) | 152 passed |
| Integration tests, in-memory database (adds the approval flow, temporary roles, delegations, audit trail and export) | 102 passed |
| Integration tests on PostgreSQL 16 (adds the database guard: delete, truncate and content updates refused; a bypass with disabled triggers is caught by the chain) | 102 passed |
| Admin unit tests (`vitest`) | 6 passed |
| Browser run against the API on PostgreSQL, desktop and iPhone size | Editor asks to delete and to publish, asks for a temporary role; super admin sees the badge, approves; the delete runs and is linked to the approval in the audit trail; chain check "none was changed or removed"; temporary role shown with end date; delegation lent and listed; no sideways scrolling on the phone; no 403s on any menu page for the editor or the super admin |

### Known issues and limits

- **Chain key:** without `Audit:ChainKey` the chain uses plain SHA-256, which someone with write access to the database
  could recompute. The audit screen says so. Set the key as an environment variable in production.
- **What the guard can't stop:** the triggers exist only on PostgreSQL, and a database superuser can disable them. The
  chain detects changes made that way (tested), but cannot prevent them. Copying the chain head to an outside store
  would close that gap; not built.
- **Legacy pages:** the older admin pages (news, podcasts, users, payments, …) still use role policies rather than the
  permission engine. Their refusals are logged as security events. Moving them onto the engine belongs to Phase 2.
- **Type checking:** a temporary `vue-tsc` run reports 12 older errors in four files this phase didn't touch
  (`CommandPalette.vue`, `useAuth.ts`, `server/api/setup/install.post.ts`, `tests/unit/admin.spec.ts`).

### Next

Phase 2, user control center: invitations, suspension and reactivation, sessions and devices with revoke, sign-in
history, MFA, lockout policy, organizations and teams, data export and retention, and the older admin pages moved onto
the permission engine.

## 10 Dec 2026: multi-product phases 1–2 (domain engine and product registry)

The DIRACO multi-product brief now leads the roadmap (see `docs/products/architecture.md` §7). Its first two phases
are done: a product and domain registry in the API, domain verification with TLS monitoring, host-based resolution,
the Product Management Center in the admin, and `apps/portal`, one app that serves every product on its own domains.
Details, database and API changes, tests and limits: [`docs/products/progress.md`](../products/progress.md).

Tests: 213 unit, 108 integration on the in-memory database and 108 on PostgreSQL 16, 36 portal, 6 admin; browser run
on desktop and iPhone size. No existing test or feature was changed.

## 10 Dec 2026: enterprise phases E0–E2 (security fixes, legal entities and register, general ledger)

The DIRACO Enterprise Infrastructure 2.0 brief starts with a gap analysis (`docs/enterprise/gap-analysis.md`) and an
architecture (`docs/enterprise/architecture.md`). Three phases are done: E0 fixes payment, webhook, MFA and email-token
problems found in existing code; E1 adds legal entities, the regulatory register and the product launch gate; E2 adds
the general ledger. Details, database and API changes, tests and limits:
[`docs/enterprise/progress.md`](../enterprise/progress.md).

Tests: 308 unit, 115 integration on the in-memory database and 115 on PostgreSQL 16, 36 portal, 6 admin; browser run
on desktop and iPhone size. Existing product integration tests now give each test product a legal entity before it
goes live, because going live requires one.

Second browser run of the ledger and legal pages (FX entry, statement, approval to post, closing and locking a month,
an editor without rights): all work. Found and fixed: locking a month had no confirmation window, so it couldn't be
done; the statement showed a foreign amount without its currency; the original amount in an entry was cut off; "ALIAS"
broke over two lines in the product DNS table on a phone. See `docs/enterprise/progress.md`.

Shared menu bar and footer for every DIRACO website: one document in the API (table `SharedNavigations`), edited in
the admin under Websites → Menu & footer, with per-link and per-group visibility per site. The main website and the
product portal read it through a public endpoint with a 30-second cache; the portal's header and footer now match the
main website's. Only `site.navigation` update may save; every save is audited. See `docs/products/progress.md`.

Payment landing page sections for product sites: seven new page block types (picture tiles, benefits with tabs,
feature banner and cards, dark band, plans and prices, customer quotes, questions and answers) plus a large-picture
header style, rendered by the portal and edited in the admin's block editor. A "Payment app landing page" set adds all
eight sections at once, leaving prices and quotes empty. Prices are shown exactly as typed; nothing is calculated.
No API or database change. See `docs/products/progress.md`.

Split header style for product sites (asked for DIRACO Insurance): a dark text panel with a picture and illustrative
status cards, edge to edge under the shared menu bar. The admin's header block now shows each style's own fields, an
"Insurance header (split)" set replaces a page's header after asking, and a newly added block opens for editing. No API
or database change. See `docs/products/progress.md`.

**10 Dec 2026 — same logo on every product site.** The portal header shows the main site's logo and wordmark instead of the product name, and product sites get the main site's tab icons. Copies in `apps/portal/static` are checked against `apps/web/static` by `brand.test.ts`. Tested in the browser on desktop and phone.

**10 Dec 2026 — search, log in and "Become a member" on every product site.** The portal header now has the main site's search box, log-in picture and button; they lead to the main website. Only the menu links differ per site. The search form is allowed by adding the main site's origin to the page's `form-action` rule. See `docs/products/progress.md`.

**11 Dec 2026 — technology registry and supply chain (DIRACO 3.1 G2).** Open-source projects are registered with their licence, how DIRACO uses them, repository health from GitHub and an integration lifecycle. One licence policy file decides what each licence allows per use, in the API and in CI. Approval for integration and licence acceptance go through the existing approval engine (licence acceptance needs two people); history, SBOMs and their components are append-only in the database. CI now scans the git history for secrets (gitleaks), makes a CycloneDX SBOM of NuGet and npm packages and fails on a licence the policy doesn't allow. Admin pages under Developers → Technology registry. Tested with unit, integration (in memory and PostgreSQL) and Python tests and a browser run on desktop, tablet and phone. See `docs/autonomous/OVERNIGHT_PROGRESS.md` cycles 1–3.

**11 Dec 2026 — QA sweep fixes.** Every podcast episode page returned 404 because the API found episodes only by id while the website links them by slug; a new endpoint `GET /api/v1/podcasts/{podcast}/episodes/{episode}` finds an episode inside its podcast by slug or id, and old `/podcasts/{episodeId}` links redirect to the episode page. Unpublished episodes are no longer readable by id by anyone but their creator and admins, and opening an episode page no longer counts as a play. The admin dashboard no longer scrolls sideways on a phone. See `docs/autonomous/OVERNIGHT_PROGRESS.md` cycle 4.

**11 Dec 2026 — event registry (DIRACO 3.1 G5).** Modules now publish versioned, schema-checked events in the same transaction as their change: registrations, products, ledger postings and reversals, approval votes, published articles and episodes, approved technology projects. A worker delivers each event once to every consumer that listens, retries with growing pauses and keeps failed deliveries for an audited replay; events themselves can't be edited, which the database enforces. Personal and financial event data is only shown to people who may manage events. Admin page under Developers → Event log. See `docs/platform/events.md` and `docs/autonomous/OVERNIGHT_PROGRESS.md` cycle 5.

**11 Dec 2026 — corporate structure (DIRACO 3.1 G3).** The group's companies now have a corporate record: shareholdings with their history (never more than 100 % on any day, never a circle), the group's calculated interest in each company, officers with their signing authority, board and shareholders' resolutions, and a governance calendar. A resolution is recorded as adopted only when someone other than the requester approves it; it then gets the company's next number and the database refuses any later change. Each company has its own permission, so access to the holding does not open its subsidiaries; owners the reader may not see show only as a percentage. Admin pages under Legal → Corporate structure. See `docs/platform/corporate.md` and `docs/autonomous/OVERNIGHT_PROGRESS.md` cycle 6.
