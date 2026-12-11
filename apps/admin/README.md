# ArabicDiraco CMS & Administration Platform (`admin.diraco.com`)

Official editorial, operations, moderation, and control center for Arabic Diraco built with **Nuxt 4**, **Vue 3**, **TypeScript**, and the **Arabic Diraco TypeScript SDK** (`@arabicdiraco/sdk`).

## Architecture & Separation of Concerns

```
                     Arabic Diraco PLATFORM
                          │
         ┌────────────────┴────────────────┐
         │                                 │
     SvelteKit                          Nuxt 4
      Arabic Diraco                         admin.diraco.com
    Public Web                         CMS/Admin
         │                                 │
         └────────────────┬────────────────┘
                          ▼
                     Arabic Diraco .NET API
                    CORE PLATFORM
                          │
            ┌─────────────┼─────────────┐
            ▼             ▼             ▼
       PostgreSQL       Redis      S3/R2/MinIO
```

- **No Direct Database Access**: Nuxt communicates exclusively with the ASP.NET Core API via `@arabicdiraco/sdk`.
- **Public vs. Internal Isolation**: SvelteKit (`apps/web`) serves public consumers; Nuxt 4 (`apps/admin`) serves authorized staff.
- **Strict Role Authorization**: Backend verifies and enforces role claims (`SuperAdmin`, `Admin`, `Editor`, `Moderator`, etc.) on all mutations.

## Getting Started

### 1. Install Dependencies
```bash
pnpm install
```

### 2. Development Mode
```bash
pnpm -C apps/admin dev
```
Accessible at: `http://localhost:3001`

### 3. Build for Production
```bash
pnpm -C packages/arabicdiraco-sdk-typescript run build
pnpm -C apps/admin build
```

## Features

- **Dashboard**: Real-time KPI counters, pending reports count, and media worker statistics.
- **Editorial CMS**: News, Breaking News bulletins, Podcast series, Audio tracks, Radio stations, and Digital Books.
- **Media & Workers**: Asset browser and dead-letter queue monitor with one-click retry for failed background jobs.
- **People**: User accounts, role promotion, and creator badge verification.
- **Governance**: Content moderation queue, reported comment triage, and takedown workflows.
- **Monetization**: Subscription tracking, payment ledger, and creator payout request approvals.
- **Developer Platform**: Registered apps, client IDs, API keys, and partner applications.
- **System**: Real-time health probes (`/health/ready`), outbox queues, and immutable administrative audit trails.
