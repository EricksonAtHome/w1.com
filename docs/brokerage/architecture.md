# DIRACO Brokerage: architecture (B0, 11 Dec 2026)

The owner's briefs ask for a neobank and a brokerage. This document covers the brokerage foundation: the part that can
be built and tested now without licences, partners or real money. Everything here runs in **simulation**: simulated
cash, simulated orders, simulated executions, clearly labelled. Real trading is impossible in code (there is no live
adapter) and in the database (accounts can only be simulation accounts) until the owner approves partners and the
regulatory register shows the licences (see "Approval gates").

## Starting point (what exists)

| Exists | Where | Used by the brokerage for |
|---|---|---|
| Identity, sessions, roles | `Application/Auth`, `CmsAccessService` | Customers own their account; staff use permissions |
| Permission engine, approvals with impact classes, tamper-evident audit | `Application/Cms` | Staff actions, settings changes, corrections (maker-checker) |
| Event registry on the outbox | `Application/Events` | `brokerage.*` events in the same transaction as each change |
| Legal entities and regulatory register with launch gate | `Application/Legal`, `Application/Products` | The future live brokerage product must pass the gate |
| Company general ledger (double entry, minor units, frozen when posted) | `Application/Ledger` | The company's own books; **not** used for client assets (see below) |
| Website market pages: US stocks from Massive (end of day, server key), crypto, watchlist in the site's Turso database | `apps/web/src/lib/server/markets` | Instrument names; the brokerage keeps its own instrument list in the API |

## Modules

```
Customer (website /invest)        Staff (admin /brokerage)
        │                                   │
        ▼                                   ▼
  /api/v1/brokerage/me/*          /api/v1/brokerage/admin/*      ← one API, permission engine on every call
        │                                   │
        ├── Accounts ── Client ledger (cash + securities, double entry, append-only)
        ├── Order management (OMS): validation, risk checks, reservation, state machine, order events
        ├── Execution: IBrokerAdapter ── SimulatedBrokerAdapter (the only one today)
        ├── Market data: IMarketDataSource ── SimulatedMarketData (deterministic daily bars + ticks)
        ├── Reconciliation: client ledger vs the adapter's own record
        └── Settings and risk limits (kill switch, order and deposit limits, fees)
```

## Client ledger

Client money and client securities are kept apart from the company's books, as a brokerage must. The client ledger is
a separate double-entry ledger:

- **Entries** (`BrokerageLedgerEntries`) and **lines** (`BrokerageLedgerLines`) are insert-only. PostgreSQL triggers
  refuse updates, deletes and truncation; a deferred constraint trigger checks at commit that every entry balances.
- A line belongs to a **holder** (a customer account, or a house account such as `sim-funding`, `sim-street` or
  `fees`) and a **book**: `cash` (an amount in minor units of a currency) or `securities` (a quantity of an
  instrument, with its cost in minor units). Per entry, cash lines add up to zero per currency and securities lines to
  zero per instrument.
- **Balances and positions are sums of lines.** Nothing stores a balance that could drift. Average cost: a buy adds its
  cost; a sell removes cost at the position's average cost; realised gain is proceeds minus removed cost.
- Every entry has an **idempotency key** (unique): a deposit retried with the same key posts once; an execution posts
  once per execution id.
- Corrections are new entries (reversals), never edits.

Money: cash in integer minor units (`long`); prices and quantities in `decimal` (prices to 8 places, quantities to 8
places, fractional shares where the instrument allows). Trade value = quantity × price, rounded to minor units half away
from zero; fees likewise.

## Orders

- Types: market, limit, stop (becomes a market order when triggered), stop-limit. Sides: buy, sell (no short selling,
  no margin). Time in force: day (expires at the end of the simulated trading day) or good-till-cancelled.
- **State machine** (deterministic; every change is an order event row, append-only):
  `new → accepted → partially_filled → filled`; `new → rejected`; `accepted|partially_filled → cancelled | expired`;
  `accepted → triggered` (stop) `→ partially_filled → filled`. Modifying an open order changes quantity or prices in
  place while it is unfilled and is recorded as an event; nothing else moves an order backwards.
- **Idempotency:** every order carries a client order id, unique per account; placing the same id twice returns the
  first order.
- **Checks before acceptance:** trading switched on, instrument active and tradable, quantity steps, price ticks, order
  value limit, open-order limit; buys need buying power (cash minus cash reserved by open buys), sells need the
  position minus shares reserved by open sells.
- **Concurrency:** an order has a version used as a concurrency token; fills and cancels can't both win.

## Execution and market data

- `IBrokerAdapter` has the operations a real broker offers: submit, cancel, replace, status, executions, positions and
  cash. `SimulatedBrokerAdapter` fills market orders at the current simulated price, limit and stop orders when the
  price crosses, and keeps its **own** record of fills so reconciliation compares two independent books.
- Per instrument the simulated adapter can be set to fill, fill half (partial) or reject, for failure testing.
- `SimulatedMarketData` produces a year of daily bars per instrument from a seed (same symbol, same history) and price
  ticks; staff can set a price to test limit and stop orders. Every price and fill records its source (`simulated`).
- A real adapter (a licensed broker's official API, never scraping) and a real data source (Massive) plug in behind the
  same interfaces later.

## Reconciliation

A run compares, per account, cash per currency and quantity per instrument in the client ledger with the adapter's
record. Differences become **breaks** (open → resolved with a note). A break is never fixed by editing: a correcting
entry goes through an approval request decided by someone else.

## Permissions

| Who | What |
|---|---|
| A signed-in customer | Their own simulation account only (opened on request): simulated cash in and out, orders, positions, activity. Account ids are never taken from the request |
| `brokerage-accounts` read / update | Staff see accounts; update restricts or closes one |
| `brokerage-orders` read / manage | Staff see orders and executions; manage cancels an order for a customer |
| `brokerage-instruments` read / create / update | Instrument list, halts, simulated behaviour and prices |
| `brokerage-settings` read / update | Kill switch, limits, fees |
| `brokerage-reconciliation` read / manage | Runs and breaks |

## Approval gates (owner)

Real-money trading, a live broker adapter, real market data with a paid plan, deposits from real payment methods,
custody and clearing partners, and any public "live brokerage" claim need the owner's approval, signed partner
agreements and the licences in the regulatory register. The database only allows `simulation` accounts; enabling
`live` takes a new reviewed migration.

## Phases

- **B1a** (done, 11 Dec 2026): backend above, with unit and integration tests (in memory and PostgreSQL). See
  "Tested" below.
- **B1b** (done, 11 Dec 2026): SDK `client.brokerage`; admin pages; the practice market on the website (`/invest`,
  `/invest/{symbol}`), white per `DESIGN.md`. See "Screens (B1b)" below.
- **B1c**: the person's own practice account, portfolio, order ticket and orders on the website. Blocked: the website
  has no API token for a signed-in person yet (Known issue 27).
- **B2**: Massive end-of-day prices as a second data source; dividends and corporate actions (simulated); statements.
- **B3**: multi-currency cash with FX quotes (AED, EUR, GBP); business accounts with several users and approvals.
- Later, gated: licensed partner adapters (execution, custody, payments via Hyperswitch, KYC), live mode.

## Tested (B1a)

- Unit tests (`tests/ArabicDiraco.UnitTests/BrokerageMathTests.cs`, 21): minor units and rounding, fees with the
  minimum once per order, reservations, average cost, ticks and decimals, the order status table, trigger and trade
  prices for every order type, the partial-fill rule, and the ledger balance rule per book, currency and instrument.
- Integration tests (`tests/ArabicDiraco.IntegrationTests/BrokerageIntegrationTests.cs`, 10), in memory and on
  PostgreSQL 16: public simulated market data; practice cash (request keys, cap, no overdraft, running balance);
  market orders with exact cash, cost and fees; limit, stop and stop-limit orders waiting, holding cash or shares,
  changed, triggered and filled; every risk refusal and the kill switch; partial fills and rejections by the simulated
  broker; day orders expiring; a reconciliation break corrected only after a second person approves (self-approval
  refused, nothing moves before); customers seeing only their own orders, staff needing brokerage permissions, audit
  entries; and on PostgreSQL the guards: no update, delete or truncate of the ledger, executions and order history, an
  unbalanced or overdrawing entry refused at commit, no `live` account or entry.
- Every test also checks the whole client ledger afterwards: each entry balances, no account is below zero.

## Screens (B1b)

Admin (`apps/admin/app/pages/brokerage`, shared styles in `assets/css/brokerage.css`). Each page asks
`GET /brokerage/admin/access` which actions the signed-in person may take and hides the rest; the API checks again.

- Overview: simulation banner, counts, trading switch (pausing refuses new orders; working orders can still fill or
  be cancelled; halt an instrument to stop its fills), recent orders.
- Accounts: search, status (active, sell only, closed) with a reason, balances and positions from the ledger.
- Orders: filters by status, symbol and account; a window with the details, every status step and the fills; staff
  cancel with a reason.
- Instruments: add, edit, set a price, halt, move all prices one step.
- Reconciliation: run, open differences, "Request correction" (sends approval operation `brokerage.correction`; a
  second person approves), resolve with a note, earlier runs.
- Settings: limits and fees with worked fee examples using the backend's rule; saved with a version check.

Website (`apps/web/src/routes/invest`): the practice market only, no account features yet.

- `/invest`: moving ticker, rising and falling today, search and sector filter, the full list; refreshes every 20
  seconds while the tab is visible.
- `/invest/{symbol}`: price and today's change, candlestick or line chart with volume (1M, 3M, 6M, 1Y; keyboard and
  pointer readout), key figures, about. Lower-case symbols redirect; unknown symbols are a 404.
- Every page says the prices are simulated and not real market prices; nothing offers real trading.

## Tested (B1b)

- Admin, in a real browser against a local API and PostgreSQL with synthetic investors: every page on desktop and
  phone (no sideways scrolling); account status change and back; staff cancel; filters; add instrument and the
  duplicate message; a price drop that filled a stop order; halt; reconciliation with a planted broker refund: the
  correction request, a second person's approval, the ledger correction and a clean next run; pausing trading refused
  an investor's order with `TRADING_PAUSED`; settings saved.
- Website: `/invest` and `/invest/AAPL` on desktop, tablet and phone (no sideways scrolling), redirect and 404,
  search, sector filter, chart ranges and readout, line view.
- Checks: admin `vue-tsc` shows only the 12 older errors (Known issue 3); website `svelte-check` 0 errors; unit
  439/439; integration 153/153 in memory and on PostgreSQL 16.
