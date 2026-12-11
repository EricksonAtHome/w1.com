# Arabic Diraco API Platform Changelog

## [1.0.0] - Step 8 Release
### Added
- **Developer Platform**: Developer accounts, application registration, and audit logs.
- **Client Credentials & Secrets**: Secure SHA-256 hashed storage, zero-downtime rotation with 7-day grace period.
- **API Keys**: Server-to-server authentication with prefix routing (`arabicdiraco_live_`, `arabicdiraco_test_`) and fine-grained scopes.
- **OAuth 2.0 with PKCE**: Authorization Code flow, S256 challenge validation, token refresh with reuse detection, and token revocation.
- **Webhook Delivery Engine**: Asynchronous outbox worker, HMAC-SHA256 signing (`X-ArabicDiraco-Signature`), exponential backoff retries, and strict SSRF blocking.
- **Rate-Limit Tiers**: Free, Pro, Partner, and Internal rate tiers with real-time response headers.
- **SDKs**: Official TypeScript and Python SDKs, Swift and Kotlin packages.
- **Sandbox Environment**: Strict environment isolation preventing cross-environment credential abuse.
- **Creator Export**: Metadata and content portfolio export endpoint (`GET /api/v1/creators/me/export`).
- **Platform Status**: High-level machine-readable availability endpoint (`GET /api/v1/status`).
