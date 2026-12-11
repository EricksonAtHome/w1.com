# DIRACO corporate website (`apps/diraco`)

Public website of DIRACO, an **international investment company and holding group**: it invests its own capital in businesses, owns subsidiaries, builds corporate groups and develops long-term investment opportunities. DIRACO is not an insurance company, and the site makes no claim to manage third-party funds, give investment advice or offer regulated financial services. It is built on the existing Arabic Diraco platform:

```
Arabic Diraco .NET API (content)  ->  SvelteKit (structure)  ->  app.css (presentation)
        ^
Nuxt admin (apps/admin) — editors manage the content under Websites > DIRACO Website
```

Every page, text, link and setting on this site comes from the ArabicDiraco CMS. Nothing editorial is hardcoded.

## Content model (Arabic Diraco API, `api/v1/sites/{key}`)

| What | Where in the admin | Public route |
|---|---|---|
| Global settings: name, logo, contact details, navigation, footer, legal notice, default SEO | Websites > DIRACO Website > Global settings | every page |
| Pages built from blocks (homepage header, text, text with image, cards, collection list, notice, call to action, enquiry types, company contact details) | Pages | `/` (slug `home`), `/{slug}`: `/about`, `/investments`, `/group`, `/strategy`, `/contact`, `/corporate/...` |
| Business activities (Corporate Holdings, Strategic Investments, Private Investments, Business Acquisitions, Corporate Development, Asset & Investment Management) | Collections > Business activities | `/activities/{slug}` |
| Investment portfolio, subsidiaries, leadership profiles, strategic partners, global presence | Collections | shown through collection blocks on pages |
| News & announcements | Collections > News & announcements | `/news/{slug}` |

Also: `/sitemap.xml` and `/robots.txt` are generated from the published content.

The API creates the starting content the first time it runs against a database without it (`DiracoSiteSeeder`). It describes DIRACO and its six business activities only: **no portfolio companies, subsidiaries, people, licences, locations, contact details, financial figures or performance claims are invented**. Editors add those in the CMS.

Sites created with the earlier starting content (which wrongly presented an insurance business) are corrected at startup by `DiracoSiteUpgrade`: untouched starting pages are replaced, the Insurance page and business are unpublished (not deleted), Our Group and Corporate Strategy are added, and any insurance wording that editors wrote is logged as a warning so it can be fixed in the CMS. Old addresses redirect permanently (`src/lib/redirects.ts`): `/insurance` → `/investments`, `/businesses` and `/corporate/group-structure` → `/group`, `/businesses/{slug}` → `/activities/{slug}`.

On existing PostgreSQL databases the three new tables (`Sites`, `SitePages`, `SiteEntries`) are added at startup by `SiteContentBootstrap` (`CREATE TABLE IF NOT EXISTS`); nothing else is changed.

## Run locally

```bash
pnpm install
pnpm -C packages/arabicdiraco-sdk-typescript run build
cp apps/diraco/.env.example apps/diraco/.env   # point PUBLIC_ARABICDIRACO_API_URL at the API
pnpm -C apps/diraco dev                        # http://localhost:3002
```

Or with Docker: `docker compose up diraco`.

## Style

Arabic Diraco house style with an institutional, investment-company finish: white navbar, a deep navy homepage header with the headline, supporting text, two calls to action and line artwork of the DIRACO globe (no photography), grey title bands on inner pages, white sections separated by 1px lines, navy footer. Gold (`--ad-gold`) is used sparingly as an accent. Plus Jakarta Sans for headings and buttons, Inter for body text, IBM Plex Sans Arabic in Arabic. The home page carries schema.org `Organization` structured data built from the site settings. On phones, card rows become one swipeable row and the navigation scrolls sideways under the logo.

Screenshots: `docs/screenshots/diraco/`.
