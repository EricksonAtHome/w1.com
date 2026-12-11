# API Example: OAuth 2.0 PKCE Flow

### 1. Token Exchange
```http
POST /oauth/token HTTP/1.1
Host: api.diraco.com
Content-Type: application/x-www-form-urlencoded

grant_type=authorization_code
  &client_id=arabicdiraco_app_acme_test_client
  &code=arabicdiraco_code_789456123abcdef
  &redirect_uri=https%3A%2F%2Fsandbox.acme-media.example.com%2Foauth%2Fcallback
  &code_verifier=dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk
```

### Response
```http
HTTP/1.1 200 OK
Content-Type: application/json

{
  "access_token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "token_type": "Bearer",
  "expires_in": 900,
  "refresh_token": "arabicdiraco_rt_abcdef1234567890",
  "scope": "news:read podcasts:read audio:read"
}
```
