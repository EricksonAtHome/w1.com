# Architecture discoveries

Things learned by reading the code that are not obvious from the folder names. Newest first.

## 10 Dec 2026 — starting state of the autonomous run

- **One API, Clean Architecture** (`src/`): `Domain` (entities), `Application` (services, DTOs, rules), `Infrastructure`
  (EF Core on PostgreSQL, background workers), `Api` (37 v1 controllers). .NET 9; CI builds with .NET 9.
- **Schema changes go through `CmsMigrator`**, not EF migrations: an ordered list of `CmsMigration(id, description,
  statements)` recorded in `CmsSchemaMigrations`. Most steps take the EF-generated `CREATE TABLE` for the new tables
  (`SiteContentBootstrap.BuildStatements`) and add PostgreSQL guard triggers by hand (audit chain, approval votes,
  ledger immutability). Statements must be safe to run twice.
- **Every service starts with the permission engine**: `CmsAccessService.RequireUserId()` then
  `RequireAsync(resource, action)`. Not-allowed reads become "not found", so other people's records don't leak.
  Changes are written with `CmsAudit.Add(...)` in the same `SaveChanges` as the change itself.
- **Approvals** wrap high-impact operations: the service checks `CmsGovernance` for the operation's impact class and
  either runs it or creates an approval request; only actors of type *user* can decide.
- **Frontends**: `apps/web` (SvelteKit, main site, house style in `DESIGN.md`), `apps/portal` (SvelteKit, product
  sites by host name), `apps/admin` (Nuxt 4, auto-imported components/composables), `apps/diraco` (old corporate site,
  duplicate of pages now in `apps/web`). All call the API through `packages/arabicdiraco-sdk-typescript`.
- **Identity** lives in a separate repository (auth.diraco.com). The API still has its own users table; linking them
  is E3 and waits for the owner.
- **Events**: a transactional outbox with background dispatch existed, but nothing in `src` ever wrote to it, there was
  no claim (two API instances would deliver the same message twice) and a message that used every attempt stayed
  pending for ever, unseen. G5 (11 Dec 2026) turned it into the event registry: see `docs/platform/events.md`.
- **Code that must run in integration tests belongs in `ArabicDiracoDbContext.SaveChangesAsync`**, not in an EF
  interceptor: `CustomWebApplicationFactory` replaces the DbContext options without interceptors. The content
  publication events are staged there for that reason.
- **JSON Schema libraries for .NET**: JsonSchema.Net moved to an "Open Source Maintenance Fee" EULA in version 9 (not
  allowed without owner approval under the licence policy); NJsonSchema (MIT) is used instead.
- **CI** (`.github/workflows/ci.yml`): build and test, vulnerable-package scan, Docker build (push only from `main`).
  No SBOM, no licence check, no secret scan — G2 adds them (job `supply-chain`, 10 Dec 2026).
- **Approval inputs are `jsonb`** in PostgreSQL (`CmsApprovalRequests.InputJson`): they can't be searched with a text
  `LIKE`; load the candidates and read the JSON in code, as `TechnologyRegistryService.PendingAsync` does.
- **One licence policy, two readers**: `src/ArabicDiraco.Application/Technology/licence-policy.json` is embedded in the
  API and read by `tools/supplychain` in CI; `tools/supplychain/testdata/policy-vectors.json` is run by both test suites
  so they can't drift apart.
- **GitHub's API** answers 404 for things it won't show (private repositories, advisories without access) and 403 both
  for rate limits and for refusals; only the `x-ratelimit-remaining: 0` header (or 429) means a rate limit.
- **`Dictionary<Guid, Guid>.GetValueOrDefault` gives `Guid.Empty`, not null**, even when the result goes into a
  `Guid?`. In G3 this made every draft resolution look "waiting for approval" in lists and detail (the create response
  was right, so the first tests passed). Use `TryGetValue(...) ? value : null`; the browser test found it.
- **`.cms-card` in the admin is a flex column** (`apps/admin/app/assets/css/cms.css`): a card meant as a row needs
  `flex-direction: row` as well as `display: flex`.
- **An absolutely positioned element inside a scroll box escapes it** unless the box (or something inside it) is
  positioned: an `sr-only` table heading inside `.cms-table-wrap` made a phone page 552 px wide after a tab switch.
  Give such a wrapper `position: relative`.
- **The main repository has no other active agents yet** (11 Dec 2026): only this session's branch and older merged
  branches. Agents working in parallel should follow `docs/autonomous/AGENTS.md`.
- **The EF Core in-memory provider only generates values for key properties.** A non-key identity column (`BrokerageLedgerEntry.Number`) stays 0 there, so tests on the in-memory provider saw every entry as number 0. `InMemoryNumberGenerator` numbers them on that provider only; PostgreSQL keeps its identity column.
- **Money in the brokerage is integer minor units; quantities and prices are decimals with trailing zeros trimmed for display** (`BrokerageMath.Clean`): PostgreSQL `numeric(28,8)` gives back `233.82000000`, which reads badly in messages and JSON.
