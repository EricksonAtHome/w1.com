# API Example: Public Status API

### Request
```http
GET /api/v1/status HTTP/1.1
Host: api.diraco.com
```

### Response
```http
HTTP/1.1 200 OK
Content-Type: application/json

{
  "status": "operational",
  "version": "1.0.0",
  "timestampUtc": "2026-09-12T17:35:00Z",
  "services": {
    "api": "operational",
    "auth": "operational",
    "content_delivery": "operational",
    "media_processing": "operational",
    "webhooks": "operational",
    "analytics": "operational"
  }
}
```
