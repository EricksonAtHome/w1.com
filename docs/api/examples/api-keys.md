# API Example: Server API Key Invocations

### Request
```http
GET /api/v1/news HTTP/1.1
Host: api.diraco.com
X-API-Key: arabicdiraco_live_prod_key_1234567890abcdef
```

### Response
```http
HTTP/1.1 200 OK
Content-Type: application/json
X-RateLimit-Limit: 300
X-RateLimit-Remaining: 299
X-RateLimit-Reset: 1789238460

{
  "total": 1,
  "page": 1,
  "pageSize": 20,
  "items": [
    {
      "id": "e939a3f2-cbe8-4bf6-905e-f0022424b94c",
      "title": "Global Tech Summit 2026 Launches in Amsterdam",
      "slug": "global-tech-summit-2026-launches-in-amsterdam",
      "status": "Published"
    }
  ]
}
```
