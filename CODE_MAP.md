# ARABIC DIRACO — Comprehensive Platform Code Map

This document provides a complete architectural map and directory index of the **Arabic Diraco** modular monolith backend platform, covering all components created across Steps 2 through 8.

---

## 1. High-Level Architecture

Arabic Diraco is built as a high-throughput, modular monolith adhering to **Clean Architecture** principles, strict backend/API segregation, zero-downtime maintenance capabilities, and enterprise-grade developer extensibility.

```mermaid
graph TD
    Client[Web / Mobile / Desktop / Third-Party SDKs] --> API[ArabicDiraco.Api Layer]
    API --> Application[ArabicDiraco.Application Layer]
    Application --> Domain[ArabicDiraco.Domain Layer]
    Infrastructure[ArabicDiraco.Infrastructure Layer] --> Domain
    Infrastructure --> Application
    API --> Infrastructure

    subgraph External & Persistence
        DB[(PostgreSQL 16)]
        Cache[(Redis 7)]
        Storage[(S3 / MinIO Object Storage)]
        Webhooks[Target Webhook Endpoints]
    end

    Infrastructure --> DB
    Infrastructure --> Cache
    Infrastructure --> Storage
    Infrastructure --> Webhooks
```

---

## 2. Directory Structure Overview

```
diraco.com/
├── apps/
│   └── web/                   # Public Arabic Diraco Web Application (SvelteKit 2, Svelte 5, SSR, Audio Player)
├── src/
│   ├── ArabicDiraco.Domain/             # Core entities, value objects, domain enums, domain events
│   ├── ArabicDiraco.Application/        # Business logic, use cases, DTOs, interfaces, validators
│   ├── ArabicDiraco.Infrastructure/     # EF Core persistence, media processing, security, caching, integrations
│   └── ArabicDiraco.Api/                # ASP.NET Core Web API, controllers, middlewares, SignalR hubs, workers
├── packages/                  # Official Client SDKs
│   ├── arabicdiraco-sdk-typescript/     # TypeScript / JavaScript client library
│   ├── arabicdiraco-sdk-python/         # Python client library (standard library HTTP, typed models)
│   ├── arabicdiraco-sdk-swift/          # Swift / Apple ecosystem package (async/await, SPM)
│   └── arabicdiraco-sdk-kotlin/         # Kotlin / Android / JVM package (coroutines, Gradle)
├── tests/
│   ├── ArabicDiraco.UnitTests/          # 87 isolated unit tests across domain, services, and security
│   └── ArabicDiraco.IntegrationTests/   # 83 end-to-end integration tests using in-memory / test harness
├── docs/                      # Production, architecture, runbooks, and developer API guides
│   ├── api/                   # Developer guides, OAuth 2.0 PKCE, webhooks, rate limits, OpenAPI
│   │   └── examples/          # 6 end-to-end code integration recipes
│   └── runbooks/              # 8 production incident management runbooks
├── loadtests/                 # k6 load testing scripts (smoke, load, spike)
├── scripts/                   # SDK and OpenAPI code generation automation
├── Dockerfile                 # Hardened multi-stage non-root container configuration
└── docker-compose.yml         # Full local orchestration (PostgreSQL, Redis, MinIO, API)
```

---

## 3. Domain Layer (`src/ArabicDiraco.Domain`)

The Domain layer is completely independent of external frameworks and encapsulates enterprise business models, rules, and aggregates.

### 3.1 Entities (`src/ArabicDiraco.Domain/Entities/`)

| File | Domain Aggregate | Key Entities Included |
|:---|:---|:---|
| [`User.cs`](/src/ArabicDiraco.Domain/Entities/User.cs) | Identity & Access | `User`, `RefreshToken`, `UserFollow` |
| [`CreatorProfile.cs`](/src/ArabicDiraco.Domain/Entities/CreatorProfile.cs) | Creator Platform | `CreatorProfile`, `CreatorSubscriber` |
| [`Article.cs`](/src/ArabicDiraco.Domain/Entities/Article.cs) | News & Editorial | `Article`, `ArticleRevision`, `ArticleTag` |
| [`Podcast.cs`](/src/ArabicDiraco.Domain/Entities/Podcast.cs) | Spoken Audio | `Podcast`, `PodcastEpisode`, `PodcastSubscription` |
| [`AudioTrack.cs`](/src/ArabicDiraco.Domain/Entities/AudioTrack.cs) | Music Platform | `AudioTrack`, `Album`, `Artist` |
| [`RadioStation.cs`](/src/ArabicDiraco.Domain/Entities/RadioStation.cs) | Live Streaming | `RadioStation`, `RadioSchedule`, `RadioTrackHistory` |
| [`Book.cs`](/src/ArabicDiraco.Domain/Entities/Book.cs) | Books & Literature | `Book`, `BookChapter`, `BookProgress` |
| [`Media.cs`](/src/ArabicDiraco.Domain/Entities/Media.cs) | Media Core | `Media`, `MediaFile`, `MediaChunk` |
| [`MediaManifest.cs`](/src/ArabicDiraco.Domain/Entities/MediaManifest.cs) | Adaptive Bitrate | `MediaManifest`, `StreamRendition` (HLS/DASH) |
| [`MediaProcessingJob.cs`](/src/ArabicDiraco.Domain/Entities/MediaProcessingJob.cs) | Encoding Pipeline | `MediaProcessingJob`, `JobHeartbeat` |
| [`Playlist.cs`](/src/ArabicDiraco.Domain/Entities/Playlist.cs) | Media Collections | `Playlist`, `PlaylistItem` |
| [`Collection.cs`](/src/ArabicDiraco.Domain/Entities/Collection.cs) | Curated Content | `Collection`, `CollectionItem` |
| [`SocialEntities.cs`](/src/ArabicDiraco.Domain/Entities/SocialEntities.cs) | Engagement | `Comment`, `Reaction`, `ShareEvent` |
| [`SavedItem.cs`](/src/ArabicDiraco.Domain/Entities/SavedItem.cs) | Bookmarks | `SavedItem`, `BookmarkFolder` |
| [`UserPersonalizationEntities.cs`](/src/ArabicDiraco.Domain/Entities/UserPersonalizationEntities.cs) | Personalization | `UserInterestProfile`, `ContentPreference`, `UserDeviceSession` |
| [`MonetizationEntities.cs`](/src/ArabicDiraco.Domain/Entities/MonetizationEntities.cs) | Monetization | `SubscriptionPlan`, `UserSubscription`, `CreatorTip`, `FinancialTransaction` |
| [`AnalyticsEntities.cs`](/src/ArabicDiraco.Domain/Entities/AnalyticsEntities.cs) | Analytics | `PlaybackSession`, `AnalyticsEvent`, `ContentMetricSnapshot` |
| [`GovernanceEntities.cs`](/src/ArabicDiraco.Domain/Entities/GovernanceEntities.cs) | Audit & Moderation | `AuditLog`, `ModerationQueueItem`, `ContentReport` |
| [`OutboxEntities.cs`](/src/ArabicDiraco.Domain/Entities/OutboxEntities.cs) | Reliability | `OutboxMessage`, `AbuseEvent` |
| [`DeveloperPlatformEntities.cs`](/src/ArabicDiraco.Domain/Entities/DeveloperPlatformEntities.cs) | Developer Ecosystem | `DeveloperAccount`, `DeveloperApplication`, `ApiKey`, `OAuthAuthorizationCode`, `OAuthToken`, `WebhookEndpoint`, `WebhookDelivery`, `ApiUsageEvent`, `PartnerApplication`, `DeveloperAuditLog`, `IdempotencyRecord` |

### 3.2 Enums & Primitives
- [`DomainEnums.cs`](/src/ArabicDiraco.Domain/Enums/DomainEnums.cs): `UserRole`, `ContentPublishStatus`, `MediaType`, `MediaStatus`, `JobStatus`, `JobPriority`, `SubscriptionTier`, `PaymentStatus`, `TransactionType`, `AbuseEventType`.
- [`DeveloperEnums.cs`](/src/ArabicDiraco.Domain/Enums/DeveloperEnums.cs): `DeveloperAccountStatus`, `AppEnvironment` (`Production`, `Sandbox`), `AppStatus`, `ClientType`, `AppClassification`, `RateLimitTier`, `ApiKeyStatus`, `WebhookEndpointStatus`, `WebhookDeliveryStatus`, `PartnerStatus`.
- [`BaseEntity.cs`](/src/ArabicDiraco.Domain/Common/BaseEntity.cs): Auditable base class with UTC timestamps (`CreatedAtUtc`, `UpdatedAtUtc`, `IsDeleted`).
- [`Result.cs`](/src/ArabicDiraco.Domain/Common/Result.cs): Functional railway result wrapper (`Result<T>`).

---

## 4. Application Layer (`src/ArabicDiraco.Application`)

Encapsulates application use cases, business validation, DTOs, and interface contracts.

### 4.1 Business Services (`src/ArabicDiraco.Application/Services/`)

- [`AuthService.cs`](/src/ArabicDiraco.Application/Services/AuthService.cs): User registration, Argon2id/BCrypt authentication, JWT creation, token family replay attack defense, and session invalidation.
- [`NewsService.cs`](/src/ArabicDiraco.Application/Services/NewsService.cs): Editorial article drafting, scheduled publishing, tagging, and category navigation.
- [`PodcastService.cs`](/src/ArabicDiraco.Application/Services/PodcastService.cs): Podcast show management, episode media association, RSS feeds, and playback tracking.
- [`AudioService.cs`](/src/ArabicDiraco.Application/Services/AudioService.cs): Music track uploading, artist/album cataloging, and audio stream routing.
- [`RadioService.cs`](/src/ArabicDiraco.Application/Services/RadioService.cs): Live radio stream metadata, scheduled shows, and real-time listener counts.
- [`BookService.cs`](/src/ArabicDiraco.Application/Services/BookService.cs): Books, chapters, EPUB/PDF distribution, and reading position sync.
- [`MediaService.cs`](/src/ArabicDiraco.Application/Services/MediaService.cs): File validation, upload tokens, chunk merging, and CDN stream URL resolution.
- [`CreatorService.cs`](/src/ArabicDiraco.Application/Services/CreatorService.cs): Creator onboarding, verified badges, follower management, and subscriber counts.
- [`SocialService.cs`](/src/ArabicDiraco.Application/Services/SocialService.cs): Threaded comments, reaction counters, and social shares.
- [`MonetizationService.cs`](/src/ArabicDiraco.Application/Services/MonetizationService.cs): Subscription tiers, paywall entitlement verification, tipping, and creator payouts.
- [`ContentAccessService.cs`](/src/ArabicDiraco.Application/Services/ContentAccessService.cs): Unified content authorization gating (Free, Metered, Subscription, Paywall).
- [`UserPersonalizationService.cs`](/src/ArabicDiraco.Application/Services/UserPersonalizationService.cs): Personalized home feeds, dynamic topic affinity, and continued playback queues.
- [`DeviceAndSessionService.cs`](/src/ArabicDiraco.Application/Services/DeviceAndSessionService.cs): Cross-device playback state synchronization (Handoff) and active session tracking.
- [`FeatureFlagService.cs`](/src/ArabicDiraco.Application/Services/FeatureFlagService.cs): Runtime feature toggles and gradual percentage rollout evaluation.
- [`ModerationService.cs`](/src/ArabicDiraco.Application/Services/ModerationService.cs): Automated content screening, report ticketing, and moderation actions.
- [`DeveloperPlatformServices.cs`](/src/ArabicDiraco.Application/Services/DeveloperPlatformServices.cs):
  - `DeveloperAccountService`: Developer registrations and application creation.
  - `DeveloperApplicationService`: Client secret rotation with 7-day grace period backward compatibility.
  - `ApiKeyService`: Prefix routing (`arabicdiraco_live_` vs `arabicdiraco_test_`), SHA-256 hashing, and IP whitelisting.
  - `OAuthService`: RFC 7636 PKCE validation, code exchange, token revocation, and introspection.
  - `WebhookService`: Endpoint management and transactional dispatch queueing.
  - `ApiUsageService`: Granular request usage tracking and metrics aggregation.
  - `PartnerService`: Enterprise partner tier onboarding and custom limits.
  - `SandboxService`: Isolated sandbox environment data resets and mock generators.
  - `CreatorExportService`: Comprehensive creator data export.

### 4.2 Interfaces & Contracts (`src/ArabicDiraco.Application/Interfaces/`)
- [`IApplicationDbContext.cs`](/src/ArabicDiraco.Application/Interfaces/IApplicationDbContext.cs): EF Core abstraction exposing all database sets.
- [`ServiceInterfaces.cs`](/src/ArabicDiraco.Application/Interfaces/ServiceInterfaces.cs): Core contracts for storage, notifications, media queue, CDN, and payment gateways.
- [`IDeveloperPlatformServices.cs`](/src/ArabicDiraco.Application/Interfaces/IDeveloperPlatformServices.cs): Developer platform interfaces, payment and cloud integration contracts.
- [`ISecretProvider.cs`](/src/ArabicDiraco.Application/Interfaces/ISecretProvider.cs): Pluggable secrets retrieval abstraction.

---

## 5. Infrastructure Layer (`src/ArabicDiraco.Infrastructure`)

Provides concrete implementations for persistence, third-party communication, security hashing, background processing, and media pipelines.

### 5.1 Persistence & Database
- [`ArabicDiracoDbContext.cs`](/src/ArabicDiraco.Infrastructure/Persistence/ArabicDiracoDbContext.cs):
  - Configures all entity relationships, shadow properties, and cascade deletion policies.
  - Enforces **immutability guarantees** on `AuditLogs` and `FinancialTransactions` (preventing updates or deletes).
  - High-performance composite database indexes for queries on articles, audio, podcasts, API keys, OAuth tokens, and analytics events.
- [`DbInitializer.cs`](/src/ArabicDiraco.Infrastructure/Persistence/DbInitializer.cs): Seeds administrative roles, standard categories, demo creators, media files, developer apps, live/test API keys, and webhooks.

### 5.2 Media Processing & Storage
- [`S3StorageService.cs`](/src/ArabicDiraco.Infrastructure/Services/S3StorageService.cs): S3/MinIO compatible object store provider supporting streaming byte ranges, chunk uploads, and presigned URLs.
- [`AudioProcessor.cs`](/src/ArabicDiraco.Infrastructure/Services/AudioProcessor.cs): FFmpeg audio transcoding, bitrate adaptation (128k, 256k, 320k), duration extraction, and waveform generation.
- [`VideoProcessor.cs`](/src/ArabicDiraco.Infrastructure/Services/VideoProcessor.cs): HLS multi-rendition encoding (1080p, 720p, 480p, 360p) and thumbnail extraction.
- [`ImageProcessor.cs`](/src/ArabicDiraco.Infrastructure/Services/ImageProcessor.cs): Responsive image resizing, WebP conversion, and metadata stripping.
- [`ChannelMediaProcessingQueue.cs`](/src/ArabicDiraco.Infrastructure/Services/ChannelMediaProcessingQueue.cs): In-memory bounded channel for asynchronous media ingestion handoff.
- [`MediaProcessingJobService.cs`](/src/ArabicDiraco.Infrastructure/Services/MediaProcessingJobService.cs): Priority queue claiming, worker lease heartbeats, stuck job reclamation, and dead-letter queueing.

### 5.3 Security, Networking & Developer Services
- [`WebhookDeliveryClient.cs`](/src/ArabicDiraco.Infrastructure/Services/WebhookDeliveryClient.cs):
  - **SSRF Defense Engine**: Pre-resolves IP addresses before dispatching HTTP webhooks, strictly blocking loopback (`127.0.0.1`, `::1`), RFC 1918 subnets (`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`), and cloud metadata (`169.254.169.254`).
  - **HMAC-SHA256 Signatures**: Computes `X-ArabicDiraco-Signature: t={timestamp},v1={hash}` using webhook secret.
  - Enforces 5-second request timeouts.
- [`MfaAndSecurityServices.cs`](/src/ArabicDiraco.Infrastructure/Services/MfaAndSecurityServices.cs):
  - `MfaService`: Multi-factor authentication token validation.
  - `RequestSignatureService`: Enterprise payload signature verification.
  - `IdempotencyService`: Request deduplication via `Idempotency-Key` tracking.
- [`SecurityServices.cs`](/src/ArabicDiraco.Infrastructure/Services/SecurityServices.cs): Password hashing, token generation, and encryption helpers.
- [`CdnService.cs`](/src/ArabicDiraco.Infrastructure/Services/CdnService.cs): CDN cache purge coordination.
- [`ArabicDiracoMetrics.cs`](/src/ArabicDiraco.Infrastructure/Services/ArabicDiracoMetrics.cs): OpenTelemetry instruments and system metrics counters.

---

## 6. API Layer (`src/ArabicDiraco.Api`)

The entry point for all HTTP and WebSocket requests, exposing RESTful endpoints and managing host middleware.

### 6.1 Controllers (`src/ArabicDiraco.Api/Controllers/v1/`)

| Controller | Base Route | Key Operations |
|:---|:---|:---|
| [`AuthAndUsersControllers.cs`](/src/ArabicDiraco.Api/Controllers/v1/AuthAndUsersControllers.cs) | `/api/v1/auth`, `/api/v1/users` | Register, login, refresh tokens, session revocation (`/revoke-all`), profiles |
| [`OAuthController.cs`](/src/ArabicDiraco.Api/Controllers/v1/OAuthController.cs) | `/oauth` | `/authorize` (PKCE), `/token`, `/revoke`, `/introspect` |
| [`DevelopersController.cs`](/src/ArabicDiraco.Api/Controllers/v1/DevelopersController.cs) | `/api/v1/developers` | `/me`, `/apps`, `/apps/{id}/keys`, `/apps/{id}/rotate-secret`, `/usage` |
| [`WebhooksController.cs`](/src/ArabicDiraco.Api/Controllers/v1/WebhooksController.cs) | `/api/v1/webhooks` | Subscriptions, update URL/events, test dispatch (`/test`) |
| [`CreatorsAndNewsControllers.cs`](/src/ArabicDiraco.Api/Controllers/v1/CreatorsAndNewsControllers.cs) | `/api/v1/news`, `/api/v1/creators` | Article editorial, publishing, creator profiles, creator data export (`/me/export`) |
| [`PodcastsControllers.cs`](/src/ArabicDiraco.Api/Controllers/v1/PodcastsControllers.cs) | `/api/v1/podcasts`, `/api/v1/episodes` | Podcast series, episode audio streaming with HTTP 206 partial range support |
| [`AudioAndRadioControllers.cs`](/src/ArabicDiraco.Api/Controllers/v1/AudioAndRadioControllers.cs) | `/api/v1/audio`, `/api/v1/radio` | Music track streaming, playlists, live radio broadcast stations |
| [`BooksController.cs`](/src/ArabicDiraco.Api/Controllers/v1/BooksController.cs) | `/api/v1/books` | Books catalog, reading progress synchronization, downloads |
| [`MediaController.cs`](/src/ArabicDiraco.Api/Controllers/v1/MediaController.cs) | `/api/v1/media` | Direct media streaming, HLS manifests, stream tokens |
| [`UploadsController.cs`](/src/ArabicDiraco.Api/Controllers/v1/UploadsController.cs) | `/api/v1/uploads` | Direct media uploads, resumable chunk uploads (`/chunks/init`, `/upload`) |
| [`PlaylistsAndCollectionsControllers.cs`](/src/ArabicDiraco.Api/Controllers/v1/PlaylistsAndCollectionsControllers.cs) | `/api/v1/playlists`, `/api/v1/collections` | User playlists, curated editorial collections |
| [`SocialControllers.cs`](/src/ArabicDiraco.Api/Controllers/v1/SocialControllers.cs) | `/api/v1/comments`, `/api/v1/reactions`, `/api/v1/shares` | Social comments, reactions, and share counters |
| [`SavedController.cs`](/src/ArabicDiraco.Api/Controllers/v1/SavedController.cs) | `/api/v1/saved` | Content bookmarks and saved items |
| [`HomeController.cs`](/src/ArabicDiraco.Api/Controllers/v1/HomeController.cs) | `/api/v1/home` | Personalized home feed aggregation |
| [`RecommendationsController.cs`](/src/ArabicDiraco.Api/Controllers/v1/RecommendationsController.cs) | `/api/v1/recommendations` | Hybrid AI recommendation feeds, similar content discovery |
| [`UserPersonalizationController.cs`](/src/ArabicDiraco.Api/Controllers/v1/UserPersonalizationController.cs) | `/api/v1/personalization` | Reading history, playback queues, topic preferences |
| [`DevicesController.cs`](/src/ArabicDiraco.Api/Controllers/v1/DevicesController.cs) | `/api/v1/devices` | Registered device roster, cross-device playback handoff (`/handoff`) |
| [`MonetizationController.cs`](/src/ArabicDiraco.Api/Controllers/v1/MonetizationController.cs) | `/api/v1/subscriptions`, `/api/v1/tips` | Subscription plans, creator tips, billing status |
| [`PaymentsController.cs`](/src/ArabicDiraco.Api/Controllers/v1/PaymentsController.cs) | `/api/v1/payments` | Payment intent initiation, gateway webhook callbacks |
| [`ContentAccessController.cs`](/src/ArabicDiraco.Api/Controllers/v1/ContentAccessController.cs) | `/api/v1/access` | Content paywall entitlement validation |
| [`AnalyticsController.cs`](/src/ArabicDiraco.Api/Controllers/v1/AnalyticsController.cs) | `/api/v1/analytics` | High-throughput playback heartbeat ingestion, metric summaries |
| [`SearchAndDiscoveryControllers.cs`](/src/ArabicDiraco.Api/Controllers/v1/SearchAndDiscoveryControllers.cs) | `/api/v1/search`, `/api/v1/trending` | Unified cross-format search, trending algorithms |
| [`DiscoveryController.cs`](/src/ArabicDiraco.Api/Controllers/v1/DiscoveryController.cs) | `/api/v1/discovery` | Content discovery and explore feeds |
| [`GovernanceAndMediaControllers.cs`](/src/ArabicDiraco.Api/Controllers/v1/GovernanceAndMediaControllers.cs) | `/api/v1/governance`, `/api/v1/reports` | Content flagging, audit trail query, user reporting |
| [`SandboxController.cs`](/src/ArabicDiraco.Api/Controllers/v1/SandboxController.cs) | `/api/v1/sandbox` | Mock data generation, sandbox state reset (`/reset`) |
| [`StatusController.cs`](/src/ArabicDiraco.Api/Controllers/v1/StatusController.cs) | `/api/v1/status` | Public platform status and system component health |
| [`AdminJobsController.cs`](/src/ArabicDiraco.Api/Controllers/v1/AdminJobsController.cs) | `/api/v1/admin/jobs` | Dead-letter queue inspection, manual job retry, queue statistics |
| [`AdminDeveloperController.cs`](/src/ArabicDiraco.Api/Controllers/v1/AdminDeveloperController.cs) | `/api/v1/admin/developers` | Developer app reviews, partner promotions, tier upgrades |
| [`AdminMediaController.cs`](/src/ArabicDiraco.Api/Controllers/v1/AdminMediaController.cs) | `/api/v1/admin/media` | Media storage quota management, orphaned asset cleanup |
| [`AdminMonetizationController.cs`](/src/ArabicDiraco.Api/Controllers/v1/AdminMonetizationController.cs) | `/api/v1/admin/monetization` | Financial transaction ledger auditing, payout reconciliation |

### 6.2 Middleware Pipeline (`src/ArabicDiraco.Api/Middleware/`)
- [`Middlewares.cs`](/src/ArabicDiraco.Api/Middleware/Middlewares.cs):
  - `CorrelationIdMiddleware`: Injects or propagates `X-Request-ID` across logging scopes and response headers.
  - `ExceptionHandlingMiddleware`: Sanitizes unhandled exceptions into RFC 7807 Problem Details with request IDs.
  - `SecurityHeadersMiddleware`: Emits `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Strict-Transport-Security`, `Content-Security-Policy: default-src 'none'`, and `Referrer-Policy`.
  - `MaintenanceModeMiddleware`: Intercepts mutating requests (POST/PUT/PATCH/DELETE) and returns `503 SERVICE_MAINTENANCE` during planned outages.
- [`DeveloperMiddlewares.cs`](/src/ArabicDiraco.Api/Middleware/DeveloperMiddlewares.cs):
  - `DeveloperAuthenticationMiddleware`: Intercepts `Authorization: Bearer arabicdiraco_*` or `X-Api-Key: arabicdiraco_*`, validates key prefix and environment, and attaches authenticated `ClaimsPrincipal`.
  - `DeveloperRateLimitingMiddleware`: Enforces tier quotas (60/300/1200/6000 rpm) and injects standard `X-RateLimit-*` headers.
  - `ApiUsageTrackingMiddleware`: Asynchronously logs API consumption events.
  - `ApiDeprecationMiddleware`: Emits RFC `Deprecation` and `Sunset` headers on deprecated routes.
  - `[RequireScope]` Action Filter: Enforces scope claims on protected endpoints.

### 6.3 Background Workers (`src/ArabicDiraco.Api/BackgroundServices/`)
- [`WebhookDeliveryBackgroundWorker.cs`](/src/ArabicDiraco.Api/BackgroundServices/WebhookDeliveryBackgroundWorker.cs): Polls pending and retryable webhook deliveries, executing exponential backoff dispatching.
- [`MediaProcessingBackgroundWorker.cs`](/src/ArabicDiraco.Api/BackgroundServices/MediaProcessingBackgroundWorker.cs): Reclaims dead worker leases and executes priority encoding jobs.
- [`OutboxProcessingWorker.cs`](/src/ArabicDiraco.Api/BackgroundServices/OutboxProcessingWorker.cs): Dispatches outbox domain events to prevent distributed transaction loss.
- [`ScheduledPublishingWorker.cs`](/src/ArabicDiraco.Api/BackgroundServices/ScheduledPublishingWorker.cs): Promotes scheduled articles and podcast episodes to `Published` state.
- [`PlatformEcosystemBackgroundWorker.cs`](/src/ArabicDiraco.Api/BackgroundServices/PlatformEcosystemBackgroundWorker.cs): Aggregates content analytics snapshots, refreshes trending lists, and audits subscriptions.

### 6.4 Real-Time WebSockets (`src/ArabicDiraco.Api/Hubs/`)
- [`Hubs.cs`](/src/ArabicDiraco.Api/Hubs/Hubs.cs):
  - `RadioHub` (`/hubs/radio`): Real-time broadcast metadata and now-playing track sync.
  - `NotificationHub` (`/hubs/notifications`): User notifications and creator alerts.
  - `MediaProcessingHub` (`/hubs/media`): Progress updates on long-running transcoding jobs.

---

## 7. Official Client SDKs (`packages/`)

Official, idiomatic client libraries packaged for web, mobile, desktop, and third-party developers.

```
packages/
├── arabicdiraco-sdk-typescript/         # TypeScript / JavaScript
│   ├── src/
│   │   ├── index.ts           # Root exports
│   │   ├── client.ts          # ArabicDiracoClient implementation (fetch-based, token management)
│   │   ├── types.ts           # Strongly-typed models matching API contracts
│   │   └── errors.ts          # ArabicDiracoApiError, ArabicDiracoAuthenticationError, ArabicDiracoRateLimitError
│   ├── package.json
│   └── tsconfig.json
├── arabicdiraco-sdk-python/             # Python 3.9+
│   ├── arabicdiraco_sdk/
│   │   ├── __init__.py        # Root exports
│   │   ├── client.py          # ArabicDiracoClient (urllib standard library, context manager)
│   │   ├── models.py          # Typed dataclasses
│   │   └── errors.py          # ArabicDiracoError hierarchy
│   ├── pyproject.toml
│   └── README.md
├── arabicdiraco-sdk-swift/              # Swift / Apple Platforms (iOS, macOS, visionOS)
│   ├── Sources/ArabicDiracoSdk/
│   │   └── ArabicDiracoClient.swift     # URLSession async/await client with Codable models
│   └── Package.swift          # Swift Package Manager manifest
└── arabicdiraco-sdk-kotlin/             # Kotlin / Android / JVM
    ├── src/main/kotlin/com/arabicdiraco/sdk/
    │   └── ArabicDiracoClient.kt        # Coroutine-based suspend client with OkHttp support
    └── build.gradle.kts       # Gradle build configuration
```

---

## 8. Test Suite (`tests/`)

The platform contains **170 automated tests** covering unit logic and end-to-end integration flows with a **100% pass rate**.

### 8.1 Unit Tests (`tests/ArabicDiraco.UnitTests/`) — 87 Tests
- [`Step8UnitTests.cs`](/tests/ArabicDiraco.UnitTests/Step8UnitTests.cs): API key prefixing, SHA-256 hashing, environment isolation, PKCE verification (`S256` & `plain`), SSRF IP blocklist verification, webhook HMAC signatures, secret rotation grace periods, request signing, and MFA.
- [`Step7UnitTests.cs`](/tests/ArabicDiraco.UnitTests/Step7UnitTests.cs): Startup options validation, refresh token family replay attack defense, audit log and financial transaction immutability, dead-letter retry priority escalation, and feature flags.
- [`Step6UnitTests.cs`](/tests/ArabicDiraco.UnitTests/Step6UnitTests.cs): Monetization paywalls, creator tips, personalized recommendation scoring, and device handoff logic.
- [`Step5MediaScalingUnitTests.cs`](/tests/ArabicDiraco.UnitTests/Step5MediaScalingUnitTests.cs): Resumable chunk upload validation, audio transcoding, and manifest generation.
- [`Step4UnitTests.cs`](/tests/ArabicDiraco.UnitTests/Step4UnitTests.cs): Social reactions, threaded comments, and content tagging.
- [`MediaInfrastructureTests.cs`](/tests/ArabicDiraco.UnitTests/MediaInfrastructureTests.cs): Media storage quota policies, mime-type verification, and cleanup routines.
- [`DomainAndServiceTests.cs`](/tests/ArabicDiraco.UnitTests/DomainAndServiceTests.cs): Entity invariants and validation rules.
- [`CoreUnitTests.cs`](/tests/ArabicDiraco.UnitTests/CoreUnitTests.cs): Base entity auditing, password hashing, and result types.

### 8.2 Integration Tests (`tests/ArabicDiraco.IntegrationTests/`) — 83 Tests
- [`Step8IntegrationTests.cs`](/tests/ArabicDiraco.IntegrationTests/Step8IntegrationTests.cs): Complete OAuth 2.0 PKCE flow, API key headers, scope gating, rate limiting headers, webhook registration and test ping, sandbox reset, and creator export.
- [`Step7SecurityIntegrationTests.cs`](/tests/ArabicDiraco.IntegrationTests/Step7SecurityIntegrationTests.cs): Production security headers, correlation IDs, emergency session revocation, role-based authorization, and parameter bounding.
- [`Step6IntegrationTests.cs`](/tests/ArabicDiraco.IntegrationTests/Step6IntegrationTests.cs): Paywall enforcement, tip creation, home feed generation, and device handoff endpoints.
- [`MediaPlatformIntegrationTests.cs`](/tests/ArabicDiraco.IntegrationTests/MediaPlatformIntegrationTests.cs): Audio streaming with HTTP 206 Range requests, private media protection, and book downloads.
- [`PlatformDiscoveryIntegrationTests.cs`](/tests/ArabicDiraco.IntegrationTests/PlatformDiscoveryIntegrationTests.cs): Cross-domain search and trending feeds.
- [`ProductionMediaDeliveryIntegrationTests.cs`](/tests/ArabicDiraco.IntegrationTests/ProductionMediaDeliveryIntegrationTests.cs): Resumable chunk upload and manifest streaming.
- [`EndToEndIntegrationTests.cs`](/tests/ArabicDiraco.IntegrationTests/EndToEndIntegrationTests.cs): Complete user onboarding, article publishing, and comment workflows.
- [`CustomWebApplicationFactory.cs`](/tests/ArabicDiraco.IntegrationTests/CustomWebApplicationFactory.cs): Test harness bootstrapping in-memory database and isolated configuration.

---

## 9. Documentation Index (`docs/`)

The documentation suite provides operational, architectural, and developer references:

### 9.1 Platform & Architecture
- [`docs/architecture.md`](/docs/architecture.md): Modular monolith layers, Mermaid architecture diagrams, transactional outbox design.
- [`docs/production.md`](/docs/production.md): Production sizing, zero-downtime database migrations, disaster recovery checklist, and Kubernetes deployment YAML.
- [`docs/security.md`](/docs/security.md): Threat modeling, token replay defense, OWASP ASVS compliance matrix, and RBAC matrix.
- [`docs/data-flow.md`](/docs/data-flow.md): Sequence diagrams for API request lifecycle, media encoding pipeline, and transactional outbox.
- [`docs/api-inventory.md`](/docs/api-inventory.md): Complete catalog of all endpoints across Steps 2 through 7.

### 9.2 Developer API Platform (`docs/api/`)
- [`docs/api/authentication.md`](/docs/api/authentication.md): API Key and OAuth 2.0 PKCE authentication models.
- [`docs/api/oauth.md`](/docs/api/oauth.md): Full RFC 7636 Authorization Code with PKCE integration guide.
- [`docs/api/api-keys.md`](/docs/api/api-keys.md): Prefix routing, hash storage, and environment isolation.
- [`docs/api/scopes.md`](/docs/api/scopes.md): Granular scope reference matrix.
- [`docs/api/rate-limits.md`](/docs/api/rate-limits.md): Tier limits, headers, and 429 backoff handling.
- [`docs/api/webhooks.md`](/docs/api/webhooks.md): Webhook event schemas, HMAC-SHA256 signature verification, and SSRF restrictions.
- [`docs/api/pagination.md`](/docs/api/pagination.md): Page/pageSize and cursor pagination standards.
- [`docs/api/errors.md`](/docs/api/errors.md): RFC 7807 Problem Details and error codes catalog.
- [`docs/api/versioning.md`](/docs/api/versioning.md): URI versioning policy and deprecation headers.
- [`docs/api/sdk.md`](/docs/api/sdk.md): SDK installation and usage guides (TypeScript, Python, Swift, Kotlin).
- [`docs/api/security.md`](/docs/api/security.md): Request signatures, idempotency keys, and security best practices.
- [`docs/api/changelog.md`](/docs/api/changelog.md): API platform changelog.
- [`docs/api/examples/`](/docs/api/examples/): 6 implementation tutorials (`auth-login.md`, `oauth-pkce.md`, `api-keys.md`, `webhooks.md`, `status.md`, `creators-export.md`).

### 9.3 Production Incident Runbooks (`docs/runbooks/`)
1. [`api-failure.md`](/docs/runbooks/api-failure.md): API pod crash loops, memory leaks, and high latency.
2. [`database-failure.md`](/docs/runbooks/database-failure.md): PostgreSQL primary failover and replication lag.
3. [`redis-failure.md`](/docs/runbooks/redis-failure.md): Cache node unavailability and OOM handling.
4. [`storage-failure.md`](/docs/runbooks/storage-failure.md): S3 upload throttling and bucket outages.
5. [`worker-failure.md`](/docs/runbooks/worker-failure.md): Background encoding worker failures and dead-letter reclamation.
6. [`cdn-failure.md`](/docs/runbooks/cdn-failure.md): Edge cache misses, origin shielding, and SSL expiration.
7. [`payment-failure.md`](/docs/runbooks/payment-failure.md): Gateway timeouts and webhook reconciliation.
8. [`security-incident.md`](/docs/runbooks/security-incident.md): Credential stuffing, token replay response, and IP blocking.

---

## 10. Verification & Test Metrics Summary

```
Total Solution Test Suite: 170 Passed, 0 Failed, 0 Skipped (100% Success Rate)
├── ArabicDiraco.UnitTests:        87 Passed (11s)
└── ArabicDiraco.IntegrationTests: 83 Passed (41s)
```

---

## 11. Public Web Application (`apps/web/`)

The public web application for Arabic Diraco is built with **SvelteKit 2**, **Svelte 5**, and **TypeScript**, consuming the existing ASP.NET Core API via `@arabicdiraco/sdk`.

### 11.1 Key Architecture & Directories
- **`src/hooks.server.ts`**: Secure cookie session handling, token auto-refresh, request-scoped SDK injection, security headers.
- **`src/lib/stores/player.ts`**: Persistent global audio player store, playback controller, MediaSession API, 10s debounced telemetry.
- **`src/lib/stores/theme.ts`**: SSR cookie & localStorage theme synchronization (light, dark, system).
- **`src/lib/services/signalr.ts`**: Realtime connection manager for `/hubs/radio` and `/hubs/notifications`.
- **`src/lib/utils/format.ts`**: Utility helpers for media duration, timestamps, compact numbers, text truncation, and slugification.
- **`src/lib/components/`**: Reusable component architecture:
  - `navigation/`: `Header.svelte`, `MobileNav.svelte`
  - `media/`: `AudioPlayer.svelte`, `MediaCard.svelte`
  - `news/`: `ArticleCard.svelte`, `BreakingTicker.svelte`
  - `social/`: `LikeButton.svelte`, `SaveButton.svelte`, `FollowButton.svelte`, `ShareButton.svelte`, `CommentSection.svelte`
  - `common/`: `Button.svelte`, `EmptyState.svelte`, `ErrorState.svelte`, `SeoHead.svelte`, `Skeleton.svelte`
- **`src/routes/`**: Complete public platform routing:
  - Homepage: `/`
  - News Platform: `/news`, `/news/category/[category]`, `/news/[slug]`
  - Podcasts: `/podcasts`, `/podcasts/[slug]`, `/podcasts/[slug]/episodes/[episodeSlug]`
  - Audio & Music: `/audio`, `/audio/[slug]`
  - Radio: `/radio`, `/radio/[slug]`
  - Books & Reader: `/books`, `/books/[slug]`, `/books/[slug]/read/[chapter]`
  - Discovery & Search: `/discover`, `/search`
  - Creators: `/creators`, `/creators/[username]`
  - User Hub: `/profile`, `/saved`, `/playlists`, `/playlists/[id]`, `/notifications`, `/settings`
  - Authentication: `/login`, `/register`, `/forgot-password`, `/reset-password`, `/verify-email`, `/api/auth/logout`
  - SEO: `/sitemap.xml`
- **`tests/`**:
  - `unit/`: 26 Vitest unit tests covering `format.ts`, `playerStore.ts`, `themeStore.ts`, and `sdkClient.ts`.
  - `e2e/`: Playwright end-to-end tests covering `homepage.spec.ts`, `navigation.spec.ts`, and `auth-flow.spec.ts`.
- **Production Containerization**:
  - `Dockerfile`: Multi-stage Node 22 Alpine build running as non-root user `node`.
  - `.dockerignore` and `.env.example`.

