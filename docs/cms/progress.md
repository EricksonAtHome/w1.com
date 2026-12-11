# Website operating system — progress

Last updated: 10 December 2026. Read with [architecture.md](architecture.md) (the plan) and
[gap-analysis.md](gap-analysis.md) (what was missing and in which order it is built). The platform phases built on
this foundation (authorization, audit, approvals and what follows) are logged in
[../platform/implementation-log.md](../platform/implementation-log.md).

A module is listed as **done** only when its API, database work, permission checks, admin screens and tests exist
and pass. Everything else is listed as not started; nothing below is a placeholder screen.

## 1. Done (P0 foundations)

| Module | What works | Where |
|---|---|---|
| Versioned migrations | Changes run once, in order, at API start-up, recorded with time and mode in `CmsSchemaMigrations`; shown under System → Modules | `Infrastructure/Persistence/Cms/CmsMigrator.cs` |
| Module registry | Modules are registered in code (`ICmsModule`): version, required core version, dependencies, resources, menu entries, settings schema. State and settings in the database. Required modules can't be turned off; a module others need can't be turned off first; incompatible modules can't be turned on. No code is ever uploaded or run from the admin | `Application/Cms/CmsModules.cs` |
| Permission engine | Built-in and custom roles; rules per resource and per collection with actions read, create, update, delete, publish, manage; own-records scope; record conditions (attribute-based); hidden and read-only fields; rules limited to environments. Several roles add up; a field is hidden only if every role hides it. Enforced in the API on every call | `Application/Cms/CmsPermissions.cs`, `CmsSecurityServices.cs` |
| Data engine | Collections designed in the admin: 16 field types (text, long text, number, yes/no, choice, relationship, image, date, date and time, e-mail, link, slug, colour, group, list, JSON), nesting, required, unique, defaults, lengths, ranges, patterns, row limits, conditions. Schema versions with history, renames that move stored values, type changes blocked when values don't fit, delete with typed confirmation | `CmsFields.cs`, `CmsCollectionService.cs` |
| Records API | List with search, filters (`equals`, `not_equals`, `in`, `not_in`, `contains`, `gt`, `gte`, `lt`, `lte`, `exists`, `and`/`or`), sort, pagination; filters run as parameterised SQL on PostgreSQL with GIN indexes. Relationships resolved with titles | `CmsRecordService.cs`, `CmsRecordQueryExecutor.cs` |
| Content operations | Drafts and published copies, publish and unpublish, scheduled publishing (background worker every 30 s), expiry, archive and restore, ownership, duplicate, versions with compare and restore, revision conflicts, editing locks with take-over, bulk actions with a result per record, audit rows for every change | `CmsRecordService.cs`, `Api/BackgroundServices/CmsSchedulerWorker.cs` |
| Public API | Published records of collections marked public, without private fields, at `/api/v1/cms/public/{collection}` | `CmsPublicController` |
| Search | One call searches every collection the user may read, with the same permission filters as the lists; used by the Ctrl+K search | `CmsRecordService.SearchAsync` |
| Admin: collections | Collection list by group; new-collection popup; field builder with popups per field, sub-fields for groups and lists, reorder, rename tracking, settings (title field, order, drafts, public API, columns, versions kept), schema history, delete | `apps/admin/app/pages/data/` |
| Admin: records | List with status tabs, search, filter popup, sortable columns, bulk bar; editor for every field type with validation messages, Ctrl/⌘ S, unsaved-changes guard, lock with take-over, publish, schedule, versions, compare, restore, activity | `apps/admin/app/pages/data/[slug]/` |
| Admin: roles | Roles table, role editor popup (rules, conditions, hidden and read-only fields, environments), people tab with role assignment | `apps/admin/app/pages/security/roles.vue` |
| Admin: modules | Module cards with on/off switch (confirmation), dependencies, settings form, migration history | `apps/admin/app/pages/system/modules.vue` |
| Admin: navigation | The sidebar and Ctrl+K search take their entries from the registry, so new modules and collections appear without changing the menu code; entries follow the user's permissions | `composables/useAdminNav.ts`, `components/CommandPalette.vue` |

## 2. Not started

| Priority | Module |
|---|---|
| P1 | Media library upgrade (folders, replace, usage, image variants), visual page studio with live preview, component registry, website globals (header, footer, theme, design tokens), forms and submissions, SEO and redirects |
| P1 | Workflow engine (triggers, conditions, actions, retries, history, visual editor) |
| P2 | Business rules, security dashboard (sessions, login history), observability dashboards, database explorer, customisable dashboard widgets, dark-mode switch. Security events, approvals, temporary and delegated access and the tamper-evident audit trail are done in platform phase 1 |
| P3 | AI assistant (proposals with approval, before/after and rollback; needs an AI provider key), environment and deployment manager |

## 3. Known issues

- ~~Demo data on PostgreSQL~~: fixed in platform phase 1 (the seeder created a playback session for media that doesn't exist).
- **Start-up warning (existed before this work):** on a brand-new database a background worker reads `Users` before the tables exist and logs one error. Harmless.
- **Rate limiting order:** `UseRateLimiter` now runs after authentication so the new `cms` policy can count per signed-in user (600 calls a minute each; anonymous callers per address). The existing limiters are global and behave as before. The CMS endpoints moved from the shared `admin` limiter (30 calls a minute for everyone together), which a single editor used up within a few clicks.
- **Type checking of the admin:** the admin has no `vue-tsc` dependency. A temporary run (`npx -p vue-tsc@2 vue-tsc --noEmit`) shows no errors in the new files; one older line in `CommandPalette.vue` (`rows[active].key` without `?.`) is reported.
- Deleting a collection keeps its audit rows on purpose.

## 4. Database changes

Migration `20261210_01_cms_core` creates nine tables: `CmsCollections`, `CmsCollectionVersions`, `CmsRecords`,
`CmsVersions`, `CmsLocks`, `CmsRoles`, `CmsUserRoles`, `CmsModuleStates`, `CmsSchemaMigrations`. Migration
`20261210_02_cms_search_indexes` adds GIN indexes on `CmsRecords.DataJson` and `PublishedJson` and an index on
`AuditLogs (EntityName, EntityId)`. No existing table was changed. Built-in roles are added at start-up when missing;
roles an administrator edited are never overwritten.

## 5. API changes (all new, under `/api/v1/cms`)

- `GET registry`, `GET search?q=`, `GET modules`, `PATCH modules/{key}`, `GET migrations`
- `GET|POST roles`, `PUT|DELETE roles/{id}`, `GET access/users?q=`, `PUT access/users/{userId}`
- `GET|POST collections`, `GET|PUT collections/{slug}`, `DELETE collections/{slug}?confirm={slug}`, `GET collections/{slug}/versions`
- `collections/{slug}/records`: `GET`, `POST`, `POST bulk`, `GET|PUT|DELETE {id}`, `POST {id}/publish|unpublish|archive|unarchive|duplicate`, `PATCH {id}/meta`, `GET {id}/versions`, `GET {id}/versions/{n}`, `POST {id}/versions/{n}/restore`, `GET {id}/compare?from=&to=`, `POST|DELETE {id}/lock`, `GET {id}/activity`
- `GET public/{collection}`, `GET public/{collection}/{idOrSlug}` (no sign-in)

Errors use the existing shape `{ success: false, error: { code, message, details }, requestId }`; validation details are
keyed by field path, for example `benefits.0.title`. The TypeScript SDK has all of these as `client.cms.*`.

## 6. Tests

| Suite | Result (10 Dec 2026) |
|---|---|
| Unit tests (`tests/ArabicDiraco.UnitTests`, includes 11 for the CMS engine) | 143 passed |
| Integration tests on the in-memory database (includes 8 for the CMS) | 97 passed |
| The 8 CMS integration tests on PostgreSQL 16 | 8 passed |
| Admin unit tests (`vitest`) | 6 passed |
| Browser run of the admin against the API on PostgreSQL (desktop and iPhone size) | Collection created, fields added, records created, validated, published and edited, field renamed with values moved, Ctrl+K finds records, custom role created and assigned, editor sees the price field read-only and cannot open roles; no sideways scrolling on the phone |

Run the CMS integration tests on PostgreSQL with
`ARABICDIRACO_TEST_POSTGRES="Host=…;Port=…;Username=…;Password=…;Database=postgres" dotnet test tests/ArabicDiraco.IntegrationTests --filter CmsPlatform`;
each test class gets its own database, which is dropped afterwards.

## 7. Next steps

1. Website globals and the page studio on the data engine: header, footer, navigation and theme as single records; pages as records with blocks, live preview and publishing, connected to the existing DIRACO website renderer.
2. Media library upgrade and the component registry (component definitions are collections of field definitions; no uploaded code).
3. Workflow engine on the audit and publishing events, then forms and SEO.
