# API Key Management & Zero-Downtime Rotation

## Generating API Keys
Developers can create API keys scoped to specific permissions in either Sandbox or Production environments.

```http
POST /api/v1/developers/me/apps/{id}/keys HTTP/1.1
Authorization: Bearer <jwt>
Content-Type: application/json

{
  "name": "Production Ingestion Worker",
  "environment": "Production",
  "scopes": "news:read,podcasts:read,audio:read"
}
```

**Response:**
```json
{
  "apiKey": {
    "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "keyPrefix": "arabicdiraco_live_a1b2",
    "name": "Production Ingestion Worker",
    "environment": "PRODUCTION",
    "status": "ACTIVE",
    "scopes": "news:read,podcasts:read,audio:read",
    "createdAtUtc": "2026-09-12T17:00:00Z"
  },
  "plainTextApiKey": "arabicdiraco_live_a1b2c3d4e5f678901234567890abcdef"
}
```
> [!IMPORTANT]
> The `plainTextApiKey` is only displayed once upon creation. Arabic Diraco stores only a cryptographically secure one-way hash (`SHA-256`).

## Zero-Downtime Key Rotation
To rotate an API key without service interruption:
1. **Create New Key**: Generate a new API key via `POST /api/v1/developers/me/apps/{id}/keys`.
2. **Deploy Configuration**: Update your external services to use the new API key.
3. **Verify Traffic**: Verify incoming requests in `/api/v1/developers/me/analytics`.
4. **Revoke Old Key**: Safely delete the previous key via `DELETE /api/v1/developers/me/apps/{id}/keys/{oldKeyId}`.
