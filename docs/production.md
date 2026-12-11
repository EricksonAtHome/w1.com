# Arabic Diraco — Production Deployment & Operations Guide

## 1. Overview & High-Availability Architecture
Arabic Diraco is a cloud-native, high-performance content platform designed to serve millions of global requests across web, mobile, smart TV, and third-party API clients. The platform operates as a modular monolith running .NET 9 ASP.NET Core with asynchronous background workers, an event outbox pattern, and distributed caching.

```
                   ┌──────────────────────────────────────┐
                   │    Cloudflare / Edge CDN + WAF       │
                   └──────────────────┬───────────────────┘
                                      │ HTTPS / SSL Termination
                   ┌──────────────────▼───────────────────┐
                   │    NGINX / Cloud Load Balancer       │
                   └──────┬────────────────────────┬──────┘
                          │                        │
             ┌────────────▼─────────┐    ┌─────────▼────────────┐
             │  Arabic Diraco API Instance 1   │    │  Arabic Diraco API Instance 2   │
             │  (ASP.NET Core 9.0)  │    │  (ASP.NET Core 9.0)  │
             └──────┬──────┬────────┘    └────────┬──────┬──────┘
                    │      │                      │      │
          ┌─────────┘      └──────────┐ ┌─────────┘      │
          ▼                           ▼ ▼                ▼
┌──────────────────┐        ┌──────────────────┐   ┌──────────────────┐
│ PostgreSQL 16 HA │        │  Redis 7 Cluster │   │ S3 / GCS Storage │
│ (Read/Write Prim)│        │ (Cache/Limiter)  │   │ (Media & HLS)    │
└──────────────────┘        └──────────────────┘   └──────────────────┘
```

---

## 2. Infrastructure & Sizing Recommendations

### Compute Profiles

| Tier | API Instances | vCPU / RAM per Node | DB Specifications | Redis Specifications | Expected Traffic |
|------|---------------|---------------------|-------------------|----------------------|------------------|
| **Staging** | 2 Nodes | 2 vCPU / 4 GB RAM | 2 vCPU / 8 GB RAM (SSD) | 2 GB Memory | Up to 200 req/sec |
| **Production (Base)** | 4 Nodes (Autoscale 4-12) | 4 vCPU / 8 GB RAM | 8 vCPU / 32 GB RAM (IOPS 3000+) | 8 GB Master-Replica | Up to 3,500 req/sec |
| **High Traffic Surge** | 12-24 Nodes | 8 vCPU / 16 GB RAM | 16 vCPU / 64 GB RAM (Dedicated) | 16 GB Clustered | 15,000+ req/sec |

---

## 3. Environment Configuration & Secret Management

Configuration is loaded hierarchically:
1. `appsettings.json` (Defaults)
2. `appsettings.{Environment}.json` (Environment specifics)
3. Environment variables / Cloud Secret Provider (AWS Secrets Manager, Azure Key Vault, GCP Secret Manager)

### Required Environment Variables

```bash
# ASP.NET Core Runtime
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://+:5000
DOTNET_EnableDiagnostics=0

# Database
ConnectionStrings__DefaultConnection="Host=db.prod.internal;Port=5432;Database=arabicdiraco_production;Username=arabicdiraco_app;Password=<STRONG_DB_SECRET>;SslMode=Require;"
DatabaseOptions__CommandTimeoutSeconds=30
DatabaseOptions__EnableSensitiveDataLogging=false

# Caching & Distributed Locks
ConnectionStrings__Redis="redis.prod.internal:6379,password=<REDIS_AUTH_SECRET>,ssl=true,abortConnect=false"

# JWT Authentication
Jwt__Secret="<MIN_32_CHAR_CRYPTOGRAPHIC_SECRET_KEY>"
Jwt__Issuer="https://diraco.com"
Jwt__Audience="https://diraco.com"
Jwt__AccessTokenMinutes=15
Jwt__RefreshTokenDays=30

# Cloud Object Storage
Storage__Provider="S3" # or "GCS", "AzureBlob", "Local"
Storage__Bucket="arabicdiraco-media-production"
Storage__Region="us-east-1"
Storage__AccessKey="<CLOUD_STORAGE_KEY>"
Storage__SecretKey="<CLOUD_STORAGE_SECRET>"

# Content Delivery Network
Cdn__BaseUrl="https://cdn.diraco.com"
Cdn__SignedUrlKey="<CDN_SIGNING_KEY>"

# External Payment Gateways
PaymentOptions__StripeSecretKey="sk_live_..."
PaymentOptions__StripeWebhookSecret="whsec_..."
```

---

## 4. Zero-Downtime Deployment Strategy (Blue-Green / Rolling)

### Kubernetes Rolling Update Deployment Spec
```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: arabicdiraco-api
  namespace: production
spec:
  replicas: 4
  strategy:
    type: RollingUpdate
    rollingUpdate:
      maxSurge: 25%
      maxUnavailable: 0
  selector:
    matchLabels:
      app: arabicdiraco-api
  template:
    metadata:
      labels:
        app: arabicdiraco-api
    spec:
      containers:
      - name: arabicdiraco-api
        image: arabicdiraco-api:latest
        ports:
        - containerPort: 5000
        livenessProbe:
          httpGet:
            path: /health/live
            port: 5000
          initialDelaySeconds: 15
          periodSeconds: 10
          failureThreshold: 3
        readinessProbe:
          httpGet:
            path: /health/ready
            port: 5000
          initialDelaySeconds: 10
          periodSeconds: 5
          failureThreshold: 2
        resources:
          requests:
            cpu: "1000m"
            memory: "2Gi"
          limits:
            cpu: "4000m"
            memory: "8Gi"
        securityContext:
          runAsNonRoot: true
          runAsUser: 1654
          allowPrivilegeEscalation: false
```

---

## 5. Database Migrations & Versioning
- **Policy**: NEVER run destructive automated schema changes inside container initialization in production.
- **Workflow**:
  1. Generate migration bundle: `dotnet ef migrations bundle --configuration Release`
  2. Execute migration as a pre-deployment CI step or Kubernetes `Job`:
     ```bash
     ./bundle --connection "$DATABASE_CONNECTION_STRING"
     ```
  3. Ensure all migrations are backward compatible (expand-contract pattern) so older API replicas continue operating during the transition.

---

## 6. Backup, Recovery & Disaster Recovery (DR)
- **PostgreSQL**:
  - Continuous WAL (Write-Ahead Logging) archiving to S3/GCS with Point-In-Time-Recovery (PITR) up to 35 days.
  - Daily full physical backup snapshot taken at 02:00 UTC.
  - Recovery Time Objective (RTO): < 30 minutes.
  - Recovery Point Objective (RPO): < 5 minutes.
- **Object Storage**:
  - Cross-region replication enabled on `arabicdiraco-media-production`.
  - Object versioning enabled to protect against accidental deletion.

---

## 7. Production Readiness Checklist

- [x] Fail-fast configuration validator active on startup (`ConfigurationValidator`)
- [x] Non-root container execution (`USER app` / UID 1654)
- [x] Correlation ID propagation (`X-Request-ID`) on all responses and traces
- [x] Tiered rate limiting active on sensitive endpoints (`auth`, `uploads`, `comments`, `search`, `admin`)
- [x] Token family rotation and replay attack detection active
- [x] Immutable financial transactions and audit logs enforced at EF Core layer
- [x] Liveness (`/health/live`) and Readiness (`/health/ready`) probes operational
- [x] Outbox pattern and media processing background workers with dead-letter queueing and heartbeat monitoring
