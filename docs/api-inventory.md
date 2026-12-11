# Arabic Diraco — Complete API Inventory (Steps 2–7)

All endpoints adhere to `/api/v1/` prefix unless designated as root infrastructure probes.

---

## 1. System & Health Probes

| Method | Route | Auth | Rate Limit | Description |
|---|---|---|---|---|
| `GET` | `/health` | Anonymous | None | Basic service liveness check |
| `GET` | `/health/live` | Anonymous | None | Kubernetes liveness probe (checks process responsiveness) |
| `GET` | `/health/ready` | Anonymous | None | Kubernetes readiness probe (checks DB connectivity & storage) |
| `GET` | `/swagger` | Anonymous | None | Interactive OpenAPI v3 documentation |

---

## 2. Authentication & Identity Management

| Method | Route | Auth | Rate Limit | Description |
|---|---|---|---|---|
| `POST` | `/api/v1/auth/register` | Anonymous | `auth` (10/min) | Register a new user account |
| `POST` | `/api/v1/auth/login` | Anonymous | `auth` (10/min) | Authenticate user; returns JWT access and refresh tokens |
| `POST` | `/api/v1/auth/refresh-token` | Anonymous | `auth` (10/min) | Rotate refresh token with token reuse detection |
| `POST` | `/api/v1/auth/logout` | Authorized | `auth` (10/min) | Revoke current refresh token session |
| `GET` | `/api/v1/users/me` | Authorized | `global` (100/min) | Retrieve current authenticated user profile |
| `PUT` | `/api/v1/users/me` | Authorized | `global` (100/min) | Update user profile details |
| `POST` | `/api/v1/users/me/security/revoke-all` | Authorized | `auth` (10/min) | Security emergency: invalidate all active refresh tokens |

---

## 3. Discovery, Search & Recommendations

| Method | Route | Auth | Rate Limit | Description |
|---|---|---|---|---|
| `GET` | `/api/v1/home` | Optional | `public` (300/min) | Unified 11-section personalized home feed |
| `GET` | `/api/v1/search` | Anonymous | `search` (60/min) | Unified search across news, podcasts, audio, books, radio |
| `GET` | `/api/v1/categories` | Anonymous | `public` (300/min) | List all content categories |
| `GET` | `/api/v1/tags` | Anonymous | `public` (300/min) | List active discovery tags |
| `GET` | `/api/v1/recommendations/for-you` | Authorized | `global` (100/min) | Algorithmically generated personalized recommendations |
| `GET` | `/api/v1/recommendations/trending` | Anonymous | `public` (300/min) | Platform trending content |

---

## 4. News & Articles

| Method | Route | Auth | Rate Limit | Description |
|---|---|---|---|---|
| `GET` | `/api/v1/news` | Anonymous | `public` (300/min) | Published news articles feed |
| `GET` | `/api/v1/news/top` | Anonymous | `public` (300/min) | Top breaking editorial news |
| `GET` | `/api/v1/news/{id}` | Anonymous | `public` (300/min) | Full article content & metadata |
| `POST` | `/api/v1/news` | `Creator` | `global` (100/min) | Create a draft article |
| `PUT` | `/api/v1/news/{id}` | `Creator` (Owner) | `global` (100/min) | Update draft article |
| `POST` | `/api/v1/news/{id}/publish` | `Editor` | `admin` (30/min) | Publish or schedule article |

---

## 5. Podcasts & Episodes

| Method | Route | Auth | Rate Limit | Description |
|---|---|---|---|---|
| `GET` | `/api/v1/podcasts` | Anonymous | `public` (300/min) | List all podcasts |
| `GET` | `/api/v1/podcasts/{id}` | Anonymous | `public` (300/min) | Podcast series details & episode catalog |
| `GET` | `/api/v1/podcasts/{id}/rss` | Anonymous | `public` (300/min) | Valid Apple iTunes RSS 2.0 podcast feed |
| `POST` | `/api/v1/podcasts` | `Creator` | `global` (100/min) | Create podcast channel |
| `POST` | `/api/v1/podcasts/{id}/episodes` | `Creator` (Owner) | `uploads` (20/min) | Publish new podcast episode |

---

## 6. Audio Tracks, Radio & Books

| Method | Route | Auth | Rate Limit | Description |
|---|---|---|---|---|
| `GET` | `/api/v1/audio` | Anonymous | `public` (300/min) | Browse audio tracks |
| `GET` | `/api/v1/audio/{id}` | Anonymous | `public` (300/min) | Audio track details & stream URL |
| `GET` | `/api/v1/radio/stations` | Anonymous | `public` (300/min) | List live radio stations |
| `GET` | `/api/v1/radio/stations/{id}` | Anonymous | `public` (300/min) | Live radio station metadata & stream |
| `GET` | `/api/v1/books` | Anonymous | `public` (300/min) | List books and audiobooks |
| `GET` | `/api/v1/books/{id}` | Anonymous | `public` (300/min) | Book details & chapters |
| `POST` | `/api/v1/books/{id}/progress` | Authorized | `global` (100/min) | Save reading / listening progress |

---

## 7. Social & Engagement

| Method | Route | Auth | Rate Limit | Description |
|---|---|---|---|---|
| `GET` | `/api/v1/comments` | Anonymous | `comments` (15/min) | Get comments and threaded replies |
| `POST` | `/api/v1/comments` | Authorized | `comments` (15/min) | Post comment or reply |
| `PUT` | `/api/v1/comments/{id}` | Authorized (Owner) | `comments` (15/min) | Edit comment |
| `DELETE` | `/api/v1/comments/{id}` | Authorized (Owner/Mod) | `comments` (15/min) | Delete comment |
| `POST` | `/api/v1/reactions` | Authorized | `global` (100/min) | Add reaction (Like, Love, Clap, Insightful) |
| `POST` | `/api/v1/playlists` | Authorized | `global` (100/min) | Create custom playlist |
| `POST` | `/api/v1/library/bookmarks` | Authorized | `global` (100/min) | Bookmark item to personal library |

---

## 8. Monetization & Subscriptions

| Method | Route | Auth | Rate Limit | Description |
|---|---|---|---|---|
| `GET` | `/api/v1/subscriptions/tiers` | Anonymous | `public` (300/min) | List available subscription tiers |
| `POST` | `/api/v1/subscriptions/subscribe` | Authorized | `global` (100/min) | Subscribe to creator or platform tier |
| `POST` | `/api/v1/tips` | Authorized | `global` (100/min) | Send direct creator tip |
| `POST` | `/api/v1/pay-per-view/purchase` | Authorized | `global` (100/min) | Unlock single paywalled item |
| `POST` | `/api/v1/payments/stripe/webhook` | External (Stripe) | None | Idempotent payment webhook processor |

---

## 9. Media Uploads & Ingestion

| Method | Route | Auth | Rate Limit | Description |
|---|---|---|---|---|
| `POST` | `/api/v1/uploads/audio` | `Creator` | `uploads` (20/min) | Multipart direct audio upload |
| `POST` | `/api/v1/uploads/image` | `Creator` | `uploads` (20/min) | Upload cover or hero image |
| `POST` | `/api/v1/uploads/multipart/init` | `Creator` | `uploads` (20/min) | Initialize large file chunked upload |
| `POST` | `/api/v1/uploads/multipart/{id}/part` | `Creator` | `uploads` (20/min) | Upload individual file chunk |
| `POST` | `/api/v1/uploads/multipart/{id}/complete` | `Creator` | `uploads` (20/min) | Assemble chunked upload and trigger pipeline |

---

## 10. Operations & Administration

| Method | Route | Auth | Rate Limit | Description |
|---|---|---|---|---|
| `GET` | `/api/v1/admin/jobs/dead-letter` | `Admin` | `admin` (30/min) | Inspect exhausted dead-letter processing jobs |
| `POST` | `/api/v1/admin/jobs/{id}/retry` | `Admin` | `admin` (30/min) | Requeue dead-letter job with high priority |
| `GET` | `/api/v1/admin/jobs/stats` | `Admin` | `admin` (30/min) | Queue health metrics across states |
| `GET` | `/api/v1/admin/media` | `Admin` | `admin` (30/min) | Comprehensive media catalog with filters |
| `POST` | `/api/v1/admin/media/{id}/reprocess`| `Admin` | `admin` (30/min) | Force re-transcode of media asset |
| `GET` | `/api/v1/admin/monetization/overview` | `Admin` | `admin` (30/min) | Platform gross volume & fee breakdown |
| `POST` | `/api/v1/admin/payouts/run` | `SuperAdmin` | `admin` (30/min) | Trigger batch creator payouts |
