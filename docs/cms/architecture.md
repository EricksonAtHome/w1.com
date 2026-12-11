# Arabic Diraco CMS — architecture and implementation plan

Status: **the P0 foundations are built** (migrations, module registry, permissions, data engine, content operations and their admin screens). What is done, tested and still open is tracked in [progress.md](progress.md); the wider operating-system scope and build order are in [gap-analysis.md](gap-analysis.md).

This plan turns the admin panel (`apps/admin`) into a full content management system for the website (`apps/web`), built inside the existing .NET API and PostgreSQL database. Payload CMS is used only as a reference for concepts (collections, fields, access functions, hooks, globals, drafts and versions, live preview). Payload is **not** installed, is not a dependency, and no Payload code is copied. Everything below is an independent implementation.

---

## 1. What exists today

| Area | Today | Where |
|---|---|---|
| API | .NET 9, Clean Architecture: Domain → Application → Infrastructure → Api | `src/ArabicDiraco.*` |
| Database | PostgreSQL (Npgsql, EF Core 9); in-memory provider for local demo and tests. **No EF migrations**: the schema is created on an empty database, later tables are added with idempotent `CREATE TABLE IF NOT EXISTS` statements | `DatabaseBootstrap.cs`, `SiteContentBootstrap.cs` |
| Auth | JWT bearer; role claim from the `UserRole` enum (User, Creator, Journalist, Editor, Moderator, Admin, SuperAdmin); policies `SuperAdminOnly`, `AdminOnly`, `Editorial`, `Journalist`, `Moderator`, `Creator`; central sign-in via the auth app | `Program.cs`, `SecurityServices.cs` |
| Website content ("Sites" module) | A small CMS already exists: `Site` (name, logo, contact, navigation, footer, social, SEO defaults, translations), `SitePage` (slug, title, hero, **blocks in `SectionsJson`**, SEO, translations, published flag), `SiteEntry` (entries grouped by a collection key, custom fields, featured, sort, translations) | `SiteContentEntities.cs`, `SiteContentService.cs`, `SitesController.cs` |
| Website rendering | `apps/web` (SvelteKit 2, Node adapter) renders the corporate pages (`/about`, `/investments`, `/group`, `/strategy`, `/contact`, `/activities/...`) from the Sites API with block components. **Header, footer, navigation and the home page are hard-coded.** `robots.txt` is a static file; `sitemap.xml` is generated from news, podcasts, books and radio | `CorporateBlocks.svelte`, `Header.svelte`, `Footer.svelte`, `routes/sitemap.xml` |
| Admin | Nuxt 4 / Vue 3, own design tokens (light and dark already defined), new sidebar, top bar, command palette and modals. Site editor with block editor, image field, link lists and translation editor | `apps/admin` |
| Media | `Media` entity with an audio/video processing pipeline (jobs, versions, manifests, ffmpeg for audio), S3/MinIO storage, site images upload. **No image resizing library**: `ImageProcessor` only validates and reads dimensions | `Media.cs`, `ImageProcessor.cs`, `S3StorageService.cs`, `SiteImagesController.cs` |
| Audit | `AuditLog` (who, action, entity, details JSON, IP, time) | `GovernanceEntities.cs` |
| Publishing | `ScheduledPublishingWorker` for articles; transactional outbox | `BackgroundServices/` |
| Developer platform | API keys with scopes, OAuth (PKCE), webhooks with HMAC signatures, retries and SSRF protection, usage tracking, per-key rate limiting, idempotency | `DeveloperPlatformEntities.cs`, `WebhookDeliveryClient.cs`, `DeveloperMiddlewares.cs` |
| Operations | Rate limiters (`public`, `admin`, `uploads`, …), maintenance mode (API, config based), feature flags (config based), health endpoints, Swagger, SignalR hubs (content, media, notifications, radio) | `Program.cs`, `Middlewares.cs` |
| Tests | xUnit unit and integration tests (`WebApplicationFactory`, in-memory database) | `tests/` |

Separate repository `DIRACO-api` is the older W1 API; the CMS goes into this monorepo's API, which the admin and the website already use.

### Gaps against the request

- No generic collection or field engine: the Sites module has fixed fields.
- No drafts, versions, compare/restore, autosave, content locking or scheduled publishing for website content.
- Roles are a fixed enum; no custom roles, no field-level or document-level permissions.
- No media library for the website (folders, alt text, variants, usage tracking); no image optimisation.
- No form builder or submissions.
- No redirects, no editable robots.txt, sitemap ignores website pages, no structured data.
- Header, footer, navigation, home page, theme and integrations of `apps/web` cannot be changed without code.
- No live preview.
- Webhooks and API keys exist only for third-party developer apps, not for CMS events.
- E-mail is not actually sent: the existing `EmailService` only writes messages to the log.

---

## 2. Principles

1. **Extend, never replace.** Every existing table, endpoint, page and component keeps working unchanged. New behaviour lives in new modules; existing modules gain optional hooks into them.
2. **One application, one database.** The CMS is part of the existing API, uses the same PostgreSQL database, the same JWT sign-in and the same storage. No second website, no second content platform.
3. **Server-side enforcement.** Every CMS read and write passes the permission engine in the API. The admin only hides what the API would refuse anyway.
4. **Real data only.** Every screen reads and writes the database through the API. No placeholder buttons.
5. **Safe by construction.** Field paths in queries are validated against the schema and parameterised (no SQL injection); rich text is stored as structured JSON and rendered by our own renderer (no raw HTML); custom HTML blocks go through a server-side allow-list sanitiser.
6. **Backward compatible.** New columns and tables are added idempotently, like `SiteContentBootstrap`. The website falls back to today's hard-coded header, footer and navigation until an editor publishes something else.
7. **Secrets stay in environment variables** (`CLAUDE.md`). The settings screens store public configuration only (for example an analytics measurement ID) and show whether a server-side key is configured.
8. **House style.** Website blocks follow `DESIGN.md`. The admin keeps its own design system and gets an original, enterprise look with light and dark mode.

---

## 3. Module map

```
src/ArabicDiraco.Domain/Cms/               Entities and value objects (no logic beyond invariants)
src/ArabicDiraco.Application/Cms/
  Core/          CmsContext, resource identifiers, errors, events
  Fields/        Field engine: field types, validation, defaults, localisation, field access
  Collections/   Collection engine: registry (system + dynamic), schema validation, storage adapters
  Content/       Content engine: create/read/update/delete, queries, relationship population
  Versioning/    Drafts, versions, diff, restore, autosave, locks, schedules
  Permissions/   Roles, permission evaluation, document and field rules
  Media/         Asset library, folders, usage index, variants
  Builder/       Block catalogue, reusable blocks, block validation, HTML sanitiser
  Forms/         Form definitions, submission validation, spam checks, notifications
  Seo/           SEO fields, redirects, sitemap and robots data, structured data
  Globals/       Site settings, header, footer, theme, integrations, maintenance
  Webhooks/      CMS events → existing webhook delivery
src/ArabicDiraco.Infrastructure/Persistence/Cms/
                 EF configuration, CmsBootstrap (idempotent DDL), PostgreSQL JSONB query compiler,
                 in-memory query evaluator (demo mode and tests), storage adapters
src/ArabicDiraco.Infrastructure/Services/Cms/
                 Image variant generator, form e-mail sender, preview token signer
src/ArabicDiraco.Api/Controllers/v1/Cms/  REST API (admin and public)
src/ArabicDiraco.Api/BackgroundServices/CmsSchedulerWorker.cs

packages/arabicdiraco-sdk-typescript/src/cms/   Typed CMS client used by admin and website

apps/admin/app/cms/        Field renderers, list view, document editor, page builder, media library
apps/admin/app/pages/cms/  Screens (collections, globals, media, forms, redirects, roles, API, …)

apps/web/src/lib/cms/      Block renderers, globals loader, rich-text renderer, preview bridge
apps/web/src/routes/       [...path] (CMS pages), preview, robots.txt; redirects in hooks.server.ts
```

The layers map one to one to the modules requested: Admin UI (`apps/admin/app/cms`), CMS Core (`Cms/Core`), Collection Engine, Field Engine, Content Engine, Page Builder (`Builder` + admin builder), Media Manager, Permissions Engine, Versioning Engine, API Layer (`Controllers/v1/Cms` + SDK), Database Layer (`Persistence/Cms`).

---

## 4. Data model (new tables)

All tables are created by a new `CmsBootstrap`, in the same idempotent way as `SiteContentBootstrap`, and are also part of the EF model so fresh databases and the in-memory demo get them.

| Table | Purpose | Key columns |
|---|---|---|
| `CmsCollections` | Definitions of dynamic collections | `Slug` (unique), `Labels`, `FieldsJson` (schema), `AdminJson` (list columns, title field, group, icon), `AccessJson`, `VersionsJson` (drafts, autosave, max versions), `Localized`, `SiteId?`, `IsSystem` |
| `CmsDocuments` | Documents of dynamic collections | `CollectionId`, `SiteId?`, `Slug?`, `DataJson` (jsonb, published or current data), `TranslationsJson` (jsonb, per-locale overrides), `Status` (draft, published, changed), `PublishedAtUtc`, `SortOrder`, `CreatedById`, `UpdatedById`, soft delete. GIN index on `DataJson` |
| `CmsDrafts` | Working copy of any resource that is not yet published (dynamic documents, site pages, entries, globals) | `ResourceType`, `ResourceId`, `DataJson`, `UpdatedById`, `UpdatedAtUtc` |
| `CmsVersions` | Immutable snapshots | `ResourceType`, `ResourceId`, `Number`, `DataJson`, `Status`, `IsAutosave`, `AuthorId`, `Note`, `CreatedAtUtc` |
| `CmsLocks` | Content locking | `ResourceType`, `ResourceId`, `UserId`, `ExpiresAtUtc` (renewed by heartbeat) |
| `CmsSchedules` | Scheduled publish and unpublish | `ResourceType`, `ResourceId`, `Action`, `RunAtUtc`, `Status`, `CreatedById`, `Error` |
| `CmsGlobals` | Site-wide settings documents | `SiteId`, `Slug` (header, footer, theme, seo, integrations, cookies, maintenance, strings), `DataJson`, `TranslationsJson` |
| `CmsRoles` | Roles, built-in and custom | `Key`, `Name`, `PermissionsJson`, `IsSystem` |
| `CmsUserRoles` | Role assignments | `UserId`, `RoleId` |
| `CmsAssets` | Media library items | `FolderId?`, `FileName`, `Title`, `Alt`, `Caption`, `MimeType`, `Size`, `Width`, `Height`, `StorageKey`, `VariantsJson`, `FocalX/Y`, `UploadedById`, soft delete |
| `CmsAssetFolders` | Folders (nested) | `ParentId?`, `Name` |
| `CmsAssetUsages` | Where each asset is used | `AssetId`, `ResourceType`, `ResourceId`, `FieldPath` |
| `CmsRedirects` | Redirect manager | `SiteId`, `FromPath` (unique per site), `ToUrl`, `StatusCode` (301/302/307/308), `Hits`, `LastHitAtUtc`, `IsActive` |
| `CmsFormSubmissions` | Form entries | `FormId`, `DataJson`, `Locale`, `IpHash`, `UserAgent`, `SpamScore`, `Status`, `CreatedAtUtc` |

Existing tables gain nothing breaking. Two optional, additive columns are planned: `SitePages.LayoutKey` (custom layouts) and `SitePages.SeoJson` (canonical, Open Graph, robots, structured data), added with `ADD COLUMN IF NOT EXISTS`.

Audit uses the existing `AuditLog` table: every CMS change writes who, what (resource and changed field paths) and when.

---

## 5. Collection and field engine

**Two kinds of collections, one engine.**

- **System collections** are defined in code and stored in existing tables through *storage adapters*:
  - `pages` → `SitePages` (the existing corporate pages keep working and gain drafts, versions, locking, scheduling and the new builder),
  - `entries` → `SiteEntries`,
  - `users` (read, role assignment) → existing `Users`,
  - `media` → `CmsAssets`, `forms` → `CmsDocuments` with a fixed schema, `reusable-blocks` → `CmsDocuments`.
  Articles, podcasts, books and radio keep their own admin screens; adapters for them can be added later without changing them.
- **Dynamic collections** (Products, Services, Companies, Employees, Locations, Documents, Testimonials, …) are created in the admin. Their schema lives in `CmsCollections.FieldsJson`, their documents in `CmsDocuments.DataJson`.

Versioning, locking, permissions, audit, webhooks and validation sit **above** the storage adapters, so they work the same for both kinds.

**Field types:** text, textarea, email, slug (generated from another field), number, checkbox (boolean), date (with time and time zone), select (single and multiple), radio, color, relationship (one or many, to one or more collections), upload (asset), rich text, JSON, code, array (repeatable groups), group, blocks (page-builder layouts), and layout-only fields (row, collapsible, tabs). Groups, arrays and blocks nest.

**Per field:** `required`, `defaultValue`, `unique`, `min`/`max`, `minLength`/`maxLength`, `pattern`, `options`, `localized`, `description`, `placeholder`, `readOnly`, `hidden`, `condition` (show when another field has a value), `access` (read and update by role), `index` (for filtering and sorting).

**Validation** runs on the server for every write (the admin runs the same rules for instant feedback, generated from the schema). A schema change is validated too: renaming or removing a field that holds data needs confirmation, and data is never dropped silently (old keys stay in JSON until an explicit clean-up).

**Queries:** `where` filters with `equals`, `not_equals`, `in`, `not_in`, `contains`, `like`, `greater_than(_equal)`, `less_than(_equal)`, `exists`, combined with `and`/`or`; sorting; pagination; full-text search on the title and text fields; `depth` to populate relationships and uploads. On PostgreSQL the query is compiled to parameterised SQL over `jsonb`; field paths are checked against the schema first. The in-memory demo mode uses an evaluator with the same semantics, and tests run against both.

**Localisation** follows the pattern the Sites module already uses: data holds the default language, `TranslationsJson` holds per-locale overrides of localised fields, reads merge with fallback (`?locale=ar`). Languages (code, name, direction, default, enabled) are a global setting; Arabic is right-to-left in both admin and website.

**Hooks:** an internal pipeline (`beforeValidate`, `beforeChange`, `afterChange`, `beforeDelete`, `afterDelete`, `afterRead`) for code-defined behaviour such as slug generation, usage indexing and cache purge. Dynamic collections cannot run arbitrary code from the admin (security); they get built-in actions and webhooks instead.

**Bulk actions:** publish, unpublish, delete, duplicate, set a field value, export CSV; each item still passes permissions and validation, and the result reports per item.

---

## 6. Permissions engine (RBAC)

- **Roles** are rows in `CmsRoles` with a permission matrix: for each resource (`collection:<slug>`, `global:<slug>`, `media`, `forms`, `submissions`, `redirects`, `users`, `roles`, `settings`, `collections` (schema), `api-keys`, `webhooks`, `audit`), the actions `read`, `create`, `update`, `delete`, `publish`, `manage`.
- **Built-in roles** (cannot be deleted, can be copied): Super Administrator, Administrator, Editor, Content Manager, Marketing Manager, Viewer. **Custom roles** are created in the admin.
- **Document-level rules** per resource and action: `all`, `own` (created by the user), `published only`, or a condition on a field (for example `site = diraco`). They become query filters, so a list never contains documents the user may not read.
- **Field-level rules:** a role can be denied read or update on specific fields; the API removes unreadable fields from responses and rejects writes to fields that may not be changed.
- **Assignment:** `CmsUserRoles`. Without an explicit assignment the role follows the existing enum (SuperAdmin → Super Administrator, Admin → Administrator, Editor → Editor, others → no CMS access), so staff keep today's access and nobody else gains any. Journalists and other accounts get CMS access only through an assigned role.
- **Enforcement:** every CMS endpoint calls the engine in the Application layer. Existing endpoints and policies (`Editorial` etc.) are untouched. A user's roles are read once per request; a role change applies from the next request.
- **Admin sign-in:** users whose only CMS access comes from a custom role can sign in to the admin. The JWT and the existing sign-in flow stay the same; the admin asks `GET /api/v1/cms/me/permissions` and builds its menu from the answer.
- **Super Administrator safety:** the last Super Administrator cannot be demoted or deleted.

---

## 7. Versions, drafts, publishing, locking and audit

- **Drafts:** editing never touches the live content. The working copy lives in `CmsDrafts`; the live data stays in the storage table (for pages: `SitePages`, so the website and its API keep serving the published version).
- **Autosave:** the editor saves the draft every few seconds of inactivity. One rolling autosave version per user per document, so history does not fill up.
- **Publish:** validates, copies the draft into the live data, writes a version, clears the draft, writes the audit log, fires webhooks and purges the website cache. **Unpublish** hides the document from the public API.
- **Scheduled publishing:** `CmsSchedules` and a `CmsSchedulerWorker` (same pattern as `ScheduledPublishingWorker`) publish or unpublish at the given time, with retries and errors shown in the admin.
- **History:** every publish and manual save creates a version (with optional note). Versions are listed with author and time, can be **compared** field by field (server-computed diff, side-by-side view) and **restored** (restore creates a new draft, never rewrites history). A per-collection limit prunes the oldest versions but always keeps published ones.
- **Locking:** opening a document takes a lock that a heartbeat renews; others see "being edited by …" and open read-only. Users with `manage` permission can take over. Locks expire on their own when a browser closes.
- **Audit:** every change writes an `AuditLog` row with the user, action, resource, changed field paths, IP and time. The audit screen filters by user, resource, action and date and links to the versions.

---

## 8. Visual page builder and live preview

- **Blocks:** the existing ones (hero, text, split, cards, contacts, collection, contact details, notice, call to action) plus new ones: image gallery, video (uploaded or YouTube/Vimeo through an allow-list), feature grid, testimonials, statistics, pricing table, form, navigation, footer, buttons/links row, spacer/divider, and safe custom HTML (sanitised on the server; no scripts, no event handlers, iframes only from allowed hosts).
- **Every block has a schema** in the field engine, so the same validation and editor fields apply, and new block types are added in one place (server schema + admin editor + website renderer).
- **Editor:** a three-pane builder: block outline (drag and drop to reorder, keyboard reordering for accessibility), live preview in the centre, settings of the selected block on the right. Add, remove, duplicate, copy/paste blocks; undo and redo (history stack per session); inline editing of headings and text inside the preview.
- **Responsive preview:** desktop, tablet and phone widths, plus Arabic (right-to-left) preview.
- **Live preview:** the preview is the real website (`apps/web`) in an iframe on a `/preview` route. The admin sends the unsaved draft to it with `postMessage` (origin-checked); the website renders it with the same components it uses in production. A signed, short-lived preview token lets the website load a saved draft (shareable preview link) without making drafts public.
- **Reusable and global blocks:** a block can be saved as a reusable block (`reusable-blocks` collection) and inserted by reference; editing it updates every page that uses it. Header and footer are global blocks edited in the same builder.
- **Layouts:** a page chooses a layout (standard, full width, landing without header/footer, article); layouts are defined in the website code and listed by the API.
- **Dynamic content blocks:** a block can list items from any collection with filters, sort and limit (extends the existing `collection` block).
- **New pages at any address:** a catch-all route in `apps/web` serves published CMS pages by path. Existing routes always win, so no current page can be shadowed; the admin warns when a slug collides with an app route.

---

## 9. Media manager

- Upload by button or drag and drop (several files at once), with progress, into folders.
- Images, videos and documents (PDF and office files), with type and size limits from the existing upload validation.
- Grid and list views, search, filter by type, folder and usage; rename, alt text, caption, description, focal point; replace a file while keeping its ID and every place it is used.
- Metadata: size, dimensions, type, uploader, dates, where used.
- **Usage index:** every save scans upload, rich-text and block fields and updates `CmsAssetUsages`, so "where used" and "delete unused" are exact. Deleting a used asset is refused unless forced by a user with `manage` permission.
- **Optimisation:** images get WebP variants (for example 320, 640, 1024, 1600 px and a thumbnail), generated by a background job. The website uses them with `srcset`. This needs an image library (see section 15).
- Files go to the existing storage (`S3StorageService` / local uploads) and are served through the existing media URLs and CDN settings.
- The existing audio/video media screens stay as they are.

---

## 10. Global settings and the live website

Editable per site in the admin, applied on the website:

| Global | Contents | Used by the website |
|---|---|---|
| Site (existing `Site`) | Name, tagline, logo, favicon, contact details, social links, legal notice | Header, footer, metadata |
| Header | Navigation (nested menus), buttons, announcement bar | `Header.svelte`, `MobileNav.svelte` |
| Footer | Link columns, bottom text, social links | `Footer.svelte` |
| Theme | Brand colours, typography choices, extra CSS variables (validated, no free CSS injection) | `:root` variables in the layout; defaults are the `DESIGN.md` tokens |
| SEO defaults | Title template, description, social image, robots rules, sitemap options, organisation structured data | All pages, `robots.txt`, `sitemap.xml` |
| Integrations | Analytics IDs and other public configuration; shows whether server-side keys exist | Layout scripts (only after cookie consent) |
| Cookies | Banner text, categories, consent behaviour | Cookie banner |
| Maintenance | Website maintenance mode, message, who may bypass | `hooks.server.ts` |
| Strings | Interface texts (labels, buttons) per language, with fallback to the code values | Components that opt in |
| Languages | Enabled languages, default, direction | Admin and website |

The website loads the published globals in `+layout.server.ts` with a short cache, and **falls back to today's hard-coded header, footer and navigation** until something is published, so nothing changes visually on day one. Publishing purges the cache.

Pages such as the news reader, players and markets stay application pages whose *content* comes from their collections; their surrounding text becomes editable through the Strings global where it makes sense.

---

## 11. Forms, SEO and redirects

**Forms:** form builder (text, e-mail, phone, number, textarea, select, checkbox, radio, date, file upload, hidden, consent), reordering, per-field validation, success message or redirect, e-mail notifications (to staff and confirmation to the sender), submissions list with search, filters, detail view and CSV export. **Spam protection:** honeypot field, minimum fill time, rate limiting (existing limiter) and an optional CAPTCHA provider configured through environment variables. E-mail goes through a new SMTP sender in the API (built into .NET, no new package), configured with environment variables; while it is not configured, messages are logged as today and the admin shows that e-mail is off. Forms are added to pages with the Form block. Submissions follow the permissions engine and can be deleted for privacy requests.

**SEO:** every page and collection with `seo` enabled gets title, description, canonical URL, Open Graph and X/Twitter fields, social image, `noindex`/`nofollow`, and structured data (Organization, WebPage, Article, Product, FAQ, BreadcrumbList) generated from fields. Slugs are generated and checked for uniqueness; changing a published slug offers to create a redirect automatically. A preview shows the search result and the social card. `sitemap.xml` adds CMS pages and documents and respects `noindex`; `robots.txt` is generated from the SEO global.

**Redirects:** list with search, import/export CSV, 301/302/307/308, hit counter, loop detection and validation. Applied in `apps/web/src/hooks.server.ts` from a cached table, before any route.

---

## 12. API and developer management

- **REST API:**
  - Admin: `/api/v1/cms/collections`, `/api/v1/cms/collections/{slug}/documents` (list, create, read, update, delete, duplicate, bulk), `/…/{id}/draft`, `/…/{id}/publish`, `/…/{id}/unpublish`, `/…/{id}/versions`, `/…/{id}/versions/{n}/restore`, `/…/{id}/lock`, `/api/v1/cms/globals/{slug}`, `/api/v1/cms/assets`, `/api/v1/cms/forms/{id}/submissions`, `/api/v1/cms/redirects`, `/api/v1/cms/roles`, `/api/v1/cms/me/permissions`, `/api/v1/cms/schema`.
  - Public (published content only, cached): `/api/v1/cms/public/{site}/pages/{path}`, `/…/collections/{slug}`, `/…/globals`, `/…/redirects`, `/…/forms/{slug}/submit`.
  - The existing `/api/v1/sites/...` endpoints keep their responses.
- **Typed service layer:** Application-layer services behind interfaces; the TypeScript SDK gets a typed `cms` client, and `GET /api/v1/cms/schema` describes every collection so types can be generated.
- **Documentation:** CMS endpoints appear in the existing Swagger document; an API page in the admin lists collections, fields and example requests generated from the schema.
- **API keys:** the existing API key system gets CMS scopes (`cms:read`, `cms:write`, `cms:publish`, per collection), managed from the admin. Keys are hashed, shown once, can expire and be revoked.
- **Webhooks:** CMS events (`document.created`, `.updated`, `.published`, `.unpublished`, `.deleted`, `form.submitted`, `asset.uploaded`, …) go through the existing webhook endpoints and delivery worker (HMAC signatures, retries, SSRF protection) via an internal CMS application. The admin manages endpoints, sends test events and shows delivery logs with redelivery.
- **Rate limiting and health:** the existing limiters apply (`admin`, `public`, per-key limits); the admin shows API health from the existing status endpoints and recent error rates from usage events.

---

## 13. Dashboard

Real numbers from the database, with simple SVG charts (no chart dependency): pages and documents by status (published, draft, changed, scheduled), recent edits and activity (audit log), active editors, media totals and storage used, form submissions over 7/30 days, pending scheduled publications and failed schedules, webhook delivery failures, system and API health, plus the existing platform figures. Website analytics: page views for website pages, collected server-side without cookies only when analytics is enabled in settings; otherwise the dashboard says so.

---

## 14. Admin interface

- Original design that fits the Arabic Diraco brand: the existing admin tokens, refined into a small design system (buttons, inputs, tables, tabs, menus, toasts, empty states, skeletons), **light and dark mode** with a toggle and system preference.
- Collapsible sidebar built from the user's permissions; command palette extended to documents of every collection and to actions ("New product", "Go to redirects").
- Keyboard shortcuts (`Ctrl/⌘+K` search, `Ctrl/⌘+S` save draft, `Ctrl/⌘+Shift+P` publish, `Ctrl/⌘+Z`/`Y` undo/redo in the builder, `?` shortcut list).
- Context menus on rows, blocks and assets (open, duplicate, copy link, publish, delete).
- List views with saved column choice, filters, sort, pagination, bulk select.
- Accessible: keyboard navigation, focus management, ARIA labels, sufficient contrast, reduced motion, right-to-left support.

---

## 15. Dependencies and licences

| Need | Proposal | Licence | Why |
|---|---|---|---|
| Rich-text editor (admin) | TipTap (`@tiptap/vue-3`, starter kit, link, image, table extensions), on ProseMirror | MIT | A reliable editor is not realistic to write from scratch. Stored as JSON; the website uses our own renderer, so no HTML from the editor reaches pages |
| Image variants (API) | SkiaSharp with Linux native assets | MIT | The API has no image library. ImageSharp is avoided because its split licence can require a paid licence for companies |
| Everything else | No new dependencies: drag and drop, charts, diff, sanitiser, query compiler are written in the repo | — | Keeps the bundle small and avoids licence questions |

No Payload package is installed. Payload's MIT-licensed design is used as a reference for concepts only.

---

## 16. Testing and verification

- **Real PostgreSQL:** a local PostgreSQL 16 server runs the API during development and integration tests, so every phase is verified against the actual database (tables, JSONB queries, indexes, transactions). The in-memory mode keeps working for the demo.
- **Unit tests:** field validation, query compiler (including injection attempts), permission evaluation, diff, sanitiser, slug and redirect rules.
- **Integration tests:** every endpoint with each built-in role, including denied cases (403) and field stripping; draft → publish → version → restore; locking; schedules; webhooks.
- **Regression:** the full existing test suite, the existing Sites API responses (snapshot), and builds of `apps/admin` and `apps/web` must pass after every phase.
- **End to end:** Playwright scripts drive the admin and the website (desktop and phone), with screenshots for review.
- After each phase: test results, database checks, permission checks, regressions, a short "done / remaining" note in `docs/cms/progress.md`.

---

## 17. Phases

| Phase | Delivers | Verified by |
|---|---|---|
| 1 | This analysis and plan | Your approval |
| 2 | CMS core: `Cms*` tables and bootstrap, resource model, permission engine skeleton with built-in roles, audit writer, local PostgreSQL test setup | Tables created on an empty and an existing database; existing tests green |
| 3 | Collection and field engine: dynamic collections, all field types, validation, JSONB queries, collections schema editor and generic list/edit screens in the admin | Create a "Products" collection with every field type, CRUD, filter, sort, bulk edit through the API and the admin |
| 4 | Content editor (rich text, relationships, uploads, arrays, blocks) and media library (folders, upload, metadata, variants, usage) | Upload, reuse, replace and delete-unused flows; variants generated; usage correct |
| 5 | Visual page builder with live preview; `pages` adapter on `SitePages`; new blocks in `apps/web`; catch-all CMS route | Build a new page in the admin, preview on three widths, publish, open it on the website; corporate pages unchanged |
| 6 | Permissions and user management: role editor, assignments, field and document rules, admin menu from permissions | Each role tested against each endpoint; denied writes and hidden fields |
| 7 | Versions and publishing: drafts, autosave, history, compare, restore, schedules, locking, audit screen | Full lifecycle tests; two-browser lock test; scheduled publish fires |
| 8 | SEO, forms, globals: settings screens, header/footer/theme on the website, redirects, sitemap, robots, structured data, form builder and submissions | Change the menu in the admin and see it on the website; form submit with spam checks and CSV export; redirects work |
| 9 | API and integrations: CMS API keys and scopes, webhooks and logs, schema endpoint, API docs page, SDK | Key with limited scope refused outside it; signed webhook received by a local test server |
| 10 | Dashboard, dark mode polish, keyboard shortcuts, performance (indexes, caching), accessibility pass, documentation | Dashboard numbers match database queries; Lighthouse/axe checks; full regression run |

Each phase is committed and pushed separately with its tests. Nothing is deployed to Netlify.

---

## 18. Risks and how they are handled

- **Size:** this is a large system. Phases keep every step working and reviewable; nothing half-built is exposed in the menu.
- **No migrations in the repo:** additive, idempotent DDL in `CmsBootstrap`, tested on an empty and on an existing database. Introducing EF migrations later stays possible.
- **JSONB querying:** indexed fields get expression indexes; large collections use keyset pagination.
- **Website cache staleness:** short cache plus purge on publish; preview never cached.
- **Theme edits vs `DESIGN.md`:** the theme global starts with the `DESIGN.md` tokens and only overrides variables; it cannot restore old styles by accident because components stay as designed.
- **Production hosting:** the API is not online yet; all verification happens locally until it is.
