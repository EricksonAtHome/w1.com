# Arabic Diraco API Reference & Route Directory

All RESTful endpoints are versioned under the `/api/v1` prefix. Unless otherwise stated, endpoints accepting JSON expect `Content-Type: application/json`. Endpoints marked **[Auth]** require a valid JWT Bearer token in the `Authorization: Bearer <token>` HTTP header.

---

## 1. Authentication & Identity (`/api/v1/auth`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `POST` | `/api/v1/auth/register` | None | Register a new user account. |
| `POST` | `/api/v1/auth/login` | None | Authenticate with email/password; returns access & refresh tokens. |
| `POST` | `/api/v1/auth/refresh` | None | Exchange active refresh token for a new access & refresh token pair. |
| `POST` | `/api/v1/auth/revoke` | [Auth] | Revoke a refresh token. |
| `GET` | `/api/v1/auth/me` | [Auth] | Get the currently authenticated user's profile and roles. |

---

## 2. Users & Profiles (`/api/v1/users`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/users/me` | [Auth] | Get current user details and preferences. |
| `PUT` | `/api/v1/users/me` | [Auth] | Update current user profile (displayName, bio, avatarUrl). |
| `GET` | `/api/v1/users/{id}` | None | Get public profile for a user. |

---

## 3. Creator Profiles (`/api/v1/creators`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/creators` | None | List creator profiles with pagination and search. |
| `GET` | `/api/v1/creators/featured` | None | List featured and verified creators. |
| `GET` | `/api/v1/creators/{id}` | None | Get detailed creator profile including bio, links, and content count. |
| `POST` | `/api/v1/creators/apply` | [Auth] | Apply for creator status. |

---

## 4. News & Breaking Journalism (`/api/v1/news`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/news/breaking` | None | Fetch top breaking news articles with urgency flags. |
| `GET` | `/api/v1/news/latest` | None | Fetch latest published news headlines with pagination. |
| `GET` | `/api/v1/news/ticker` | None | Fetch concise headlines for continuous ticker displays. |
| `GET` | `/api/v1/news/rss` | None | Fetch Breaking News in standard RSS 2.0 XML format. |

---

## 5. Long-Form Articles & Editorial (`/api/v1/articles`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/articles` | None | List published articles with filtering by category, tag, author. |
| `GET` | `/api/v1/articles/{id}` | None | Get full article content, reading time, and author details. |
| `POST` | `/api/v1/articles` | [Auth: Creator/Editor] | Create an article in `Draft` state. |
| `PUT` | `/api/v1/articles/{id}` | [Auth: Creator/Editor] | Update article draft. |
| `POST` | `/api/v1/articles/{id}/submit` | [Auth: Creator] | Submit draft for editorial review (`InReview`). |
| `POST` | `/api/v1/articles/{id}/publish` | [Auth: Editor/Admin] | Approve and publish article (`Published`). |
| `DELETE` | `/api/v1/articles/{id}` | [Auth: Editor/Admin] | Soft-delete or archive article. |

---

## 6. Podcasts & Shows (`/api/v1/podcasts`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/podcasts` | None | List podcasts with filtering by category and search. |
| `GET` | `/api/v1/podcasts/{id}` | None | Get podcast details, host info, and season lists. |
| `POST` | `/api/v1/podcasts` | [Auth: Creator/Admin] | Register a new podcast series. |
| `GET` | `/api/v1/podcasts/{id}/rss` | None | Standards-compliant Apple Podcasts / iTunes RSS 2.0 XML feed. |

---

## 7. Podcast Episodes (`/api/v1/podcasts/{podcastId}/episodes`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/podcasts/{podcastId}/episodes` | None | List published episodes for a podcast series. |
| `GET` | `/api/v1/podcasts/{podcastId}/episodes/{id}` | None | Get episode details, show notes, transcripts, and chapter markers. |
| `POST` | `/api/v1/podcasts/{podcastId}/episodes` | [Auth: Creator/Admin] | Publish or schedule a new podcast episode. |

---

## 8. Audio & Music Tracks (`/api/v1/audio`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/audio` | None | Browse audio tracks with filters (genre, mood, artist, audioType). |
| `GET` | `/api/v1/audio/{id}` | None | Get audio track details, lyrics, and waveform points. |
| `POST` | `/api/v1/audio` | [Auth: Creator/Admin] | Publish an audio track. |
| `GET` | `/api/v1/audio/{id}/stream-url` | [Auth optional] | Generate a signed, expiring streaming URL for the track. |

---

## 9. Live Radio Stations & Schedule (`/api/v1/radio`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/radio/stations` | None | List all active live radio broadcast stations. |
| `GET` | `/api/v1/radio/stations/{id}` | None | Get radio station streaming URLs and current on-air host. |
| `GET` | `/api/v1/radio/stations/{id}/now-playing` | None | Get the current track/show playing on the station. |
| `GET` | `/api/v1/radio/stations/{id}/schedule` | None | Get the 24-hour / weekly program guide for the station. |

---

## 10. Books & Publishing (`/api/v1/books`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/books` | None | List digital books and audiobooks by genre and search. |
| `GET` | `/api/v1/books/{id}` | None | Get book synopsis, metadata, and chapter list. |
| `GET` | `/api/v1/books/{id}/chapters/{chapterNumber}` | None | Read book chapter text content. |
| `GET` | `/api/v1/books/{id}/progress` | [Auth] | Get user's saved reading progress and bookmarks. |
| `POST` | `/api/v1/books/{id}/progress` | [Auth] | Sync reading position (chapter, page, percentage completed). |
| `POST` | `/api/v1/books/{id}/bookmarks` | [Auth] | Save a chapter bookmark with optional notes. |

---

## 11. Playlists & Queues (`/api/v1/playlists`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/playlists` | None | Browse public and curated playlists. |
| `GET` | `/api/v1/playlists/me` | [Auth] | Get playlists owned by the authenticated user. |
| `GET` | `/api/v1/playlists/{id}` | None | Get playlist tracks and ordered items. |
| `POST` | `/api/v1/playlists` | [Auth] | Create a new personal playlist. |
| `POST` | `/api/v1/playlists/{id}/items` | [Auth] | Add an audio track or podcast episode to the playlist. |
| `DELETE` | `/api/v1/playlists/{id}/items/{itemId}` | [Auth] | Remove an item from the playlist. |

---

## 12. Curated Collections (`/api/v1/collections`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/collections` | None | List active editorial collections and staff picks. |
| `GET` | `/api/v1/collections/{id}` | None | Get curated items inside a collection. |
| `POST` | `/api/v1/collections` | [Auth: Editor/Admin] | Create an editorial collection. |

---

## 13. Comments & Discussions (`/api/v1/comments`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/comments` | None | List threaded comments for target (`contentType` & `contentId`). |
| `POST` | `/api/v1/comments` | [Auth] | Post a comment or nested reply (`parentCommentId`). |
| `POST` | `/api/v1/comments/{id}/upvote` | [Auth] | Upvote a comment. |
| `DELETE` | `/api/v1/comments/{id}` | [Auth] | Delete a comment (author or moderator). |

---

## 14. Likes & Polymorphic Reactions (`/api/v1/likes`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `POST` | `/api/v1/likes/toggle` | [Auth] | Toggle like on any content (`Article`, `Episode`, `Audio`, `Book`). |
| `GET` | `/api/v1/likes/status` | [Auth] | Check if current user has liked target content. |

---

## 15. Follows & Relationships (`/api/v1/follows`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `POST` | `/api/v1/follows/{targetUserId}` | [Auth] | Follow or unfollow a user or creator. |
| `GET` | `/api/v1/follows/{userId}/followers` | None | List followers for a user. |
| `GET` | `/api/v1/follows/{userId}/following` | None | List accounts followed by a user. |

---

## 16. Subscriptions & Premium Entitlements (`/api/v1/subscriptions`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/subscriptions/tiers` | None | List available membership tiers (`Free`, `Supporter`, `Premium`). |
| `GET` | `/api/v1/subscriptions/current` | [Auth] | Get current user's active subscription tier and expiry. |
| `POST` | `/api/v1/subscriptions/upgrade` | [Auth] | Subscribe or upgrade to a premium tier. |
| `POST` | `/api/v1/subscriptions/cancel` | [Auth] | Cancel auto-renewing subscription. |

---

## 17. Notifications (`/api/v1/notifications`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/notifications` | [Auth] | Fetch recent notifications with pagination. |
| `GET` | `/api/v1/notifications/unread-count`| [Auth] | Count unread notifications. |
| `POST` | `/api/v1/notifications/{id}/read` | [Auth] | Mark a notification as read. |
| `POST` | `/api/v1/notifications/mark-all-read` | [Auth] | Mark all notifications as read. |

---

## 18. Global Search (`/api/v1/search`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/search?q={term}` | None | Perform cross-domain unified search across all media entities. |

---

## 19. Categories & Taxonomy (`/api/v1/categories`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/categories` | None | List all categories with parent/child hierarchies. |
| `GET` | `/api/v1/categories/{slug}` | None | Get category details and associated content. |

---

## 20. Tags & Folksonomy (`/api/v1/tags`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/tags` | None | List popular content tags. |
| `GET` | `/api/v1/tags/trending` | None | List trending tags based on recent activity. |

---

## 21. Content Moderation & Reporting (`/api/v1/moderation`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `POST` | `/api/v1/moderation/report` | [Auth] | Submit a content report (Spam, Harassment, Copyright, etc.). |
| `GET` | `/api/v1/moderation/queue` | [Auth: Mod/Admin] | List pending reports awaiting moderation review. |
| `POST` | `/api/v1/moderation/reports/{id}/resolve`| [Auth: Mod/Admin] | Take action on a report (`Resolved`, `Dismissed`, with moderator notes). |

---

## 22. Admin & System Operations (`/api/v1/admin`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `GET` | `/api/v1/admin/metrics` | [Auth: Admin] | Platform dashboard metrics (users, active content, reports). |
| `GET` | `/api/v1/admin/users` | [Auth: Admin] | Paginated user management list. |
| `POST` | `/api/v1/admin/users/{id}/role` | [Auth: Admin] | Update a user's role. |
| `POST` | `/api/v1/admin/users/{id}/ban` | [Auth: Admin] | Ban or unban a user. |
| `GET` | `/api/v1/admin/audit-logs` | [Auth: Admin] | Retrieve system security and action audit logs. |

---

## 23. Analytics & Telemetry (`/api/v1/analytics`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `POST` | `/api/v1/analytics/events` | None / [Auth] | Ingest client telemetry events (views, plays, read progress). |
| `GET` | `/api/v1/analytics/content/{contentType}/{contentId}` | [Auth: Creator/Admin] | Retrieve engagement analytics for a specific item. |

---

## 24. Media Upload & Streaming (`/api/v1/media`)

| Method | Route | Auth | Description |
|---|---|:---:|---|
| `POST` | `/api/v1/media/upload` | [Auth: Creator/Editor/Admin] | Upload media files (audio, image, document) via multipart/form-data. |
| `GET` | `/api/v1/media/{id}` | None | Get media metadata, processing status, and waveform points. |
| `GET` | `/api/v1/media/stream/{id}` | None | Stream media file with optional signed HMAC token verification. |
