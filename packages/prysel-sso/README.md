# @prysel/sso

Prysel SSO SDK for Next.js, Node.js, and other applications.

## Installation

```bash
npm install @prysel/sso
```

Or copy `packages/prysel-sso` from this repository.

## Quick Start (Next.js App Router)

### 1. Configure environment variables

```env
PRYSEL_APP_ID=demo-nextjs-app
PRYSEL_CLIENT_SECRET=demo-secret-change-in-production
PRYSEL_AUTH_URL=http://localhost:4200
PRYSEL_REDIRECT_URI=http://localhost:3001/api/auth/callback
```

### 2. Login route (`app/api/auth/login/route.ts`)

```typescript
import { PryselSSO } from '@prysel/sso';
import { NextResponse } from 'next/server';

const prysel = new PryselSSO({
  appId: process.env.PRYSEL_APP_ID!,
  clientSecret: process.env.PRYSEL_CLIENT_SECRET!,
  authBaseUrl: process.env.PRYSEL_AUTH_URL!,
  redirectUri: process.env.PRYSEL_REDIRECT_URI!,
});

export async function GET() {
  const { url } = await prysel.createAuthorizeUrl();
  return NextResponse.redirect(url);
}
```

### 3. Callback route (`app/api/auth/callback/route.ts`)

```typescript
import { PryselSSO } from '@prysel/sso';
import { NextRequest, NextResponse } from 'next/server';

const prysel = new PryselSSO({
  appId: process.env.PRYSEL_APP_ID!,
  clientSecret: process.env.PRYSEL_CLIENT_SECRET!,
  authBaseUrl: process.env.PRYSEL_AUTH_URL!,
  redirectUri: process.env.PRYSEL_REDIRECT_URI!,
});

export async function GET(request: NextRequest) {
  const { code, error } = PryselSSO.parseCallback(request.url);

  if (error || !code) {
    return NextResponse.redirect(new URL('/login?error=access_denied', request.url));
  }

  const { user } = await prysel.exchangeCode(code);

  // Store user in session/cookie — example uses redirect with query (use secure session in production)
  const response = NextResponse.redirect(new URL('/dashboard', request.url));
  response.cookies.set('prysel_user', JSON.stringify(user), { httpOnly: true, secure: true });
  return response;
}
```

## SSO Flow

```
Your App                    Prysel Auth                    User
   |                            |                            |
   |-- POST /api/sso/sessions ->|                            |
   |<- authorize_url -----------|                            |
   |-- redirect to /company/{appId}/{token} ----------------->|
   |                            |<-- login (if needed) -------|
   |                            |<-- approve/decline ---------|
   |<- redirect with ?code=xxx -|                            |
   |-- POST /api/sso/token ---->|                            |
   |<- { user: { name, email, picture } }                     |
```

## User Data Returned

After successful authorization, `exchangeCode()` returns:

```json
{
  "user": {
    "id": "uuid",
    "email": "user@example.com",
    "emailVerified": true,
    "name": "John Doe",
    "username": "johndoe",
    "picture": "https://...",
    "mobile": "01700000000"
  },
  "scopes": "profile email phone"
}
```

Ask for `role` in `scopes` when the app also needs the account role (`admin`, `editor`, or `user`).

Copy-paste starters live in `examples/nextjs` and `examples/node-callback.mjs`.

## Server-side apps: PKCE, state, sessions and logout

For a website with its own server (SvelteKit, Next.js, Express …), use the SDK only on the server:

```typescript
import { PryselSSO, PryselSSOError } from '@prysel/sso';

const sso = new PryselSSO({
  appId: process.env.PRYSEL_APP_ID!,
  clientSecret: process.env.PRYSEL_CLIENT_SECRET!,   // server-side only
  authBaseUrl: 'https://auth.diraco.com',
  apiBaseUrl: 'https://api.auth.diraco.com',         // when the API is served apart from the site
  redirectUri: 'https://diraco.com/auth/callback',
  scopes: 'profile email role',
});

// Login: keep state and verifier in short-lived HttpOnly cookies
const state = PryselSSO.createState();
const { codeVerifier, codeChallenge } = await PryselSSO.createPkcePair();
const { url } = await sso.createAuthorizeUrl(state, { codeChallenge });

// Callback: compare state with the cookie, then
const { user } = await sso.exchangeCode(code, codeVerifier);

// Re-check a signed-in user now and then (account changes, revoked access, disabled accounts)
try {
  const { user: current } = await sso.getUser(user.id);
} catch (error) {
  if (error instanceof PryselSSOError && error.isAccessRevoked) {
    // end the local session
  }
}

// Central logout: end the local session, then send the browser here
const logoutUrl = sso.createLogoutUrl('https://diraco.com/');
```

| Method | Purpose |
|--------|---------|
| `createAuthorizeUrl(state?, { codeChallenge? })` | Starts sign-in; returns the URL on the auth site |
| `exchangeCode(code, codeVerifier?)` | Turns the callback code into the user (the code works once, for 5 minutes) |
| `getUser(userId)` | Current user data, limited to the granted scopes; throws `PryselSSOError` with `isAccessRevoked` when access ended |
| `createLogoutUrl(returnTo)` | Signs the user out of the auth site, then returns to `returnTo` (same host as a registered callback) |
| `createAccountUrl()` | The account page on the auth site |
| `PryselSSO.createState()` / `PryselSSO.createPkcePair()` | Random state and an S256 PKCE pair |

Errors are `PryselSSOError` with the HTTP `status` (0 when the auth service could not be reached) and the API's error `code`.

### Register an app

```bash
cd backend
npm run register-app -- --id diraco-web --name "DIRACO" --company "DIRACO" \
  --callback https://diraco.com/auth/callback --callback http://localhost:3000/auth/callback
```

The client secret is printed once; only its hash is stored. `--rotate-secret` issues a new one.

## Authorization URL Pattern

```
https://auth.prysel.com/company/{appId}/{token}
```

Users see the app name, logo, and approve/decline buttons before data is shared.
