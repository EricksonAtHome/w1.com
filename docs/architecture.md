# Arabic Diraco — System Architecture & Design Specification

## 1. Architectural Philosophy
Arabic Diraco is built as a highly structured, scalable **Modular Monolith** in .NET 9. This design balances bounded context isolation and fast local execution with minimal operational complexity, while maintaining clear separation of concerns that allows seamless extraction of microservices if scale demands.

```mermaid
graph TD
    Client[Web / Mobile / TV / 3rd Party Clients] -->|HTTPS / WSS| Api[ArabicDiraco.Api Layer]
    
    subgraph Modular Monolith Core
        Api -->|DTOs & Commands| App[ArabicDiraco.Application Layer]
        App -->|Entities & Rules| Domain[ArabicDiraco.Domain Layer]
        Infra[ArabicDiraco.Infrastructure Layer] -.->|Implements Interfaces| App
        Infra --> Domain
        Api --> Infra
    end

    subgraph Data & Persistence
        Infra -->|EF Core 9| Postgres[(PostgreSQL 16)]
        Infra -->|Caching & Locks| Redis[(Redis 7)]
        Infra -->|Multipart & S3| ObjectStorage[(Cloud Object Storage)]
    end

    subgraph Asynchronous Execution
        Api --> Worker1[MediaProcessingBackgroundWorker]
        Api --> Worker2[OutboxProcessingWorker]
        Api --> Worker3[PlatformEcosystemBackgroundWorker]
    end
```

---

## 2. Project Layers & Responsibilities

### `ArabicDiraco.Domain` (Core Business Rules & Models)
- **Zero External Dependencies**: Pure C# domain entities, enumerations, value objects, and domain events.
- **Entities**: `User`, `Article`, `Podcast`, `AudioTrack`, `RadioStation`, `Book`, `Media`, `MediaProcessingJob`, `OutboxMessage`, `AbuseEvent`, `AuditLog`, `FinancialTransaction`.
- **Enums**: `JobStatus` (`QUEUED`, `PROCESSING`, `COMPLETED`, `FAILED`, `DEAD_LETTER`, `RETRYABLE`), `JobPriority`, `ContentPublishStatus`, `UserRole`, `SubscriptionTier`.

### `ArabicDiraco.Application` (Orchestration & Business Logic)
- **Interfaces**: DB context abstraction (`IApplicationDbContext`), storage (`IStorageService`), media processing (`IMediaProcessor`), secret providers (`ISecretProvider`), feature flags (`IFeatureFlagService`).
- **Services**: `AuthService`, `MediaService`, `SearchService`, `RecommendationService`, `MonetizationService`, `SocialService`, `CreatorService`.
- **DTOs & Validation**: Strongly typed request/response contracts with input bounds and pagination constraints.

### `ArabicDiraco.Infrastructure` (Data Access & External Adapters)
- **Persistence**: `ArabicDiracoDbContext` with index configurations, connection pooling, and strict entity immutability guards for `AuditLog` and `FinancialTransaction`.
- **Media Pipeline**: `MediaProcessingJobService` with priority claiming, heartbeat tracking, stuck job reclamation, and exponential backoff retry.
- **Secret Providers**: `EnvironmentSecretProvider` with integration paths for AWS Secrets Manager, Azure Key Vault, and GCP Secret Manager.
- **Observability**: Custom OpenTelemetry metrics (`ArabicDiracoMetrics.Meter`) and distributed tracing (`ArabicDiracoMetrics.ActivitySource`).

### `ArabicDiraco.Api` (Presentation & HTTP Pipeline)
- **Controllers**: Versioned REST controllers (`/api/v1/...`) with tiered rate limiting.
- **SignalR Hubs**: `RadioHub`, `NotificationHub`, `MediaProcessingHub`.
- **Middlewares**: `CorrelationIdMiddleware`, `ExceptionHandlingMiddleware`, `SecurityHeadersMiddleware`, `MaintenanceModeMiddleware`.
- **Background Workers**: `MediaProcessingBackgroundWorker`, `OutboxProcessingWorker`, `ScheduledPublishingWorker`, `PlatformEcosystemBackgroundWorker`.

---

## 3. Media Processing Pipeline & State Machine

```mermaid
stateDiagram-v2
    [*] --> QUEUED: Media Uploaded
    QUEUED --> PROCESSING: Worker claims with Lease (Heartbeat active)
    PROCESSING --> COMPLETED: Transcoding & HLS packaging succeeded
    PROCESSING --> RETRYABLE: Transcode failed (Attempt < MaxRetries)
    RETRYABLE --> QUEUED: Backoff interval elapsed
    PROCESSING --> DEAD_LETTER: Attempt >= MaxRetries or Unrecoverable Error
    DEAD_LETTER --> QUEUED: Admin Manual Retry (/api/v1/admin/jobs/{id}/retry)
    COMPLETED --> [*]
```

- **Priority Queueing**: Jobs process in priority order: `CRITICAL` > `HIGH` > `NORMAL` > `LOW`.
- **Heartbeat & Zombie Reclamation**: Workers emit heartbeats every 10 seconds. Any job marked `PROCESSING` with no heartbeat for > 60 seconds is automatically reclaimed and requeued by the supervisor.
- **Graceful Shutdown**: On `SIGTERM` or container stop, active workers release current in-flight jobs back to `QUEUED` so other replicas immediately pick them up.

---

## 4. Transactional Outbox Pattern

To prevent dual-write anomalies between relational data and message publishing:
1. Business operations write domain entities AND an `OutboxMessage` inside a single atomic database transaction.
2. The `OutboxProcessingWorker` polls pending outbox records ordered by priority and creation time.
3. Upon successful dispatch (e.g. event notification, webhook, analytics log), the outbox message is marked `PROCESSED`.
4. If dispatch fails, exponential backoff is applied with dead-letter transition on exhaustion.
