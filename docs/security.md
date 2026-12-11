# Arabic Diraco — Security Architecture & Threat Model

## 1. Executive Summary & Security Posture
The Arabic Diraco platform enforces defense-in-depth across authentication, authorization, data protection, network boundaries, input validation, and audit immutability. The architecture adheres to OWASP Top 10 and OWASP ASVS (Application Security Verification Standard) guidelines.

---

## 2. Threat Model & Mitigations

| Threat Vector | Potential Impact | Implemented Defense & Safeguard |
|---------------|------------------|----------------------------------|
| **Brute Force / Credential Stuffing** | Account takeover | Fixed-window rate limiting on `/api/v1/auth/*` (10 requests/min/IP), PBKDF2 with HMAC-SHA256 password hashing (100,000 iterations), account lockout upon consecutive failures. |
| **Token Theft / Replay Attacks** | Unauthorized session access | Refresh token rotation with **token family reuse detection**. Submitting an already revoked token triggers immediate revocation of all user sessions and logs a critical security incident. |
| **Broken Object-Level Auth (IDOR)** | Horizontal privilege escalation | Multi-tenant ownership checks in application services verifying `entity.AuthorId == currentUserId` or `IsInRole("Admin")`. |
| **Tampering with Audit Logs / Ledgers** | Fraud & unprovable actions | Strict EF Core `ChangeTracker` interceptor in `ArabicDiracoDbContext.SaveChangesAsync` that throws `InvalidOperationException` if any `AuditLog` or `FinancialTransaction` is modified or deleted. |
| **Denial of Service (DoS / Resource Exhaustion)** | Service degradation | Tiered rate limiting across endpoints (`auth`, `uploads`, `comments`, `search`, `public`, `admin`), bounded query string limits (max 200 chars), and strict pagination ceilings (max 100 items). |
| **Path Traversal & Unsafe Media Uploads** | Remote code execution | Whitelist-based file extension verification (`.mp3`, `.wav`, `.m4a`, etc.), MIME sniffing validation, cryptographic filename generation (GUIDv4), and storage outside web root. |
| **Sensitive Data Exposure** | Credential leak in logs/responses | Sensitive properties (`Password`, `Secret`, `ApiKey`) omitted from DTO contracts, JWT payload minimal (User ID, Email, Role only), Serilog masking on sensitive fields. |
| **Container Breakout** | Host node compromise | Non-root container runtime (`USER app` / UID 1654), `security_opt: [no-new-privileges:true]`, read-only core binaries. |

---

## 3. Authentication & Session Architecture

### JWT Token Lifecycles
- **Access Tokens**:
  - Format: Cryptographically signed JWT (HMAC-SHA256, minimum 256-bit secret).
  - Lifetime: 15 minutes (short-lived to minimize blast radius).
  - Claims: `sub` (User ID), `email`, `role`, `jti` (Token ID), `iat`, `exp`. No personal identifiable information (PII) or secrets.
- **Refresh Tokens**:
  - Cryptographically secure 64-byte random strings stored in PostgreSQL with IP and User-Agent tracking.
  - Expiry: 30 days. Single-use rotation: exchanging a refresh token invalidates it and issues a new pair linked via `ReplacedByToken`.
  - **Emergency Revocation**: `POST /api/v1/users/me/security/revoke-all` revokes all active refresh tokens and invalidates all client sessions.

---

## 4. Role-Based & Policy-Based Access Control

The platform defines granular roles with strict hierarchical permissions:

- `Subscriber` / `User`: Read published content, manage personal library, stream audio, post comments, purchase pay-per-view.
- `Creator` / `Journalist`: Upload media, create draft articles/podcasts, view own analytics and payout reports.
- `Editor`: Review submitted content, schedule publications, feature content on home feed.
- `Moderator`: Moderate comments, review abuse reports, ban abusive users.
- `Admin`: Manage users, configure platform parameters, inspect queues, retry dead-letter jobs.
- `SuperAdmin`: Manage financial ledgers, configure payment gateway credentials, override maintenance mode.

---

## 5. Security Headers
All HTTP responses include security headers enforced by `SecurityHeadersMiddleware`:
- `X-Content-Type-Options: nosniff`
- `X-Frame-Options: DENY`
- `X-XSS-Protection: 1; mode=block`
- `Referrer-Policy: strict-origin-when-cross-origin`
- `Content-Security-Policy: default-src 'self'; frame-ancestors 'none';`
- `Permissions-Policy: geolocation=(), camera=(), microphone=()`
