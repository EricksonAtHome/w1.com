# Open-source research and technology selection

Status: 10 December 2026. Facts below (licence, latest release, published security advisories) were read from each
project's GitHub pages on that date: repository page, `LICENSE`, releases and published advisories. Star counts are
rounded. Where a page did not show something (for example the total number of advisories), the table says so instead
of guessing. Nothing here was installed or copied into this repository.

**Decision key**

| Decision | Meaning |
|---|---|
| **Build** | We implement the capability ourselves inside the existing API and admin. The project is used only as a reference for concepts; no code is copied. |
| **Adopt (library)** | Add the project as a dependency, in-process, behind our own interface. |
| **Connect (optional)** | May run as a separate, unmodified service that the platform talks to through an API or webhooks. Not embedded, not required. |
| **Reject** | Not suitable now (licence, security record, maintenance or fit). |

## 1. Selection matrix

### CMS and content infrastructure

| Project | Licence | Latest release | Security advisories (most recent) | Decision | Why |
|---|---|---|---|---|---|
| Payload CMS | MIT | v3.95.0, 8 Dec 2026 | 7 pages; 4 Dec 2026: missing authorization in scheduled publishing (Moderate), request-metadata disclosure (Moderate), cloud-storage file overwrite (High) | **Build** (reference) | You asked not to run Payload. Its collection/field/access/hook/version model is the reference for our data engine (already built in P0). Its scheduled-publishing advisory is a checklist item: our scheduler checks publish permission when a time is set. |
| Directus | Monospace Sustainable Core Licence (MSCL-1.0, source-available; "Competing Use" not allowed; becomes GPL-3.0 after 4 years) | v12.7.0, 18 Nov | 10 pages; 9 Dec 2026: three DoS issues in filter variables and regex validation (High/Moderate) | **Build** (reference, no code) | Not an OSI licence and has a competing-use clause, so no code may be taken. Its data-studio ideas (schema from the admin, relation explorer) are concepts only. Its regex-DoS advisories confirm our choice to run admin-written regex patterns with a 100 ms timeout. |
| Strapi | MIT for community code; `ee/` folders under a separate enterprise licence | v5.66.0, 9 Dec 2026 | 3 pages; 13 May 2026: relational-filter data leak (Critical), SQL injection in Content Type Builder (Critical), upload MIME bypass (Moderate) | **Build** (reference) | Content-type builder concept. Its Critical advisories show the two biggest risks of admin-designed schemas: filters that reach related data the user may not read, and SQL built from schema names. Our engine never builds SQL from user text (JSONB paths are parameterised) and applies read permissions to related records. |
| TinaCMS | Apache-2.0 | 3.15.2, 9 Nov 2026 | 3 pages; Nov 2026: MDX code injection (Moderate), upload issues (Moderate) | **Build** (reference) | Click-to-edit visual editing is the reference for the page studio. It is React/Next-specific; our sites are SvelteKit and the admin is Vue. |
| Keystatic | MIT | no releases published | none published | **Reject** | Stores content in Git files; our content lives in PostgreSQL. |

### Workflow automation

| Project | Licence | Latest release | Security advisories (most recent) | Decision | Why |
|---|---|---|---|---|---|
| n8n | Sustainable Use Licence (internal or non-commercial use only); `.ee.` files under an enterprise licence | 3.5.6, 10 Dec 2026 | about 26 pages; 10 Dec 2026: stored XSS via credential expressions (High), two assistant browser-tool script issues (Moderate) | **Connect (optional)**, no embedding | The licence forbids embedding it in a product we offer to others. A separately self-hosted n8n may call our webhooks/API for internal use. Its node/trigger/credential model is the reference for our engine. |
| Activepieces | MIT core; `packages/ee` under a commercial licence | 0.94.0-hotfix.1, 1 Dec | 9; Aug 2026: queue dashboard exposed without authentication (Critical); Jul 2026: SSRF, reflected XSS (Moderate) | **Connect (optional)** | Same role as n8n with a friendlier core licence. Lessons: never expose job dashboards without auth; block SSRF in HTTP actions. |
| Windmill | AGPL-3.0, plus commercial restrictions on wrapping or re-exposing it | v1.905.0, 9 Dec 2026 | 5; Sep 2026: sandbox escape to cross-workspace RCE (High) | **Reject** | Licence terms restrict exactly our use (exposing it as a product feature). Its core feature, running user scripts, is something your rules forbid. |
| Temporal (server) | MIT | v1.32.3, 7 Dec 2026 | none published | **Build now, adopt later if needed** | Best-in-class durable execution, but it is a separate cluster with its own database. We build a PostgreSQL-backed engine with the same ideas (durable steps, retries, timers, history) behind an interface, so Temporal can replace the runner if volume ever requires it. |
| Temporal .NET SDK | MIT | 1.23.0, 8 Dec | none published | (as above) | Would be the adapter if we move to Temporal. |
| Elsa Workflows 3 (.NET) | MIT | 3.11.0, 7 Dec 2026 | 1; 14 Nov 2026: HTTP endpoint authorization not enforced when a workflow resumes (High) | **Reject for now** | Embeddable .NET engine, but it brings its own persistence, designer (Blazor) and authorization model, which would break the rule that every action uses one authorization engine. Its advisory is exactly that failure mode. |
| Quartz.NET | Apache-2.0 | v4.9.2, 2 Dec | none published | **Reject for now** | A full scheduler with its own tables; we only need cron timing, which the engine's own scheduler covers. |

### AI agents and frameworks

| Project | Licence | Latest release | Security advisories (most recent) | Decision | Why |
|---|---|---|---|---|---|
| LangGraph | MIT | 1.3.1, 10 Dec 2026 | 13; Oct 2026: namespace label escape in stores, token printed in CLI output, SDK redirect (all Moderate) | **Build** (reference) | Python. Its graph-of-steps with checkpoints and human interrupts is the model for our orchestrator, built in .NET so every tool call passes our permission engine. |
| Dify | "Dify Open Source Licence" (modified Apache-2.0: no multi-tenant use without permission; logo must stay) | 1.20.0, 18 Nov | 22; Nov 2026: rate-limit bypass via spoofed X-Forwarded-For (Moderate); Aug/Jul 2026: IDOR and cross-tenant file access (High) | **Reject** | Licence restrictions, and it is a competing platform with its own users and permissions. |
| Flowise | Apache-2.0 | 3.1.4, 29 Jul | about 130; Sep/Aug 2026: missing authorization, cross-tenant takeover (High) | **Reject** | Archived by its owner on 13 Aug 2026 (read-only), with a long advisory history. |
| OpenHands | MIT | v1.51.0, 8 Dec 2026 | 1; Mar 2026: command injection in git diff handler (High) | **Connect (optional), Phase 6** | Candidate runner for the AI developer: runs in an isolated sandbox, outside production, and produces a pull request. The platform stores the proposal and shows the diff; GitHub review, CI and your approval stay in charge of merging and deploying. |
| Semantic Kernel | MIT | dotnet-1.83.0, 4 Dec 2026 | 2; Feb 2026: RCE in in-memory vector store filters (Critical), arbitrary file write via agent function calling in .NET (Critical) | **Reject** | The project says it has become Microsoft Agent Framework. Its two Critical advisories are both "agent tools doing more than intended", which our own tool registry is designed to prevent. |
| Microsoft.Extensions.AI | MIT (dotnet/extensions) | 11.1.0 stable, 9 Dec 2026 | none published | **Adopt (library), Phase 4** | Small, stable provider abstraction (`IChatClient`, embeddings, tool calling) from the .NET team. It becomes the model gateway's interface; providers plug in behind it. Each provider package is evaluated separately when added. |

### LLM infrastructure

| Project | Licence | Latest release | Security advisories (most recent) | Decision | Why |
|---|---|---|---|---|---|
| LiteLLM | MIT; `enterprise/` under a commercial licence | v1.113.1, 9 Dec | 4 pages; 5 Dec 2026: proxy requests to arbitrary hosts (High); Nov 2026: passwords stored in plaintext by a bulk update, cache activity readable (Moderate) | **Reject** as a required service | A separate Python proxy with its own keys and users. The in-process gateway (Microsoft.Extensions.AI plus our usage, budget and permission layer) covers routing, fallback and cost tracking without another service. |
| Ollama | MIT | v0.40.21, 4 Dec | none published | **Connect (optional), Phase 4** | Local models for private or offline use, reached through its OpenAI-compatible API by the gateway. |
| vLLM | Apache-2.0 | v0.35.0, 8 Dec 2026 | 16 pages; 8 Dec 2026: three DoS issues (Moderate) | **Reject** for now | Only relevant if you run your own GPU servers. |

### Analytics and monitoring

| Project | Licence | Latest release | Security advisories (most recent) | Decision | Why |
|---|---|---|---|---|---|
| PostHog | MIT ("MIT Expat"); `ee/` under its own licence | hog 1.2.1, 9 Dec | 1 (2023, Low, SSRF) | **Connect (optional), Phase 9** | The platform already records its own analytics events. PostHog can be added as an integration for product analytics. |
| Grafana | AGPL-3.0-only (with Apache-2.0 exceptions listed in its LICENSING.md) | v13.4.0, 8 Dec 2026 | 3 pages; most recent shown are from 2023 (XSS, cache) | **Connect (optional), Phase 7** | May run unmodified next to the platform to chart Prometheus metrics. Not embedded, so no AGPL obligations reach our code. |
| Prometheus | Apache-2.0 | 3.13.7, 9 Dec | 6; Apr 2026: remote-read DoS (High), Azure AD secret exposed via config API (High), stored XSS (Moderate) | **Connect (optional), Phase 7** | The API will expose standard metrics that Prometheus (or any compatible collector) can scrape. |
| OpenTelemetry .NET | Apache-2.0 | core-1.21.0, 11 Nov 2026 | 6; Apr 2026: OTLP disk-retry path, Zipkin/Jaeger exporter issues (Moderate) | **Adopt (library), Phase 7** | Standard traces and metrics from inside the API. We use only the OTLP/Prometheus exporters and leave disk retry off. |
| Sentry | FSL-1.1-Apache-2.0 (source-available; no competing use; becomes Apache-2.0 after two years) | per-package tags, 10 Dec | 3 pages; Nov/Oct/Aug 2026: SSO account-takeover issues (High/Critical) | **Connect (optional)** | Not self-hosted by us. If wanted, the hosted service is reached through its SDK; the SDK's licence is checked when added. |
| Uptime Kuma | MIT | 2.5.13, 1 Dec | 3 pages; Nov 2026: authenticated RCE (High), Host-header injection (Moderate); Oct 2026: privilege escalation (High) | **Build** internal probes; **Connect (optional)** | The monitoring module runs its own health probes inside the platform. An external Uptime Kuma, kept patched, is still useful to watch the platform from outside. |

### Authentication and authorization

| Project | Licence | Latest release | Security advisories (most recent) | Decision | Why |
|---|---|---|---|---|---|
| Keycloak | Apache-2.0 | 26.8.2, 5 Nov 2026 | 9 pages; 19 Nov 2026: unauthenticated account takeover (Critical) | **Reject** | Your rule: existing authentication stays intact. The API's JWT sign-in and the separate auth app remain. |
| ZITADEL | AGPL-3.0 (with exceptions in LICENSING.md) | v4.22.0, 9 Dec 2026 | 10 pages; 1 Dec 2026: privilege escalation to system admin (Critical), account takeover (High) | **Reject** | Same reason, plus AGPL and a recent Critical issue. |
| Casbin / Casbin.NET | Apache-2.0 (moved to the Apache incubator) | Casbin.NET v2.21.2, 16 Jun 2026 | none published | **Build** (reference) | A good general policy engine, but our engine must also hide fields and turn record conditions into database filters, which Casbin does not do. We take its "domain" idea for organization-scoped roles in Phase 2. |
| Open Policy Agent | Apache-2.0 | v1.23.2, 9 Dec 2026 | 5; 9 Dec 2026: policy state leak across policies (Critical); Nov/Oct 2026 (High) | **Reject** | A separate Go service on every request; our conditions already cover attribute-based rules. |

### Developer infrastructure

| Project | Licence | Latest release | Security advisories (most recent) | Decision | Why |
|---|---|---|---|---|---|
| Appsmith | Apache-2.0 | v2.8.0, 10 Dec 2026 | 6 pages; Nov/Oct 2026: unauthorized datasource access (Moderate), SSRF (High), account takeover (High) | **Reject** | An internal-tool builder; the admin panel is our internal tool. |
| ToolJet | AGPL-3.0 | v4.0.11-lts, 9 Dec 2026 | 6 pages; Dec/Nov 2026: SSRF denylist bypasses (Moderate) | **Reject** | Same, with AGPL. Its SSRF bypasses (IPv6 literals, IPv4-mapped IPv6) are test cases for our HTTP action guard. |
| Supabase | Apache-2.0 | v1.26.08 digest, 7 Aug 2026 | none published | **Reject** | We already run PostgreSQL with our own API and auth. |
| pgvector | PostgreSQL-style permissive licence | no GitHub releases | none published | **Adopt, Phase 8** | Vector search inside the same PostgreSQL, so knowledge retrieval stays under the same permissions and backups. Needs the extension on the database host; checked before Phase 8. |
| pgvector-dotnet | MIT | no GitHub releases | none published | **Adopt (library), Phase 8** | EF Core/Npgsql type mapping for pgvector. |

## 2. Licence compatibility

- **Nothing was copied.** Every "Build" decision is an independent implementation of a concept. No source file, UI
  asset or text from these projects is in this repository.
- **Libraries we plan to add** are MIT (Microsoft.Extensions.AI, pgvector-dotnet), Apache-2.0 (OpenTelemetry .NET) or
  PostgreSQL-style permissive (pgvector, which runs in the database, not in our code). All allow use in a closed-source
  commercial product. Apache-2.0 asks us to keep its NOTICE text when we redistribute binaries.
- **Services we may connect to** (n8n, Activepieces, Grafana, Prometheus, PostHog, Uptime Kuma, Ollama, OpenHands)
  run as separate, unmodified programs. Talking to them over HTTP does not combine their code with ours. Two need care:
  - n8n's Sustainable Use Licence allows internal business use only. You may self-host it for your own team, but not
    offer it to customers.
  - AGPL (Grafana) only affects you if you modify it and let others use the modified version over a network.
- **Not allowed to copy from, even in part:** Directus (MSCL), Sentry (FSL), n8n (SUL), Dify (modified Apache), and
  any `ee/` or `enterprise/` folder (Strapi, PostHog, Activepieces, LiteLLM).

## 3. What the advisories teach us (security checklist)

These recurring problems in comparable platforms became design rules for this one:

| Seen in | Problem | Rule here |
|---|---|---|
| Strapi, Directus | Filters that reach related data the user may not read; SQL built from schema names | Schema names never become SQL; filters are parameterised; permissions apply to related records. |
| Directus | Regex and recursion DoS in filters and validation | Admin-written regexes run with a 100 ms timeout; filter depth and size are limited. |
| Payload | Scheduled publishing without an authorization check | Publish permission is checked when a time is set. Phase 1 adds the approval engine for anything that needs a second person. |
| Activepieces, Appsmith | Job dashboards and datasources reachable without proper authorization | Every admin endpoint goes through the permission engine; there are no unauthenticated dashboards. |
| ToolJet, Appsmith, LiteLLM, Windmill | SSRF from HTTP actions, including IPv6 tricks; sandbox escapes when running user code | The automation engine's HTTP action will resolve hostnames and refuse private, loopback, link-local and IPv4-mapped addresses. No user-written code runs on the server. |
| Semantic Kernel, n8n | Agent tools that write files or run scripts beyond what was intended | AI agents get only tools from our registry. Each tool declares its resource and action and is checked like a user request. Anything that changes data becomes a proposal for a person to approve. |
| Dify | Rate limits bypassed with spoofed `X-Forwarded-For` | Forwarded headers are trusted only from configured proxies (this API does not read them at all today). |
| LiteLLM | Passwords stored in plaintext by a bulk update | Admin user tools never read or write password hashes, tokens or MFA secrets. |
| Sentry, Keycloak, ZITADEL | SSO and reset-flow account takeovers | Sign-in stays in the existing, tested code. New user-control features (Phase 2) go through it rather than adding sign-in paths. |
