# OAuth 2.0 & PKCE Implementation Guide

Arabic Diraco implements standard **RFC 6749** and **RFC 7636 (PKCE)**. The insecure Implicit Grant flow is strictly disabled.

## Supported Flows

### 1. Authorization Code with PKCE (Public & Mobile Clients)
For SPAs, iOS, Android, and Desktop clients that cannot safely store a client secret.

#### Step 1: Generate PKCE Parameters
```javascript
// Generate a high-entropy cryptographic random code_verifier (43-128 chars)
const codeVerifier = generateRandomString(64);

// Compute SHA-256 hash and Base64URL-encode to produce code_challenge
const codeChallenge = base64Url(sha256(codeVerifier));
```

#### Step 2: Redirect User to Authorization Endpoint
```http
GET /oauth/authorize?response_type=code
  &client_id=arabicdiraco_app_my_client
  &redirect_uri=https%3A%2F%2Fmyapp.example.com%2Fcallback
  &scope=news%3Aread%20podcasts%3Aread%20playlists%3Awrite
  &state=xyzState123
  &code_challenge=E9Melhoa2OwvFrGMTJguCH5rtx642N-qpAOmLHr48-g
  &code_challenge_method=S256
```

#### Step 3: Exchange Authorization Code for Tokens
```http
POST /oauth/token HTTP/1.1
Host: api.diraco.com
Content-Type: application/x-www-form-urlencoded

grant_type=authorization_code
  &client_id=arabicdiraco_app_my_client
  &code=arabicdiraco_code_abc123456
  &redirect_uri=https%3A%2F%2Fmyapp.example.com%2Fcallback
  &code_verifier=E9Melhoa2OwvFrGMTJguCH5rtx642N...
```

**Response:**
```json
{
  "access_token": "eyJhbGciOiJIUzI1Ni...",
  "token_type": "Bearer",
  "expires_in": 900,
  "refresh_token": "arabicdiraco_rt_7890abcdef...",
  "scope": "news:read podcasts:read playlists:write"
}
```

### 2. Refresh Token Rotation & Reuse Defense
Refresh tokens automatically rotate on each use. If an old, already-revoked refresh token is replayed (indicating credential interception), the platform detects the breach, revokes **all active tokens** for that application/user session, and triggers a security alert.

### 3. Token Revocation (RFC 7009)
```http
POST /oauth/revoke HTTP/1.1
Host: api.diraco.com
Content-Type: application/x-www-form-urlencoded

token=arabicdiraco_rt_7890abcdef&token_type_hint=refresh_token
```
