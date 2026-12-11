# Brokerage and banking: open-source audit (B0, 11 Dec 2026)

The owner's neobank and brokerage briefs (11 Dec 2026) named fifteen projects. Each was checked on its GitHub page and
releases page on 11 Dec 2026 (licence from the repository sidebar and README; LICENSE files at specific tags were not
read). The licence policy (`src/ArabicDiraco.Application/Technology/licence-policy.json`) decides what a licence allows:
permissive licences may be integrated; AGPL, SSPL, BUSL and source-available licences need the owner's approval and
separation.

| Project | Licence | Language | Latest release seen | Decision | Why |
|---|---|---|---|---|---|
| apache/fineract | Apache-2.0 | Java | 1.16.1 | **Reference now; candidate later** for deposits and lending | A core banking system (clients, savings, loans, its own accounting and database). DIRACO already has a double-entry ledger, permissions and approvals in one database; running Fineract now would add a second core, a second database and a Java stack for features that are not needed for brokerage. Reconsider when a licensed banking partner model is chosen and deposit or loan products are built |
| apache/fineract-consumer-facing | Apache-2.0 | Java + Angular | none (started May 2026) | Reference | Young project; only useful together with Fineract |
| openMF/web-app | MPL-2.0 | TypeScript (Angular) | v1.0.0-fineract1.14 | Not used | Admin UI for Fineract; DIRACO's admin is Nuxt and must stay one admin |
| openMF/mifos-mobile | MPL-2.0 | Kotlin | pre-releases only | Not used | Android client for Fineract |
| juspay/hyperswitch | Apache-2.0 | Rust | v1.131.0 | **Candidate for payments (E4)** | Payment orchestration across providers, as its own service. Useful once payment providers are chosen; nothing to orchestrate before that |
| keycloak/keycloak | Apache-2.0 | Java | 26.8.2 | Not used | DIRACO keeps its own identity service (owner rule: don't replace authentication) |
| Kong/kong | Apache-2.0 | Lua | 3.9.5 | Not now | The API already has authentication, rate limits and versioned routes; a gateway is useful when several services exist |
| temporalio/temporal | MIT | Go | v1.32.3 | Candidate later | Durable workflows for long settlement and onboarding flows; the outbox worker and approvals cover today's needs |
| grafana/grafana | AGPL-3.0 | Go + TypeScript | v13.4.0 | Candidate with owner approval (G14) | Can run unmodified as a separate monitoring service; AGPL needs approval under the policy |
| ghostfolio/ghostfolio | AGPL-3.0 | TypeScript | 3.104.0 | Reference only | Good portfolio screens and performance maths to learn from; AGPL code is not copied |
| Pendia/OpenAlgo | AGPL-3.0 | Python | none (fork of marketcalls/openalgo) | Reference only | Broker plug-in model for Indian brokers; AGPL; a fork rather than the original |
| G-OTW/OpenTraderWorld | FSL-1.1-MIT (source-available, MIT after two years) | Rust + SvelteKit | v0.2.1 | Not used | Functional Source License forbids competing use until the MIT grant applies; also very young |
| Librefolio/LibreFolio | AGPL-3.0 | Python + JS | 1.3.0 | Reference only | Portfolio tracker; AGPL |
| LuxAlgo/broker-sdk | MIT | TypeScript | none (npm `@luxalgo/broker-sdk`) | Reference for the adapter shape | Normalised accounts, positions and trades across brokers. DIRACO's adapters run inside the .NET API, so its model is followed, not its code |
| OpenBB-finance/OpenBB | Apache-2.0 since V5 (was AGPL-3.0) | Python | openbb-v5.0.0 | **Blocked: ownership** | The address now shows the repository under another owner (`openbq-org`). Ownership must be confirmed before any use (supply-chain risk) |

## What was decided

- **Build the brokerage inside the existing API** (.NET, PostgreSQL, the existing permission engine, approvals, audit
  chain, event registry and admin), as module `brokerage`. No second backend or database.
- **No third-party code is copied.** Projects above are references for behaviour and data shape only.
- **Market data:** the website already reads Massive (formerly Polygon.io) with a server-side key. The brokerage uses
  a deterministic simulated price source first, so tests and demos never depend on a paid feed; a Massive adapter for
  real end-of-day prices can be added behind the same interface.
- **Payments, KYC, custody, clearing and execution** come from licensed partners later, each behind an adapter. Until
  the owner approves a partner and the regulatory register shows the licences, only the simulated adapter exists.
