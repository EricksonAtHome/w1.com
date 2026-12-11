# API Versioning & Deprecation Policy

## Versioning Model
Arabic Diraco uses URL-path versioning:
- Current stable version: `/api/v1/`
- Future major revisions: `/api/v2/`

## Deprecation Headers
When an endpoint or schema is marked for deprecation, the server emits standard RFC headers:
- `Deprecation: true`
- `Sunset: <RFC1123-Date>` (e.g. `Sun, 01 Nov 2026 00:00:00 GMT`)
- `Link: <https://diraco.com/docs/api/migration>; rel="sunset"`

Endpoints are guaranteed at least 180 days notice before decommissioning.
