# DIRACO Enterprise Infrastructure 2.0: progress

Status of the enterprise roadmap in [`gap-analysis.md`](gap-analysis.md) §10, built on the design in
[`architecture.md`](architecture.md). Updated after every phase. A feature is listed as done only once it is built
and tested.

## Done

### E0: security fixes in existing code (10 Dec 2026)

| Fix | Test |
|---|---|
| Payments: the server decides the provider. Without a connected provider, or with the simulated one in production, every payment and creator subscription is refused | `PaymentSafetyTests`, `Step6UnitTests` |
| `GET /payments/{id}` only for the payer, the creator paid, or an administrator; others get 404 | `PaymentSafetyTests` |
| Payment webhooks need an HMAC-SHA256 signature with the configured secret, compared in constant time | `Step6IntegrationTests` |
| The unused MFA check always refuses instead of accepting any six digits | `Step8UnitTests` |
| Password-reset and verification tokens are only logged in development and tests | code review |

### E1: legal entities, regulatory register and launch gate (10 Dec 2026)

- **Legal entities:** create and edit companies of the group (country, functional currency, fiscal year start, time
  zone, registration and tax numbers, status). The key never changes; the currency locks once the ledger has posted
  entries; an entity that operates a live product can't be deactivated.
- **Products:** each product names its operating entity ("Operated by" on the product's Settings tab).
- **Regulatory register:** requirements per product and jurisdiction, with categories, regulator, reference,
  evidence and validity. A second person decides; a decided item that changes goes back to review; reopening needs a
  reason; removing or making optional a launch requirement needs a second person.
- **Launch gate:** a product can't go live (or come back from maintenance) without an active primary domain, an active
  operating entity, every launch requirement approved and not expired, and an approved legal review when a module
  marked "regulated" is enabled. The admin shows this as a checklist on the product page.
- **Admin:** Legal entities, Regulatory register (overview per product with blocking, in-review, rejected, expired and
  expiring counts, and a page per product with decide, reopen, edit and remove), and the product checklist.

### E2: financial core (10 Dec 2026)

- **Currencies:** ISO code, name and minor units; eight seeded (AED, BHD, EUR, GBP, JPY, KWD, SAR, USD).
- **Chart of accounts per entity:** unique codes, five types, optional fixed currency, starter chart of 19 accounts.
- **Periods per month:** open, closed, locked; opened automatically on first posting; closing refused while drafts
  exist.
- **Journal entries:** drafts with lines in minor units; debit or credit per line; foreign-currency lines keep the
  original amount, rate, rate source and date, and the server computes the functional amount. Posting checks balance,
  period and accounts, and numbers entries per entity without gaps. Corrections are reversing entries.
- **Reports:** trial balance per date range and account statement with running balance, computed on the server.
- **Approvals:** roles can be set so that posting or reversing needs approval; the approved action runs as the
  requester and is linked in the audit trail.
- **Database guard (PostgreSQL):** triggers refuse changing or deleting posted entries and their lines, and
  `TRUNCATE`.
- **Admin:** General ledger (entities and currencies), and per entity: journal with search and filter, entry editor,
  entry detail with post, reverse and ask-for-approval, accounts with statements, periods, and trial balance.

## Database changes

| Migration | Tables | Notes |
|---|---|---|
| `05_legal_entities_and_register` | `LegalEntities`, `RegulatoryRequirements`, column `Products.LegalEntityId` | Idempotent; existing products start without an entity, so a live product stays live but can't come back from maintenance until one is chosen |
| `06_general_ledger` | `LedgerCurrencies`, `LedgerAccounts`, `LedgerPeriods`, `LedgerJournalEntries`, `LedgerJournalLines` | Amounts in `bigint` minor units, rates in `numeric(28,10)`; guard triggers on PostgreSQL |

No existing table or column was removed or changed.

## API changes

All under `/api/v1`, checked by the platform permission engine, every change audited. Create endpoints return 201.

- `legal-entities`: `GET`, `GET {key}`, `POST`, `PATCH {key}`
- `regulatory`: `GET catalog`, `GET`, `GET {product}`, `POST {product}`, `PATCH {product}/{id}`,
  `POST {product}/{id}/decision`, `POST {product}/{id}/reopen`, `DELETE {product}/{id}`
- `ledger`: `GET|POST currencies`, `PATCH currencies/{code}`, `GET entities`, `GET {entity}`,
  `GET|POST {entity}/accounts`, `POST {entity}/accounts/starter`, `PATCH {entity}/accounts/{id}`,
  `GET {entity}/accounts/{id}/statement`, `GET|POST {entity}/periods`, `POST {entity}/periods/{id}/status`,
  `GET|POST {entity}/entries`, `GET|PUT|DELETE {entity}/entries/{id}`, `POST {entity}/entries/{id}/post`,
  `POST {entity}/entries/{id}/reverse`, `GET {entity}/trial-balance`
- `products/{key}`: `PATCH` accepts `legalEntityKey`; responses include `legalEntity` and `readiness`.
- Approval operations `ledger.post` and `ledger.reverse`.
- TypeScript SDK: `client.legalEntities`, `client.regulatory`, `client.ledger`.

## Tests

| Run | Result |
|---|---|
| .NET unit tests | 308 passed (87 new: money parsing, conversion and rounding, line limit, codes, launch rules) |
| .NET integration tests, in-memory database | 115 passed (7 new: entities, launch gate and second person, regulated modules, ledger flow with FX and reversal, periods, approvals, database guard) |
| .NET integration tests, PostgreSQL 16 | 115 passed, including the database-guard test |
| Admin unit tests | 6 passed |
| Portal tests | 36 passed |
| Admin type check (`vue-tsc`) | no new errors; the 12 older errors in four untouched files remain |
| Browser run on PostgreSQL, desktop and iPhone size | Created DIRACO Netherlands; product checklist showed the missing entity, chose one; added a launch requirement, the creator was refused, a second person approved it; starter chart; entry with three lines saved, posted as no. 1, reversed as no. 2; trial balance balanced; no sideways scrolling on any new page on a phone |
| Second browser run on PostgreSQL, desktop and iPhone size | Entry in USD with a typed rate (EUR per 1 USD), posted; a line in USD without a rate is refused. Account statement: running balance correct, foreign lines show the original amount and currency. A bookkeeper role that needs approval to post: the editor asked, a super admin approved in Approvals, the entry was posted. Periods: closing a month with a draft in it is refused; a month opened ahead was closed and locked; a draft dated in the locked month is refused. Editor without ledger or legal rights: another entity's ledger, the legal pages and a product they may not see all answer "not found" or "no permission", and no manage buttons show. No sideways scrolling on any ledger tab, legal page or product page on a phone |

### Fixed after the second browser run

- **Locking a month was impossible:** the "Lock…" button asked for a confirmation window that didn't exist. The
  window is there now and says a locked month can never be opened again.
- **Account statement:** a foreign line showed its original amount as a bare number ("1000.00"); it now reads
  "Original: 1,000.00 USD".
- **Entry detail:** the original-amount text (rate, source, date) was cut off; it now wraps. On a phone it shows under
  the account instead of in a fourth column.
- **Journal list:** shows "Loading entries…" while it loads.
- **Product DNS table on a phone:** a record type such as "ALIAS" broke over two lines; types no longer break, and host
  names and values only wrap after a dot. The time zone on the legal entity page wraps after "/" the same way.

## Known issues and limits

- **No business flows post yet:** only manual journal entries exist. Payments, billing and product engines will post
  through `PostFromSourceAsync` from E5 on.
- **No financial statements yet:** income statement and balance sheet, receivables and payables come with billing (E5).
- **Exchange rates are typed in:** there is no rate feed; the source and date are recorded with each line.
- **Regulated modules:** the launch rule for regulated modules is in place, but no regulated module exists yet. The
  car finance, insurance and investment engines (E7) will be the first.
- **Legal meaning:** the register records that counsel reviewed a product; it doesn't decide that DIRACO may offer it.
- **Database guard:** only on PostgreSQL, and a database superuser can disable triggers. The audit chain detects such
  changes but can't prevent them.
- **`DIRACO-api`:** the separate copy of the API has none of these changes or the E0 fixes.

## Next

E3, identity link and product memberships, needs the owner's approval for a change in the ArabicDiraco.auth
repository. Without it, the next phases that don't depend on identity are E4 (integration hub and notifications,
needs a vault choice) and E10 (organization and employees).
