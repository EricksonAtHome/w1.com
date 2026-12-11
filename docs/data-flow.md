# Arabic Diraco — Data Flow & Request Lifecycles

## 1. HTTP Request Lifecycle

```mermaid
sequenceDiagram
    autonumber
    actor Client as Client App
    participant CID as CorrelationIdMiddleware
    participant EX as ExceptionHandlingMiddleware
    participant SEC as SecurityHeadersMiddleware
    participant MAINT as MaintenanceModeMiddleware
    participant RATE as RateLimiter
    participant AUTH as Authentication / Authorization
    participant CTRL as API Controller
    participant SVC as Application Service
    participant DB as ArabicDiracoDbContext / Database

    Client->>CID: HTTP Request (Optional X-Request-ID)
    CID->>CID: Generate or attach CorrelationId to HttpContext & LogContext
    CID->>EX: Invoke
    EX->>SEC: Invoke
    SEC->>SEC: Apply CSP, X-Frame, HSTS headers
    SEC->>MAINT: Invoke
    alt Maintenance Mode Active (Non-Admin Write)
        MAINT-->>Client: 503 Service Unavailable (SERVICE_MAINTENANCE)
    else Normal Operation
        MAINT->>RATE: Invoke
        alt Rate Limit Exceeded
            RATE-->>Client: 429 Too Many Requests
        else Rate Limit OK
            RATE->>AUTH: Invoke
            alt Unauthorized / Forbidden
                AUTH-->>Client: 401 Unauthorized / 403 Forbidden
            else Authorized
                AUTH->>CTRL: Dispatch Action
                CTRL->>SVC: Execute Business Command
                SVC->>DB: Read / Write with Atomic Transaction
                DB-->>SVC: Entities persisted
                SVC-->>CTRL: Result<T> DTO
                CTRL-->>Client: 200 OK (with X-Request-ID header)
            end
        end
    end
```

---

## 2. Media Upload & Processing Pipeline Flow

```mermaid
sequenceDiagram
    autonumber
    actor Creator as Creator / Client
    participant API as UploadsController
    participant VAL as UploadValidationService
    participant STOR as StorageService (S3 / GCS)
    participant JOB as MediaProcessingJobService
    participant DB as ArabicDiracoDbContext
    participant WORKER as MediaProcessingBackgroundWorker
    participant PROC as MediaProcessor (FFmpeg / HLS)
    participant HUB as MediaProcessingHub (SignalR)

    Creator->>API: POST /api/v1/uploads/audio (multipart file)
    API->>VAL: Validate file size, extension, MIME type
    VAL-->>API: Validated
    API->>STOR: Upload raw source file to storage
    STOR-->>API: Source storage key / URL
    API->>JOB: CreateJobAsync(mediaId, Priority.NORMAL)
    JOB->>DB: Insert MediaProcessingJob (Status = QUEUED)
    DB-->>API: Job created
    API-->>Creator: 202 Accepted { mediaId, jobId, status: "QUEUED" }

    loop Worker Polling Interval (every 5-10s)
        WORKER->>JOB: ClaimNextJobAsync(workerId, leaseDuration)
        JOB->>DB: Atomic select & update Status = PROCESSING, Heartbeat = Now
        DB-->>WORKER: Job claimed
        
        par Heartbeat Loop
            loop every 10s while processing
                WORKER->>JOB: UpdateHeartbeatAsync(jobId)
            end
        and Transcoding
            WORKER->>PROC: TranscodeToHlsAsync(sourceUrl, outputDir)
            PROC-->>WORKER: Transcoding complete (HLS manifest + .ts segments)
        end

        alt Processing Succeeded
            WORKER->>STOR: Upload HLS playlist & segments
            WORKER->>JOB: CompleteJobAsync(jobId, streamingUrl)
            WORKER->>HUB: NotifyClientsAsync("MediaReady", mediaId)
        else Processing Failed
            alt Attempt < MaxRetries
                WORKER->>JOB: FailJobAsync(jobId, retryable: true)
                Note over JOB: Status set to RETRYABLE, NextRetryAtUtc = Now + ExponentialBackoff
            else Attempt >= MaxRetries
                WORKER->>JOB: FailJobAsync(jobId, retryable: false)
                Note over JOB: Status set to DEAD_LETTER for manual admin intervention
            end
        end
    end
```

---

## 3. Transactional Outbox & Event Propagation Flow

To guarantee at-least-once message delivery without distributed 2PC transactions:

1. **Transactional Insertion**:
   ```sql
   BEGIN TRANSACTION;
   INSERT INTO "Articles" (...) VALUES (...);
   INSERT INTO "OutboxMessages" ("Id", "EventType", "PayloadJson", "Status", "Priority", "CreatedAtUtc")
   VALUES ('...', 'ArticlePublished', '{...}', 'Pending', 1, NOW());
   COMMIT;
   ```
2. **Background Dispatch**:
   - `OutboxProcessingWorker` queries up to 50 `Pending` or `FailedRetryable` messages ordered by `Priority` DESC, `CreatedAtUtc` ASC.
   - Dispatches event to SignalR subscribers, external webhooks, or event brokers.
   - On success: marks message `Processed` with `ProcessedAtUtc = DateTime.UtcNow`.
   - On failure: increments `RetryCount`, schedules exponential retry up to 5 attempts, then marks `DeadLetter`.
