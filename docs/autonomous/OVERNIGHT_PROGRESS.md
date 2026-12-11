# Overnight progress

One entry per cycle, newest last. Each entry: what was done, test evidence, commit, next task.

## Cycle 0 — 10 Dec 2026: inventory and plan

- Checked all four repositories and their open PRs; the monorepo branch `claude/intelligent-archimedes-ciivnu` holds
  the newest work, so the run continues there.
- Read the DIRACO 3.0 audit and roadmap. G2 (technology registry, SBOM, licence check, secret scanning) is next and
  needs nothing from the owner.
- Wrote this folder: master plan, implementation register, architecture discoveries, known issues.
- Next: G2.

## Cycle 1 — 10 Dec 2026: G2 backend (commit a3734ddd)

- Technology registry in the API: projects with licence, method of use, repository health, integration lifecycle
  (research → licence/security/compatibility review → technical proposal → approval → integration → testing →
  monitoring). One licence policy file (7 classes, 75 licences) decides per licence and use: allowed, review, owner
  must accept, or not allowed. Approval for integration (high impact) and licence acceptance (critical, two people)
  go through the existing approval engine; nobody approves their own request.
- GitHub inspection reads only public metadata (licence, last push, latest release, advisories), through a typed
  HTTP client with a time limit, a size limit and an optional read-only token from the environment.
- SBOM import (CycloneDX 1.4–1.7 JSON, at most 15 MB): every component checked against the policy.
- Decisions, SBOMs and their components are append-only: database triggers refuse UPDATE, DELETE and TRUNCATE.
- Evidence: unit 401/401; integration 127/127 in memory and 127/127 on PostgreSQL 16.

## Cycle 2 — 10 Dec 2026: G2 in CI (commit f65e8a25)

- New CI job `supply-chain`: gitleaks over the whole history, Python tests, SBOM of NuGet (CycloneDX) and pnpm
  (`tools/supplychain`), merged and checked against the licence policy; the SBOM is kept as a build artifact. The
  Docker job now waits for it.
- gitleaks found 33 hits in the history; all reviewed and listed with reasons in `.gitleaksignore` (docs examples,
  test fixtures, placeholders, a public logo.dev key). One is a Firebase web key from an unrelated project that was
  committed and later deleted — see known issue 11.
- Evidence: pytest 52/52; real SBOM 728 components, check passed; a planted fake token makes gitleaks fail.

## Cycle 3 — 11 Dec 2026: G2 admin pages and browser test

- SDK `client.technology` and admin pages: registry list with filters and counts, project page (lifecycle, licence,
  repository health with advisories, details, permanent history, edit, inspect, send for approval, ask for licence
  acceptance, remove), SBOM list with import, SBOM page with filters and paging, licence policy matrix with a checker.
- New endpoint `GET /api/v1/technology/access` so pages show only what the person may do.
- Found in the browser test and fixed: a GitHub 403 was always called a rate limit (now only when GitHub says so;
  otherwise GitHub's reason is shown); a 404 on the advisories list counted as "no advisories" (now "unknown", which
  needs a written security review before approval).
- Browser run (desktop, tablet 820 px, iPhone 13), local API and admin on PostgreSQL: added a project, inspected it on
  GitHub, asked for licence acceptance (approved by two other people), finished the reviews, sent it for approval
  (the requester can't approve it; another person did), moved it to Integration; an SSPL library shows "Not allowed"
  with no way to ask for acceptance; imported the CI SBOM (728 components, 727 allowed, 1 for review); filters and
  search work; no page scrolls sideways.
- Evidence: unit 401/401; integration 127/127 in memory and on PostgreSQL; admin vue-tsc only the 12 older errors;
  admin tests 6/6; admin production build passes.
- Next: platform QA sweep (queue item 2).

## Cycle 4 — 11 Dec 2026: platform QA sweep

- Swept every admin route (36) and website route (34) at 1440 px, 820 px and iPhone 13 with the local API on
  PostgreSQL: 216 page visits, checked for page errors, failed API calls, sideways scrolling and empty pages
  (script kept outside the repo; findings below).
- Fixed: the admin dashboard scrolled sideways on a phone (466 px content in a 390 px screen) because long audit lines
  could not wrap.
- Fixed: **every podcast episode page returned 404.** The show page links episodes by slug, but the API could only
  find an episode by id, and episode slugs are only unique within one podcast. New endpoint
  `GET /api/v1/podcasts/{podcast}/episodes/{episode}` (each by slug or id) finds the episode inside its podcast and
  does not count a play; the SDK has `getPodcastEpisode`, and the website's episode page uses it.
- Fixed: home, saved and profile lists link an episode as `/podcasts/{episodeId}`; that address now redirects (301) to
  the episode's own page instead of a 404.
- Fixed (security): an unpublished episode could be read by anyone through `GET /api/v1/episodes/{id}`. It now follows
  the same rule as the audio: only the podcast's creator and admins see drafts.
- Fixed (data): opening an episode page counted as a play. Page loads no longer count; `GET /api/v1/episodes/{id}`
  still counts one unless `?trackPlay=false` (kept for existing callers).
- Fixed a flaky test: two media tests marked an upload "ready" while the media worker in the test host could still
  overwrite it; they now wait until the worker has let go of the file. Before: 3 of 4 runs failed when run beside the
  new tests; after: 9 of 9 passed.
- Not a fault: images from images.unsplash.com don't load in this cloud environment (host blocked); the demo seed uses
  them.
- Evidence: unit 401/401; integration 130/130 in memory and 130/130 on PostgreSQL 16 (3 new episode tests); website
  tests 74/74 (2 new); website and admin production builds pass; curl and browser checks of the episode page
  (200 on desktop, tablet and phone, no sideways scrolling), unknown episode 404, old id link 301 to the working page,
  play count unchanged after page views.
- Next: G5 event registry (queue item 3).

## Cycle 5 — 11 Dec 2026: G5 event registry

- Found: the outbox (`OutboxMessages` + worker) existed but nothing wrote to it, two API instances would have delivered
  the same message twice, and a message that used all attempts stayed "pending" for ever without anyone seeing it.
- Built the event registry on it (`docs/platform/events.md`):
  - a catalogue of 9 event types with versioned JSON Schemas (draft-07, strict), checked with NJsonSchema (MIT) after
    rejecting JsonSchema.Net 9 (maintenance-fee EULA) and Corvus.Json.Validator (compiles code at run time);
  - publishers in identity (registration), products (created, status changed), ledger (posted, reversed), approvals
    (each vote, correlated with what the approval ran), content (article and episode published, staged inside
    `SaveChangesAsync`) and technology (project approved);
  - delivery with a lease and a concurrency token, one delivery row per consumer, backoff from 5 s to 1 h with jitter,
    dead letters after the consumer's attempt limit, replay with a reason (audited) or through an approval request;
  - database triggers that refuse any change to what an event says happened; existing rows are migrated in place
    (`20261211_10_event_registry`);
  - permissions: `platform-events` read / update / manage; personal and financial data only with manage;
  - the first consumer, `developer-webhooks`, queues public events for developer webhooks once per event and endpoint;
  - admin page Developers → Event log (events, failed deliveries, event types with schemas, consumers, detail window
    with replay), SDK `client.events`.
- Fixed during the browser test: "Failing now" also counted dead letters, so one failed delivery showed in two cards;
  it now counts only deliveries that will be tried again (test added). The classification labels made the Event types
  tab scroll sideways on a phone.
- Evidence: unit 408/408 (7 new); integration 137/137 in memory and 137/137 on PostgreSQL 16 (7 new); admin unit
  tests 9/9 (3 new); admin type check: no new errors (12 old ones remain); admin production build passes. Live run on
  the local PostgreSQL database with the older table: the migration converted 2 old rows, the trigger refused an edit
  of an event's data and allowed a status change. Browser run at 1440 px, 820 px and iPhone 13: real events from the
  API (product created and retired, article published, account registered), filters, detail, a delivery set to failed
  in the local database and replayed from the page (delivered again by the worker, 1 audit row), a role with read
  only (personal data hidden, no replay button), an editor without the role (no menu item, permission message); no
  sideways scrolling on any tab or in the detail window.
- Next: G3 corporate structure (queue item 4).

## Cycle 6 — 11 Dec 2026: G3 corporate structure

- Found: legal entities (E1) had names, registrations and products, but no owners, officers, resolutions or dates; the
  approval engine and event registry (G1, G5) were ready to carry adoption and changes.
- Built (`docs/platform/corporate.md`):
  - six tables with migration `20261211_11_corporate_structure` and PostgreSQL triggers that freeze adopted
    resolutions (update, delete, truncate);
  - holdings with history: at most 100 % on every day of a holding's period, no circles on overlapping days, an
    optimistic `StructureVersion` against concurrent edits, group interest calculated per day through every path;
  - offices with role and signing authority (an auditor can't sign), held by a party or a group company;
  - resolutions adopted only through approval operation `corporate.resolution.adopt` (high impact, never by the
    requester), checked against a SHA-256 digest of the text, numbered on adoption, event
    `corporate.resolution.adopted`; events for holding and office changes;
  - governance calendar with monthly/quarterly/yearly items (done → next one), overdue items kept in view, and dates
    added from offices that end and licences that expire (the latter only for readers of the regulatory register);
  - permission per company (`corporate:{entity}` read/update/publish) plus `corporate-parties`; hidden owners show only
    as a percentage; menu item only for readers of at least one company;
  - API `/api/v1/corporate`, SDK `client.corporate`, admin pages Legal → Corporate structure (structure chart with an
    "on date" view, calendar, people and organisations) and a page per company (owners, officers, resolutions,
    calendar, profile).
- Fixed during the browser test: every draft resolution looked "waiting for approval" outside the create response
  (`Guid.Empty` from `GetValueOrDefault`; test added); structure cards stacked vertically (`.cms-card` is a column);
  the people tab made a phone page 552 px wide after a tab switch (hidden column heading escaping the table's scroll
  box). Finished an unused calendar kind: offices that end now show as dates (test added).
- Evidence: unit 418/418 (10 new); integration 143/143 in memory and 143/143 on PostgreSQL 16 (6 new); admin unit tests
  15/15 (6 new), portal 48/48, website 74/74; admin type check: no new errors (12 old ones remain); admin production
  build passes. Live run on the local database: migration applied to the existing database, triggers present, dev
  group of six companies created through the API (Leasing group interest 65 %, a 105 % holding refused). Browser run at
  1440 px, 820 px and iPhone 13: structure chart and date view, calendar (overdue AGM marked done → next year's item),
  new date, people search and add, a 105 % holding refused in the form, officers, a resolution asked for by one
  person, approved by another in the approvals inbox, shown as #1 Adopted and read-only; an editor without the role
  sees no menu item and gets "not found" for a company; no sideways scrolling on any tab or popup.
- Next: the owner sent a neobank and brokerage brief (11 Dec 2026): first a brokerage audit and architecture on the
  existing platform (simulated trading only), see `AUTONOMOUS_MASTER_PLAN.md`.

## Cycle 7 — 11 Dec 2026: B0 brokerage audit and B1a simulated brokerage backend

- Owner brief (11 Dec 2026): neobank, open-source financial infrastructure and DIRACO Brokerage, white screens, real
  trading disabled. Audit and architecture: `docs/brokerage/open-source-audit.md` (Ghostfolio, OpenAlgo and LibreFolio
  are AGPL, so reference only; OpenBB blocked on a changed owner; Fineract, Hyperswitch, Kong, Temporal by licence and
  fit) and `docs/brokerage/architecture.md`.
- Built (`Application/Brokerage`, migration `20261211_12_brokerage_simulation`, API `/api/v1/brokerage`):
  - 24 instruments (the website's 20 stocks and 4 ETFs) with a year of simulated daily prices and a market worker
    that moves prices every 30 seconds in Development only;
  - practice accounts (one per person, numbered `SIM-…`) with simulated deposits and withdrawals: a request key per
    move, a cap of 100,000 practice money, never more out than is there;
  - orders: market, limit, stop and stop limit, day or good till cancelled, by quantity or by amount (fractional),
    preview, modify and cancel, client order ids; a strict status table and an event per step;
  - risk checks before the broker: buying power with cash held back for open buys, shares held back for open sells,
    a 50 % price band, tick and decimal steps, maximum order value and open orders, kill switch, halted instruments,
    restricted and closed accounts;
  - a broker adapter interface with the simulated broker (fill, partial or reject per instrument) and its own record
    of fills and cash; a live adapter needs a reviewed migration and the owner;
  - a double-entry client ledger for cash and securities at average cost: every balance comes from it; PostgreSQL
    keeps it insert-only and balanced at commit, refuses overdrafts and anything but `simulation`;
  - reconciliation of the ledger against the broker's record, breaks with resolutions, and corrections only through
    approval operation `brokerage.correction` (high impact, never by the requester);
  - admin API: overview, accounts with status changes, orders with staff cancel, instruments and manual prices,
    settings with a version check, reconciliation; everything audited; events `brokerage.account.opened`,
    `brokerage.cash.moved`, `brokerage.order.status`, `brokerage.order.executed` in the event registry.
- Fixed: ledger entries had number 0 on the in-memory test provider (non-key identity); quantities and prices came
  back as `233.82000000` from PostgreSQL.
- Evidence: unit 439/439 (21 new); integration 153/153 in memory and 153/153 on PostgreSQL 16 (10 new). Earlier smoke
  run against a fresh local database through HTTP: open, deposit, repeat deposit, preview, buy, sell, refused oversell,
  admin overview, a listener refused from admin, manual price, reconciliation with no breaks.
- Next: B1b — SDK, white investor pages on the website, admin pages, browser test.

### Checkpoint

- Branch `claude/intelligent-archimedes-ciivnu`, draft PR #3. Last commit: see `git log -1` (cycle 7).
- Resume: start PostgreSQL (`su postgres -c "/usr/lib/postgresql/16/bin/pg_ctl -D /var/lib/postgresql/ewos-test2 -o '-p 55432 -k /tmp' -l /tmp/pg55432.log start"`),
  run the integration tests with `ARABICDIRACO_TEST_POSTGRES="Host=/tmp;Port=55432;Username=postgres;Database=postgres"`,
  then take the first open item in `AUTONOMOUS_MASTER_PLAN.md`.

## Cycle 8 — 11 Dec 2026: B1b brokerage screens

- API: a repeated order (same client order id) now answers 200 with the first order, a new one 201;
  `GET /brokerage/admin/access` tells the admin which brokerage actions the person may take.
- SDK: `client.brokerage` with types for market data, accounts, orders and admin.
- Admin pages: overview, accounts, account detail, orders, instruments, reconciliation, settings (details in
  `docs/brokerage/architecture.md`, "Screens (B1b)").
- Website: white practice market at `/invest` and `/invest/{symbol}` with a new candlestick chart, and a "Practice" tab
  on the markets pages.
- Fixed while testing: texts that said paused trading holds working orders (it doesn't; halting does), the settings
  fee examples (now the backend's rounding), a reconciliation subtitle that claimed a nightly run, the share-decimals
  limit (6), the price step shown as $0.0100, and an empty "Vol 0" for today's bar.
- Blocked: the person's own account screens on the website (B1c) need the website sign-in to reach the API (Known
  issue 27); question to the owner.
- Evidence: see "Tested (B1b)" in `docs/brokerage/architecture.md`.

### Checkpoint

- Branch `claude/intelligent-archimedes-ciivnu`, draft PR #3. Last commit: see `git log -1` (cycle 8).
- Resume: as in cycle 7; for the screens also start the API (`dotnet run --project src/ArabicDiraco.Api`), the admin
  (`pnpm -C apps/admin dev`) and the website (`pnpm -C apps/web dev`). Next open item: `AUTONOMOUS_MASTER_PLAN.md`
  (G4 risk register or the Python analytics service while B1c waits for the owner).
