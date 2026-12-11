# API Error Reference

Arabic Diraco returns uniform, machine-readable JSON error payloads:

```json
{
  "success": false,
  "error": {
    "code": "RESOURCE_NOT_FOUND",
    "message": "The requested entity was not found."
  },
  "requestId": "9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d"
}
```

## Standard Error Codes
| HTTP Status | Error Code | Description |
|---|---|---|
| 400 | `VALIDATION_ERROR` | Request payload failed field-level validation |
| 401 | `UNAUTHORIZED` | Invalid or missing authentication credentials |
| 403 | `INSUFFICIENT_SCOPE` | Credential lacks the required permission scope |
| 404 | `RESOURCE_NOT_FOUND` | Requested entity does not exist |
| 409 | `RESOURCE_CONFLICT` | Entity with this key/slug already exists |
| 429 | `RATE_LIMIT_EXCEEDED` | Request rate limit exceeded |
| 503 | `SERVICE_MAINTENANCE` | System in scheduled read-only maintenance mode |
| 500 | `INTERNAL_ERROR` | An unexpected server error occurred |
