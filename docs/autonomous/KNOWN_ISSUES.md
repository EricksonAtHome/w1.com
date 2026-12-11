# Known issues

Open problems found and not fixed yet, with why. Fixed items move to the progress log.

| # | Issue | Impact | Why not fixed yet |
|---|---|---|---|
| 1 | `DIRACO-api` repository is an old copy of the API without the later security fixes | Anyone deploying it gets the old code | Owner decision: archive or keep in sync |
| 2 | `apps/diraco` duplicates corporate pages that now live in `apps/web` | Two places to edit | Owner to confirm nothing there is still used |
| 3 | Admin `vue-tsc` reports 12 older type errors in 4 files not touched recently | Type safety in those files | To be fixed in the QA sweep |
| 4 | Product sites use the system font; the main site uses Inter. No live search suggestions on product sites | Small visual difference | Asked the owner; no answer yet |
| 5 | Portal page width 1120 px vs main site 1112 px: desktop header 4 px left of the main site | Cosmetic | Low priority |
| 6 | Auth repo PRs #1–#3 are superseded by PR #4 | Confusing PR list | Closing PRs needs the owner |
| 7 | New logo is on kit branch PR #1, not on the kit's `main` | Kit `main` still shows the old logo | Owner merges the kit PR |
| 8 | No hosting, no backups, no monitoring stack | Nothing can be production ready | Owner: hosting choice |
| 9 | A Netlify token was pasted in chat earlier | Can be misused | Owner must revoke it |
| 10 | Demo seed password and demo client secret are in the repositories | Fine for local use only | Production refuses demo data; keep it that way |
| 11 | A Firebase web API key from an unrelated project was committed (91394ce4) and deleted later (824577d7); it stays in git history | Firebase web keys are meant to be public, but an unrestricted key can be abused | Owner: restrict the key to its domains in Google Cloud, or rotate it. Rewriting history needs the owner |
| 12 | The server has no GitHub token set (`GitHub__Token`) | Repository inspection uses GitHub's anonymous limit of 60 requests an hour | Owner: create a read-only token and set it as a server secret when hosting is chosen |
| 13 | In this cloud work environment GitHub only answers for the ArabicDiraco repositories | Inspecting other projects fails here with GitHub's refusal message | Environment limit, not a code fault; works on a normal server |
| 14 | The website's audio player doesn't report plays to `POST /api/v1/media/{id}/play`, so episode play counts only grow through `GET /api/v1/episodes/{id}` calls from other clients | Play counts on the website stay as seeded | Needs a decision on what counts as a play (e.g. 30 seconds listened); planned with the analytics work |
| 15 | Images from images.unsplash.com don't load in the cloud work environment | Demo pages show empty image boxes here | Environment limit (host blocked); works on a normal server |
| 16 | Developer webhook subscriptions accept any event name; older tests and docs use `article.published` while the registry publishes `content.article.published` | A subscriber can wait for a name that never comes | Changing what subscriptions accept changes the public webhook API; planned with the developer portal work |
| 17 | Internal events (users, products, ledger, approvals, technology) have no consumers yet | They are kept as history only | Consumers come with the modules that need them (notifications, G7 service management, G9 treasury) |
| 18 | Events can be deleted (needed for retention); there is no retention job yet | The table grows without limit | Retention periods are a data-governance decision (G6) |
| 19 | `LedgerService` snapshots format dates with the server's culture (older code, not the new events) | Under an Arabic culture the snapshot text could use another calendar | Small change in finance code; to be done with the next ledger work and its tests |
| 20 | Corporate structure part 2 (G3b) is not built: intercompany agreements and transactions, consolidated reporting, corporate documents, switching the admin between the holding and one subsidiary | Those parts of DIRACO 3.0 §2 are still open | Next corporate cycle; consolidation also needs the ledger per entity |
| 21 | A monthly calendar item on the 31st moves to the 30th or 28th and stays there (31 Jan → 28 Feb → 28 Mar) | A month-end meeting can drift a few days earlier | Store the original day of the month; small change with its test |
| 22 | The governance calendar reads each product's regulatory register with one query per product | Slower with many products | Fine for tens of products; one grouped query when it matters |
| 23 | In a resolution's detail window, the approval link opens the general approvals list, not the request itself | One more click to find the request | The approvals page has no link to a single request yet |
| 25 | Brokerage prices are simulated (a seeded random walk every 30 seconds in Development, off elsewhere) and every account trades in USD only | Nothing on the investor pages is a real market price | Real or delayed market data needs a data provider and licence (owner); other currencies come in B3 |
| 26 | Brokerage has no dividends, corporate actions or statements yet | Positions don't change on splits or dividends | Planned in B2 |
| 27 | The website signs people in through auth.diraco.com but gets no API token for them (`locals.accessToken` is always empty) | The website can show the practice market but not a person's practice account, portfolio or order ticket | Owner decision on linking the two sign-ins (E3); options are in PR #3 |
| 28 | Brokerage reconciliation runs only when staff press the button; there is no nightly job | A difference stays unseen until someone runs it | Add a scheduled run with the job runner work (G7) |
| 29 | Pausing trading refuses new orders but working orders can still fill at the simulated broker | By design (a real broker keeps working orders too); staff halt an instrument to stop its fills | The admin texts say so; no change planned |
| 30 | Admin brokerage settings: the browser's own number check stops a value like 0 open orders before the API's message can show | The person sees the browser's message, not ours | Cosmetic |
