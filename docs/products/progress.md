# Multi-product platform: progress

Plan and decisions: [architecture.md](architecture.md). Each phase is tested on the in-memory database and on
PostgreSQL 16, run in a browser, and committed to the pull request.

| Phase | Status |
|---|---|
| 1. Multi-domain engine | **Done** (10 Dec 2026) |
| 2. Product registry | **Done** (10 Dec 2026) |
| 3. Central identity integration | Next |
| 4. Product membership and authorization | Not started |
| 5. Template and theme switching | Not started |
| 6. Product-specific customer portals | Not started |
| 7. Insurance and car finance modules | Not started |
| 8. Product-specific admin workspaces | Not started |
| 9. AI product generator | Not started |
| 10. Security, testing and production readiness | Not started |

## Search, log in and "Become a member" on every product site (10 Dec 2026)

- **Same header as the main site:** every product site served by `apps/portal` now has the search box, the log-in picture and the "Become a member" button, in the same places and sizes as on the main site (desktop: on the logo row; phones and tablets: logo row with the picture and button, search on its own row underneath). Only the menu links differ per site, as set under Websites → Menu & footer.
- **They lead to the main website:** the search box sends `q` to `<main site>/search`, the picture opens `<main site>/login` and the button `<main site>/register`. The main site's address is the one an administrator sets under Menu & footer; without it, they are left out, like the menu links that point at the main website (`src/lib/mainSite.ts`).
- **Security header:** the portal allows forms to its own address only (`form-action 'self'`). For pages with the search box, the hook adds exactly the main site's origin to that one directive (`allowFormTarget`); a value that isn't a plain origin is ignored.
- **Picture:** the portal keeps a copy of the main site's `icons/user.png`; `brand.test.ts` checks it is the same file.
- **Not the same yet:** the main site's search suggests stocks, stories and pages while you type; on product sites, the box goes straight to the main site's results page. The portal's body font is the system font, the main site's is Inter, so the placeholder text looks slightly different.
- **Tested:**
  - portal vitest 48/48 (adds main-site links and the form-action rule) and svelte-check 0/0.
  - In the browser at 1440, 390 (iPhone 13), 360 and 320 px on the main site, DIRACO Insurance and DIRACO Pay: the box, picture and button have the same position and size. On phones they match to the pixel; on desktop the whole product header sits 4 px to the left, as before, because product pages are 8 px wider.
  - Searching "bitcoin" on DIRACO Insurance opens `localhost:3000/search?q=bitcoin`; the picture and button open the main site's log-in and sign-up, which continue exactly as on the main site.
  - No sideways scrolling.

## Same DIRACO logo on every product site (10 Dec 2026)

- Every product site served by `apps/portal` shows the main site's logo and wordmark (`/brand/arabic-diraco-logo.svg`) in the header, at the same sizes as the main site (40px; 34px on phones). The product name is no longer shown next to it; it stays in the link's accessible name, the page title and the footer line.
- The portal also uses the main site's browser-tab icons (`favicon.ico`, `favicon.svg`, `apple-touch-icon.png`); before, product sites had none.
- The portal keeps its own copies of these files; `src/lib/brand.test.ts` fails when they differ from `apps/web/static`.
- A website's own "Logo" setting is still used on the DIRACO company site (`apps/diraco`), not on product sites; the admin hint says so.
- Tested: portal vitest 44/44, svelte-check 0/0; in the browser (desktop 1440 and iPhone 13) the logo on the main site, DIRACO Insurance and DIRACO Pay has the same file and the same size.

## Split header style for product sites (10 Dec 2026)

The owner asked for this header on DIRACO Insurance, with the same menu bar and footer as the main website. The
reference was a financial-services landing page; only its layout is used, with DIRACO's own text, drawing and style.

### What works

- **New header style "Split"** (`hero` block, variant `split`, portal `SplitHero.svelte`):
  - Left: a dark panel with the page title, summary and button, and a small line with a link at the bottom.
  - Right: the block's picture, or without one a soft relief drawing (`/illustrations/relief.svg`, original). On it,
    a white card with a title line and status lines (the last one is the current step, with an optional tag and a
    right-side value), and small cards of their own for lines marked "featured".
  - The headline starts on the same line as the page content and the menu. On screens up to 900 px the text comes
    first and the picture below, both edge to edge.
  - The cards only illustrate; screen readers skip them. The admin help says not to put real customer data in them.
- **The menu bar and footer are the shared ones** of every DIRACO website (see below); the header doesn't change them.
- **Admin:**
  - Style "Split: dark text panel and a picture with status cards" in the header block. Each style now shows only its
    own fields: the standard header no longer shows a floating-card list it never used.
  - "Add a set of sections… → Insurance header (split)" adds the header with example claim steps. When the page
    already has a header, the admin asks before replacing it; sets with other sections still ask before adding them.
  - Fixed: a newly added block now opens for editing. Before, nothing opened on an empty page and the wrong block
    opened on others.

### Tests

- Portal `svelte-check` 0 errors, 0 warnings, 40/40 tests; admin 6/6 tests, type check only the 12 old errors; both
  builds pass.
- **Browser run** (local, PostgreSQL): gave the local DIRACO Insurance product its own website, made its homepage in
  the admin (a standard header replaced by the set after the question, plus a cards block) and saved.
  - Desktop 1440 px, tablet 820 px and iPhone 13: the split header shows with both cards; the headline lines up with
    the menu and the content (160 px on desktop, 20 px on tablet and phone); no sideways scrolling; no console errors.
  - The shared menu bar and footer show on the insurance site with its hidden links left out.
  - The payment page's large-picture header and the DIRACO homepage's standard header still render and edit as
    before.

## Payment landing page sections (10 Dec 2026)

Product sites can now have a full landing page for a payment or finance product, built in the admin from page blocks.
The structure follows the reference design the owner sent (a payments app landing page); the texts, drawings and
look are DIRACO's own, in the house style of `DESIGN.md`. No texts, photos, logos or brand of the reference are used.

### What works

- **Seven new block types**, rendered by the portal (`apps/portal/src/lib/components/blocks/`):
  - **Picture tiles** (`showcase`): large picture tiles with a label bar; a highlighted tile gets a dark bar.
  - **Benefits with tabs** (`tabs`): titles on the left, picture in the middle, the chosen benefit on the right. Real
    tabs: arrow keys, Home and End work, and screen readers hear a tab list.
  - **Feature banner and cards** (`features`): the first item is a wide coloured banner, the rest are cards.
  - **Dark band with photo cards** (`band`): a dark band with photo cards, a closing line and one button. Cards
    without a photo get faint rings.
  - **Plans and prices** (`pricing`): plans side by side, with a Monthly/Yearly switch when a plan has a yearly price.
    Prices and the lines under them are shown exactly as typed; the website never calculates an amount. Under a yearly
    price only the yearly line is shown. Prices, buttons and lists line up across plans.
  - **Customer quotes** (`testimonials`): a quote without a name is not shown, and the section stays hidden until it
    has one.
  - **Questions and answers** (`faq`): questions that open to show the answer, then a line with a button.
- **Large picture header** (`hero` with style "Large picture with the headline on it"): the headline on a dark picture,
  with an optional floating card (e.g. "Coffee House · Payment completed · AED 36.17"). Without a picture it shows a
  drawn card.
- **Admin:**
  - The block editor has the new types. Each item field now has a visible label.
  - An image field whose preview can't load says so instead of showing a broken image.
  - "Add a set of sections… → Payment app landing page" adds all eight sections at once. The note under it asks the
    editor to check every claim, type real prices, add only real quotes, and check the licence in the regulatory
    register.
- **The template leaves prices and quotes empty** and its benefit and question texts say what to write. So nothing
  invented is published.
- **Drawings:** five original illustrations in `apps/portal/static/illustrations/` (card, two phones, QR code, receipt).
  The QR code is decorative and can't be scanned.
- **Phones:** every row of tiles, cards, plans and quotes is one row to swipe sideways; the page itself never scrolls
  sideways.

### Changed

- The block editor's items editor is shared by all block types that have items; old Cards and Enquiry types blocks
  edit as before, now with labels.
- No API or database change: a page's sections are stored as JSON, so the new block types only needed the SDK types,
  the portal and the admin.

### Tests

- Portal: `svelte-check` 0 errors, 0 warnings; 40/40 unit tests. Admin: 6/6 unit tests; type check shows only the 12
  old errors in untouched files. Builds of the SDK, portal and admin pass.
- **Browser run** (local, PostgreSQL), desktop 1440 px and iPhone 13:
  - Created a local product "DIRACO Pay" on `pay.localhost` with its own website, then made its homepage in the admin
    with the "Payment app landing page" set, typed example prices and three example quotes, and saved.
  - All eight sections render. Tabs change on click and with the arrow keys, Home and End. The Monthly/Yearly switch
    changes every price and the line under it. Questions open and close.
  - No page scrolls sideways on the phone. No errors in the browser console.
  - The DIRACO homepage and the insurance product site still render as before; the old Cards and Enquiry types blocks
    still edit in the admin.

### Known limits

- **Pictures in the admin:** the drawings live on the portal, so the admin can't preview `/illustrations/...`. It says
  "No preview here" instead of showing a broken image; the product site shows them.
- **Payment services may need a licence** in each country; the product's regulatory register and legal review decide
  before it goes live.

## Shared menu bar and footer (10 Dec 2026)

Every DIRACO website shows the same menu bar and footer: the main website (`apps/web`) and every product site served
by the portal (`apps/portal`). Administrators edit one set of links in the admin under **Websites → Menu & footer**
and choose per link, and per footer group, which sites show it. So the links are not exactly the same everywhere.

### What works

- **One document, per-site visibility:** each link has a label (with an optional Arabic label), an address and the
  sites it is hidden on ("main" or a product key). Footer groups can be hidden per site too. Nothing is hidden by
  default, and until an administrator saves, every website gets the links the main website already had.
- **Links to the main website from product sites:** a path such as `/news` is a page of the main website. On a product
  site it becomes `{main website address}/news`; without that address the link is left out of product sites rather
  than pointing at a page the product doesn't have. A link marked "page of the site itself" stays on the product's
  own domain. Full addresses to other hosts open in a new tab; addresses on DIRACO product domains don't.
- **Admin page:** preview per site, reorder, add and remove links and groups, the main website address, "Default
  links", unsaved-changes bar and leave warning. Two administrators can't overwrite each other: a save based on an
  older version is refused with a reload button.
- **Websites:** both ask the API (`GET /api/v1/navigation/public?site=…&lang=…`) and keep the answer for 30 seconds,
  so a saved change shows within that time. If the API can't be reached they keep the last answer; the main website
  falls back to its built-in links.
- **Product sites look like the main website:** the portal's header and footer now use the main website's layout (logo
  row, menu row with a line across the window, one row to swipe sideways on phones; footer with a top row, a line,
  the other links and the copyright "… · Part of DIRACO" linking to the main website's About page). The product's
  name or logo, contact details and legal notice stay.
- **Permissions and audit:** only roles with `site.navigation` update (administrators) can save; editors get a 403 and
  don't see the page. Every save is in the audit trail with before and after. The public endpoint needs no sign-in
  and only returns what a site shows.

### Changed

- The portal no longer shows a product website's own menu and footer links (`navigation` and `footerLinks` of the
  website content); the shared menu replaces them. The product's contact details and legal notice are still shown.
- Main website: "Become a member", "Log in", the Arabic name and the bottom dock on phones are unchanged.

### Database, API and SDK

- Table `SharedNavigations` (migration `20261210_07_shared_navigation`): one row, the document as `jsonb`, and a
  revision number used as concurrency token.
- `GET /api/v1/navigation` and `PUT /api/v1/navigation` (signed in; `site.navigation` read and update).
- `GET /api/v1/navigation/public?site=main|{product key}&lang=en|ar` (anonymous, rate limit `resolve`, cached 30 s).
  Unknown sites get 404.
- SDK: `client.navigation.get()`, `.update(document, revision)`, `.forSite(site, lang)`.

### Tests

- Unit: link and address rules, normalizing, per-site output, translations, main-site paths without an address.
- Integration (in-memory and PostgreSQL): defaults, editor refused, anonymous admin read refused, per-site output,
  external links, translations, stale revision refused, audit row with before and after; unsafe addresses refused.
- Portal: navigation cache (one request per period, shared between visitors, keeps the last answer on failure).
- Browser: an administrator hid Markets, Meetings, TV and the Explore group on DIRACO Insurance and Our Investments on
  DIRACO Car Finance, and set the main website address. The main website kept all links; the insurance site showed
  the rest, linking to the main website; clicking About opened the main website. After showing Meetings again, the
  first visit 31 seconds later showed it. No sideways scrolling on phones.

### Known limits

- **auth.diraco.com** (separate Angular app) doesn't use the shared menu yet.
- **Sign-in buttons on product sites** come with central sign-in (phase 3).
- **The main website address** must be set in the admin before product sites show main-website links.

## Phases 1–2: domain engine and product registry

### What works

- **Product registry** (API, `products` platform module, can be switched off):
  - Create, list, update a product: key, name, description, maintenance message, settings (SEO, support contact,
    default language, analytics).
  - Status:
    - Draft → live → maintenance → retired.
    - Going live needs an active primary domain.
    - Only a draft that was never live can be deleted, and only after typing its key.
- **Domain registry:**
  - Any number of domains per product (limit set in configuration).
  - One primary per product; secondary domains can redirect to it.
  - Hosts are normalised: lower case, punycode for Arabic names.
  - Each host belongs to one product only.
  - Reserved platform hosts (API, auth, admin, media) are refused.
  - No domain is written in code: the platform domains, reserved hosts and the portal's DNS target are configuration.
- **Domain verification:**
  - "Check now" and a background check (every 10 minutes, each domain every 6 hours) call
    `https://<host>/.well-known/diraco-portal` with a random challenge.
  - The domain counts as connected only when the portal echoes the challenge and the host.
  - The check records the TLS certificate (valid, expiring within 21 days, invalid) and its issuer.
  - The check never follows redirects, and refuses private and reserved network addresses (also after DNS resolution,
    so DNS rebinding to an internal address is refused).
  - Results are audited, and the background check writes only when a status changes.
- **Resolution:**
  - `GET /api/v1/products/resolve?host=` returns the live product for a host.
  - The answer includes its primary host, whether to redirect, its public settings and its modules.
  - Drafts and retired products are never returned.
  - Anonymous, rate-limited per IP, cached for 30 seconds and cleared on every change.
- **Permissions** go through the central engine:
  - Resources `products` (create) and `product:{key}` (read, update, publish, delete), with `product:*` for all.
  - A user who may not read a product gets 404, not 403, so product keys don't leak.
  - Rules can require approval: "put live" and "delete" then become requests in the approval inbox, carried out as the
    requester once approved.
- **Product Management Center** (admin, Websites → Products):
  - **Product list:** status tabs and tiles.
  - **New product dialog:** suggests the key and the host.
  - **Product page:** with these tabs:
    - **Domains:** check status, TLS, the DNS record to add, primary and redirect controls.
    - **Settings.**
    - **Modules:** the first module is "Pages and navigation", which shows a website from the content system.
    - **Activity:** this product's audit trail.
  - It's also in the Ctrl+K search and the "+ New" menu, and shown only to people with product permissions.
- **Portal** (`apps/portal`, new SvelteKit app, one deployment for every product):
  - Resolves the request's host through the registry on every request, and caches answers for 30 seconds.
  - Unknown host: 404. Secondary domain: 308 to the primary. Maintenance: 503 with the message. Registry down: 503,
    not cached.
  - Renders the product's pages, menu, footer, SEO tags and analytics from the content module.
  - Strict content security policy with nonces. Links in content are limited to http(s), mailto, tel and paths.
  - Answers the domain check at `/.well-known/diraco-portal`.

### Database changes

Migration `20261210_04_products_registry` (applied automatically on startup):
- **`Products`:** unique key, status, settings and modules as JSON, launch date.
- **`ProductDomains`:** unique host, primary and redirect flags, check, TLS and connection status; deleted with their
  product.

### API changes

New under `/api/v1/products`:
- **Products:** `GET /`, `GET catalog`, `POST /`, `GET {key}`, `GET {key}/activity`, `PATCH {key}`,
  `POST {key}/status`, `DELETE {key}?confirm=`.
- **Domains:** `POST {key}/domains`, `PATCH {key}/domains/{id}`, `DELETE {key}/domains/{id}`,
  `POST {key}/domains/{id}/check`.
- **Resolution:** `GET resolve?host=` (anonymous).

Approval operations: `products.status` and `products.delete`. The TypeScript SDK has all of these as
`client.products.*`.

### Configuration

| Setting | Production default | Development |
|---|---|---|
| `Products:PlatformDomains` | diraco.com, diraco.ae | same |
| `Products:ReservedHosts` | api., auth., api.auth., admin., media. hosts | same |
| `Products:PortalTarget` | portal.diraco.com (the DNS target shown in the admin) | localhost:3002 |
| `Products:CheckScheme` / `CheckPort` | https / none | http / 3002 |
| `Products:AllowLocalHosts` | off (the API refuses to start with it on, or with http checks) | on |

### Tests

| Suite | Result (10 Dec 2026) |
|---|---|
| Unit tests (adds 61: host rules, IDN, status transitions, check results, TLS status, private address blocking, settings validation) | 213 passed |
| Integration tests, in-memory database (adds 6: create and validation, resolve, status flow and domain rules, delete, domain checks and background check, approval-gated publish, module switch) | 108 passed |
| Integration tests on PostgreSQL 16 | 108 passed |
| Portal unit tests (host normalising, cache, unknown hosts, registry failures, combined lookups, safe links, text) | 36 passed |
| Admin unit tests | 6 passed |
| Browser run, desktop and iPhone size | See below |

**Browser run:**
- **In the admin:**
  - Created "DIRACO Insurance" with `insure.localhost`; "Check now" showed it connected.
  - Added `www.insure.localhost`, which redirects.
  - Turned on the pages module with the DIRACO website and put the product live.
- **In the portal:**
  - Served the product at `insure.localhost:3002`, desktop and phone, menu included.
  - The www domain answered 308 to the primary.
  - A host with no live product answered 404.
  - Maintenance answered 503 with the standard message, and ending maintenance restored the site.
  - A missing page answered 404.
- No sideways scrolling in the portal or the product pages of the admin on a phone.

### Known limits

- **Changes reach the portal within 30 seconds**, because of the portal's cache. Taking a product offline is therefore
  not instant.
- **Themes and templates:** every product uses the house style until phase 5.
- **Sign-in:** the portal has none yet; phase 3 adds it through auth.diraco.com.
- **Content module:** the only module so far. Insurance and car finance modules come in phase 7.
- **Hosting:** the portal isn't hosted anywhere. Production needs a Node host and TLS for every product domain, with
  `HOST_HEADER` and `PROTOCOL_HEADER` set behind the proxy.

### Next

Phases 3–4:
- **Identity:** link the platform's users to central identities at auth.diraco.com, sign in to products with
  authorization code and PKCE, product sessions with refresh rotation, and central logout.
- **Memberships:** per-product membership and permissions.
- **From the platform roadmap:** user suspension, sessions and devices, sign-in history and data export.
