# Arabic Diraco — Modular Digital Publishing & Audio Platform Backend

A modular, production-ready backend API built with **C# and .NET 9.0** following **Clean Architecture / Hexagonal Architecture** principles.

Arabic Diraco powers a next-generation digital publishing and audio platform unifying journalism, long-form editorial, podcasts, music, live radio broadcasting, digital books, social engagement, and content distribution into an enterprise-grade ecosystem.

> **Note**: This repository contains strictly the **backend and API services**. No frontend UI or client code is included.

---

## 📋 Table of Contents
1. [Requirements](#1-requirements)
2. [Installation & Quickstart](#2-installation--quickstart)
3. [Environment Variables](#3-environment-variables)
4. [Docker Setup](#4-docker-setup)
5. [Database Migration & Automated Seeding](#5-database-migration--automated-seeding)
6. [Running the API Locally](#6-running-the-api-locally)
7. [Swagger / OpenAPI UI & Bearer Auth Testing](#7-swagger--openapi-ui--bearer-auth-testing)
8. [Authentication Flow](#8-authentication-flow)
9. [Example API Requests (cURL)](#9-example-api-requests-curl)
   - [Register a User](#1-register-a-user)
   - [Login](#2-login)
   - [Get Current User Profile](#3-get-current-user-profile)
   - [Update User Profile](#4-update-user-profile)
   - [View Another User Profile](#5-view-another-user-profile)
   - [Submit News Article](#6-submit-news-article)
   - [Publish News Article (Editor/Admin)](#7-publish-news-article-editoradmin)
   - [Get News List & Detail](#8-get-news-list--detail)
   - [Create Podcast & Episode](#9-create-podcast--episode)
   - [Upload Audio File](#10-upload-audio-file-multipartform-data)
   - [Upload Media with Metadata & Visibility (Step 3)](#11-upload-media-with-metadata--visibility-step-3)
   - [Get Upload & Processing Status](#12-get-upload--processing-status)
   - [Stream Audio with HTTP Range Support](#13-stream-audio-with-http-range-support)
   - [Track Playback & Milestones](#14-track-playback--milestones)
   - [Stream Episode Audio directly](#15-stream-episode-audio-directly)
   - [Secure Book Download with Range Support](#16-secure-book-download-with-range-support)
   - [Creator Media Library & Storage Usage](#17-creator-media-library--storage-usage)
   - [Creator Playback & Listener Analytics](#18-creator-playback--listener-analytics)
   - [Delete Media Item](#19-delete-media-item)
   - [Add Radio Station (Admin)](#20-add-radio-station-admin)
   - [List Radio Stations](#21-list-radio-stations)
   - [Create Book & Chapter](#22-create-book--chapter)
   - [List Books & Read Chapter](#23-list-books--read-chapter)
   - [Create Playlist, Add Audio, Reorder](#24-create-playlist-add-audio-reorder)
   - [Like / Unlike Content](#25-like--unlike-content)
   - [Global Search Query](#26-global-search-query)
   - [Standardized Error Response Example](#27-standardized-error-response-example)
   - [Creator Profile & Dashboard (Step 4)](#28-creator-profile--dashboard-step-4)
   - [Creator Verification Workflow (Step 4)](#29-creator-verification-workflow-step-4)
   - [Social Follow & Unfollow (Creators, Podcasts, Radio) (Step 4)](#30-social-follow--unfollow-creators-podcasts-radio-step-4)
   - [Saved Items & Bookmarks (Step 4)](#31-saved-items--bookmarks-step-4)
   - [Collections Management (Step 4)](#32-collections-management-step-4)
   - [Comments with Rule-Based Moderation (Step 4)](#33-comments-with-rule-based-moderation-step-4)
   - [Content Discovery Feed & Trending Content (Step 4)](#34-content-discovery-feed--trending-content-step-4)
   - [Breaking News with Active Window (Step 4)](#35-breaking-news-with-active-window-step-4)
   - [Continue Listening, Continue Reading & History (Step 4)](#36-continue-listening-continue-reading--history-step-4)
   - [Content Reporting & Admin Moderation Queue (Step 4)](#37-content-reporting--admin-moderation-queue-step-4)
   - [Advanced Multi-Filter Search (Step 4)](#38-advanced-multi-filter-search-step-4)
10. [Media Processing Pipeline (Step 3)](#10-media-processing-pipeline-step-3)
11. [Content, Discovery & Creator Infrastructure (Step 4)](#11-content-discovery--creator-infrastructure-step-4)
12. [Testing Suite](#12-testing-suite)
13. [Architecture & Project Structure](#13-architecture--project-structure)

---

## 1. Requirements

- **[.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)** (or .NET 10 preview)
- **[Docker & Docker Compose](https://www.docker.com/products/docker-desktop)** (v24+ recommended for containerized run)
- **[PostgreSQL 16](https://www.postgresql.org/)** (or via Docker Compose / In-Memory provider for tests)
- **[Redis 7](https://redis.io/)** *(optional)* — the backend automatically falls back to in-memory caching if Redis is offline or omitted.

---

## 2. Installation & Quickstart

Clone the repository and enter the project directory:

```bash
git clone https://github.com/arabicdiraco/arabicdiraco.git
cd arabicdiraco
```

Restore all NuGet dependencies across the solution:

```bash
dotnet restore
```

Build the entire solution:

```bash
dotnet build
```

---

## 3. Environment Variables

Create your local `.env` file from the provided template:

```bash
cp .env.example .env
```

The configuration keys are documented below:

| Environment Variable | Description | Default / Example Value |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | ASP.NET Core hosting environment | `Development` |
| `ASPNETCORE_URLS` | Binding URLs and ports for the web server | `http://+:5000` |
| `ConnectionStrings__DefaultConnection` | PostgreSQL connection string | `Host=localhost;Port=5432;Database=arabicdiraco_db;Username=arabicdiraco_user;Password=arabicdiraco_secure_password_2026!` |
| `ConnectionStrings__Redis` | Redis host & port (or leave blank to use in-memory cache fallback) | `localhost:6379` |
| `Jwt__Secret` | Cryptographic secret for signing JWT HMAC-SHA256 tokens (min 32 chars). In Production the value must **not** contain `SuperSecret` or `DevSecret`. | set via `JWT_SECRET` / env |
| `Jwt__Issuer` | Valid token issuer | `https://diraco.com` |
| `Jwt__Audience` | Valid token audience | `https://diraco.com` |
| `Jwt__AccessTokenMinutes` | JWT access token lifespan in minutes | `60` |
| `App__BaseUrl` | Public base URL for media generation and feeds | `http://localhost:5000` |
| `Storage__Provider` | Storage backend provider (`Local`, `S3`, `MinIO`, `R2`) | `Local` |
| `Storage__Bucket` | Object storage bucket name | `arabicdiraco-media` |
| `Storage__Endpoint` | S3 / MinIO API endpoint (omit for AWS default) | `http://localhost:9000` |
| `Storage__AccessKey` | Storage access key ID | `minioadmin` |
| `Storage__SecretKey` | Storage secret access key | `minioadmin` |
| `POSTGRES_DB` | Database name for PostgreSQL Docker container | `arabicdiraco_db` |
| `POSTGRES_USER` | Username for PostgreSQL Docker container | `arabicdiraco_user` |
| `POSTGRES_PASSWORD` | Password for PostgreSQL Docker container | `arabicdiraco_secure_password_2026!` |

---

## 4. Docker Setup

To launch the complete infrastructure stack (**ASP.NET Core API**, **PostgreSQL 16**, **Redis 7**, **MinIO**, **SvelteKit web**, and **Nuxt admin**) in isolated Docker containers with persistent volumes and health checks:

```bash
# Build and start all services in the background
docker compose up --build -d

# Follow API service logs
docker compose logs -f api
```

### Publish the API image to Docker Hub

The root `Dockerfile` builds the production API image. Configuration is supplied at **runtime** through environment variables — never bake secrets into the image.

```bash
docker login
docker build -t ericksonholding/arabicdiraco-api:latest .
docker run -p 5000:5000 \
  -e ConnectionStrings__DefaultConnection="Host=HOST;Port=5432;Database=arabicdiraco_db;Username=USER;Password=PASSWORD" \
  -e Jwt__Secret="REPLACE_WITH_A_32_PLUS_CHAR_SECRET" \
  ericksonholding/arabicdiraco-api:latest
docker push ericksonholding/arabicdiraco-api:latest
```

Versioned releases:

```bash
docker build --build-arg BUILD_VERSION=1.0.0 -t ericksonholding/arabicdiraco-api:1.0.0 -t ericksonholding/arabicdiraco-api:latest .
docker push ericksonholding/arabicdiraco-api:1.0.0
docker push ericksonholding/arabicdiraco-api:latest
```

Companion frontend images (optional):

- [`ericksonholding/arabicdiraco-api`](https://hub.docker.com/r/ericksonholding/arabicdiraco-api) — API (port 5000)
- [`ericksonholding/arabicdiraco-web`](https://hub.docker.com/r/ericksonholding/arabicdiraco-web) — public site (port 3000)
- [`ericksonholding/arabicdiraco-admin`](https://hub.docker.com/r/ericksonholding/arabicdiraco-admin) — admin CMS (port 3001)

```bash
# Pull published images instead of building from source
docker compose pull api web admin
docker compose up -d

# Rebuild and publish (requires `docker login`)
docker compose build api web admin
docker compose push api web admin
```

### Checking Service Health & Consoles
- **API Health Check**: `http://localhost:5000/health`
- **Swagger Documentation**: `http://localhost:5000/swagger`
- **API Base URL**: `http://localhost:5000/api/v1`
- **MinIO S3 API**: `http://localhost:9000`
- **MinIO Web Console**: `http://localhost:9001` (Credentials: `minioadmin` / `minioadmin`)

### Stopping Services
```bash
docker compose down
```

---

## 5. Database Migration & Automated Seeding

The application utilizes EF Core with automatic migration and seeding on startup (`DbInitializer.cs`). When the API starts up in any environment, it executes `db.Database.MigrateAsync()` and populates the database with default accounts, categories, tags, sample articles, podcasts, audio tracks, radio stations, and books if the database is newly initialized.

### Default Seed Credentials

All seeded accounts share the default password **`ArabicDiracoPlatform2025!`**:

| Email | Role | Description |
|---|---|---|
| `admin@diraco.com` | `Admin` | System administrator with full moderation, station, and ops access. |
| `editor@diraco.com` | `Editor` | Editorial director with news publishing and book creation privileges. |
| `journalist@diraco.com` | `Journalist` | Senior investigative journalist at Arabic Diraco Media. |
| `creator@diraco.com` | `Creator` | Verified ambient composer and podcast host (Alex Vance). |
| `alex@diraco.com` | `Creator` | Verified sound designer and electronic producer. |
| `listener@diraco.com` | `User` | Standard listener/reader user account (David Miller). |

---

## 6. Running the API Locally

If you are running PostgreSQL locally or via Docker without running the API container:

1. Ensure PostgreSQL is running on port 5432.
2. Start the API using the .NET CLI:
   ```bash
   dotnet run --project src/ArabicDiraco.Api/ArabicDiraco.Api.csproj
   ```
3. The API will listen on `http://localhost:5000` (or `https://localhost:5001`).

---

## 7. Swagger / OpenAPI UI & Bearer Auth Testing

The API automatically provides interactive Swagger / OpenAPI 3.0 documentation:

- **Swagger UI URL**: [http://localhost:5000/swagger](http://localhost:5000/swagger)

### Testing Authenticated Endpoints in Swagger:
1. Open [http://localhost:5000/swagger](http://localhost:5000/swagger).
2. Execute `POST /api/v1/auth/login` with `admin@diraco.com` and password `ArabicDiracoPlatform2025!`.
3. Copy the `accessToken` string from the JSON response.
4. Click the green **Authorize** button at the top right of the Swagger UI.
5. In the value box, enter:
   ```text
   Bearer YOUR_ACCESS_TOKEN_HERE
   ```
6. Click **Authorize**, then **Close**. All subsequent requests in Swagger will include the bearer token.

---

## 8. Authentication Flow

Arabic Diraco implements secure JWT authentication with sliding refresh token rotation:

```
┌──────────┐                 ┌──────────┐                 ┌────────────┐
│  Client  │                 │  Arabic Diraco API  │                 │ PostgreSQL │
└────┬─────┘                 └────┬─────┘                 └─────┬──────┘
     │ 1. POST /auth/login        │                             │
     ├───────────────────────────>│ Verify BCrypt hash          │
     │                            ├────────────────────────────>│
     │                            │ Create RefreshToken session │
     │ 2. Returns Tokens          │<────────────────────────────┤
     │<───────────────────────────┤                             │
     │    - AccessToken (JWT)     │                             │
     │    - RefreshToken (UUID)   │                             │
     │                            │                             │
     │ 3. Authenticated Request   │                             │
     │    [Authorization: Bearer] │                             │
     ├───────────────────────────>│ Validate JWT signature      │
     │                            │ (Stateless)                 │
     │<───────────────────────────┤                             │
     │                            │                             │
     │ 4. Token Expired           │                             │
     │    POST /auth/refresh      │                             │
     ├───────────────────────────>│ Revoke old refresh token    │
     │                            │ Issue new token pair        │
     │ 5. Returns New Tokens      ├────────────────────────────>│
     │<───────────────────────────┤                             │
     │                            │                             │
     │ 6. Logout                  │                             │
     │    POST /auth/logout       │                             │
     ├───────────────────────────>│ Mark session RevokedAt=UTC  │
     │                            ├────────────────────────────>│
     │<───────────────────────────┤ 204 No Content              │
```

1. **Register** (`POST /api/v1/auth/register`): Creates user account with BCrypt password hashing.
2. **Login** (`POST /api/v1/auth/login`): Verifies credentials and returns access token + refresh token.
3. **Authorized API Calls**: Send header `Authorization: Bearer <accessToken>`.
4. **Token Rotation** (`POST /api/v1/auth/refresh`): Rotates refresh token (single-use) and returns a fresh pair.
5. **Logout** (`POST /api/v1/auth/logout`): Revokes the refresh token.

---

## 9. Example API Requests (cURL)

### 1. Register a User
```bash
curl -X POST http://localhost:5000/api/v1/auth/register \
  -H "Content-Type: application/json" \
  -d '{
    "email": "newuser@example.com",
    "username": "newuser",
    "displayName": "New User",
    "password": "Password123!"
  }'
```

### 2. Login
```bash
curl -X POST http://localhost:5000/api/v1/auth/login \
  -H "Content-Type: application/json" \
  -d '{
    "email": "listener@diraco.com",
    "password": "ArabicDiracoPlatform2025!"
  }'
```

### 3. Get Current User Profile
```bash
curl -X GET http://localhost:5000/api/v1/users/me \
  -H "Authorization: Bearer <YOUR_ACCESS_TOKEN>"
```

### 4. Update User Profile
```bash
curl -X PUT http://localhost:5000/api/v1/users/me \
  -H "Authorization: Bearer <YOUR_ACCESS_TOKEN>" \
  -H "Content-Type: application/json" \
  -d '{
    "displayName": "David M. Miller",
    "bio": "Music enthusiast and avid tech reader.",
    "avatarUrl": "https://images.unsplash.com/photo-1535713875002-d1d0cf377fde"
  }'
```

### 5. View Another User Profile
```bash
# Replace with target user GUID
curl -X GET http://localhost:5000/api/v1/users/11111111-1111-1111-1111-111111111111
```

### 6. Submit News Article
Submits an article for editorial moderation (for regular Users and Creators):
```bash
curl -X POST http://localhost:5000/api/v1/articles \
  -H "Authorization: Bearer <YOUR_ACCESS_TOKEN>" \
  -H "Content-Type: application/json" \
  -d '{
    "title": "Decentralized Audio Networks of Tomorrow",
    "content": "# The Future of Sound\n\nHow peer-to-peer distribution is changing independent music production...",
    "excerpt": "Exploring next-generation audio networks.",
    "categoryId": "11111111-0000-0000-0000-000000000002",
    "tags": ["audio", "technology", "future"]
  }'
```

### 7. Publish News Article (Editor/Admin)
Publishes professional breaking news directly to the live feed:
```bash
curl -X POST http://localhost:5000/api/v1/news \
  -H "Authorization: Bearer <EDITOR_OR_ADMIN_TOKEN>" \
  -H "Content-Type: application/json" \
  -d '{
    "title": "Global Media Alliance Announces Arabic Diraco Integration",
    "content": "# Official Announcement\n\nArabic Diraco confirms new media syndication partnerships worldwide...",
    "excerpt": "Arabic Diraco confirms major syndication partnerships worldwide.",
    "categoryId": "11111111-0000-0000-0000-000000000001",
    "isProfessionalNews": true,
    "isBreakingNews": true,
    "isFeatured": true,
    "tags": ["breaking", "news", "syndication"]
  }'
```

### 8. Get News List & Detail
```bash
# List published articles with pagination
curl -X GET "http://localhost:5000/api/v1/news?page=1&pageSize=10"

# Get article details by slug or ID
curl -X GET http://localhost:5000/api/v1/news/global-media-alliance-announces-arabicdiraco-integration
```

### 9. Create Podcast & Episode
```bash
# 1. Create a Podcast Show (Creator/Admin)
curl -X POST http://localhost:5000/api/v1/podcasts \
  -H "Authorization: Bearer <CREATOR_OR_ADMIN_TOKEN>" \
  -H "Content-Type: application/json" \
  -d '{
    "title": "The Deep Frequency",
    "description": "Weekly explorations into ambient sound, modular synthesis, and creative tech.",
    "category": "Technology",
    "coverImageUrl": "https://images.unsplash.com/photo-1511671782779-c97d3d27a1d4",
    "language": "en"
  }'

# 2. Add an Episode to the Podcast
# Replace <PODCAST_ID> with the ID returned above
curl -X POST http://localhost:5000/api/v1/podcasts/<PODCAST_ID>/episodes \
  -H "Authorization: Bearer <CREATOR_OR_ADMIN_TOKEN>" \
  -H "Content-Type: application/json" \
  -d '{
    "title": "Episode 1: Modular Synthesis & Sonic Design",
    "description": "Deep dive into analog modular synthesis with guest producers.",
    "audioFileUrl": "/api/v1/audio/stream/deep-frequency-ep1.mp3",
    "durationSeconds": 2400,
    "seasonNumber": 1,
    "episodeNumber": 1
  }'
```

### 10. Upload Audio File (multipart/form-data)
Upload MP3, WAV, or M4A audio files up to 100MB:
```bash
curl -X POST http://localhost:5000/api/v1/uploads/audio \
  -H "Authorization: Bearer <YOUR_ACCESS_TOKEN>" \
  -F "file=@/path/to/sample.mp3;type=audio/mpeg"
```

### 11. Upload Media with Metadata & Visibility (Step 3)
Supports unified file upload (`Audio`, `Image`, `Video`, `Document`, `Book`) up to role-based storage limits, with instant checksum hashing and async background processing:
```bash
curl -X POST http://localhost:5000/api/v1/uploads \
  -H "Authorization: Bearer <CREATOR_OR_ADMIN_TOKEN>" \
  -F "file=@/path/to/podcast_master.wav;type=audio/wav" \
  -F "mediaType=Audio" \
  -F "visibility=Public" \
  -F "title=Deep Frequency Episode 1 Master" \
  -F "description=Uncompressed studio master for Episode 1"
```
**Response Format:**
```json
{
  "success": true,
  "data": {
    "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "fileName": "podcast_master.wav",
    "contentType": "audio/wav",
    "mediaType": "Audio",
    "sizeBytes": 45120890,
    "status": "Queued",
    "visibility": "Public",
    "url": "http://localhost:5000/api/v1/media/3fa85f64-5717-4562-b3fc-2c963f66afa6/stream"
  }
}
```

### 12. Get Upload & Processing Status
Query real-time processing state (`Queued`, `Processing`, `Ready`, `Failed`), duration, bitrate, and waveform preview:
```bash
curl -X GET http://localhost:5000/api/v1/uploads/3fa85f64-5717-4562-b3fc-2c963f66afa6 \
  -H "Authorization: Bearer <YOUR_ACCESS_TOKEN>"
```
**Response Format:**
```json
{
  "success": true,
  "data": {
    "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "title": "Deep Frequency Episode 1 Master",
    "status": "Ready",
    "durationSeconds": 3600,
    "bitrateKbps": 320,
    "sampleRate": 44100,
    "channels": 2,
    "format": "mp3",
    "streamUrl": "http://localhost:5000/api/v1/media/3fa85f64-5717-4562-b3fc-2c963f66afa6/stream",
    "waveformJson": "[0.12, 0.45, 0.88, 0.62, ...]"
  }
}
```

### 13. Stream Audio with HTTP Range Support
Streams audio files with RFC 7233 byte-range support (`206 Partial Content`) for seekable HTML5 audio, mobile players, and podcast catchers:
```bash
# Request the first 1MB chunk of audio
curl -X GET "http://localhost:5000/api/v1/media/3fa85f64-5717-4562-b3fc-2c963f66afa6/stream" \
  -H "Range: bytes=0-1048575" \
  -v
```
**Response Headers:**
```http
HTTP/1.1 206 Partial Content
Content-Range: bytes 0-1048575/45120890
Content-Length: 1048576
Content-Type: audio/mpeg
Accept-Ranges: bytes
```

### 14. Track Playback & Milestones
Record playback events with automated milestones (`Quarter`, `Half`, `ThreeQuarters`, `Completed`) for analytics and royalties:
```bash
curl -X POST http://localhost:5000/api/v1/media/3fa85f64-5717-4562-b3fc-2c963f66afa6/play \
  -H "Authorization: Bearer <YOUR_ACCESS_TOKEN>" \
  -H "Content-Type: application/json" \
  -d '{
    "playedSeconds": 1800,
    "totalDurationSeconds": 3600,
    "completed": false,
    "milestone": "Half",
    "client": "WebPlayer/2.0",
    "device": "Desktop"
  }'
```

### 15. Stream Episode Audio directly
Streams podcast episode audio via the episode resource route with full byte-range seek support:
```bash
curl -X GET "http://localhost:5000/api/v1/episodes/<EPISODE_ID>/audio" \
  -H "Range: bytes=0-524287" \
  -v
```

### 16. Secure Book Download with Range Support
Secured book file download validating user authorization and visibility:
```bash
curl -X GET "http://localhost:5000/api/v1/books/<BOOK_ID>/download" \
  -H "Authorization: Bearer <YOUR_ACCESS_TOKEN>" \
  --output "book_download.epub"
```

### 17. Creator Media Library & Storage Usage
Paginated view of creator-uploaded media files with storage consumption:
```bash
curl -X GET "http://localhost:5000/api/v1/creators/me/media?page=1&pageSize=20&mediaType=Audio" \
  -H "Authorization: Bearer <CREATOR_OR_ADMIN_TOKEN>"
```

### 18. Creator Playback & Listener Analytics
Audience analytics, unique listeners, completion rate, and listening hours:
```bash
curl -X GET http://localhost:5000/api/v1/creators/me/analytics \
  -H "Authorization: Bearer <CREATOR_OR_ADMIN_TOKEN>"
```
**Response Format:**
```json
{
  "success": true,
  "data": {
    "totalPlays": 1420,
    "uniqueListeners": 890,
    "completionRate": 74.2,
    "totalListeningHours": 185.5
  }
}
```

### 19. Delete Media Item
Soft-deletes media item and purges physical object storage if owned by caller (or Admin):
```bash
curl -X DELETE http://localhost:5000/api/v1/media/3fa85f64-5717-4562-b3fc-2c963f66afa6 \
  -H "Authorization: Bearer <CREATOR_OR_ADMIN_TOKEN>"
```

### 20. Add Radio Station (Admin)
```bash
curl -X POST http://localhost:5000/api/v1/radio \
  -H "Authorization: Bearer <ADMIN_ACCESS_TOKEN>" \
  -H "Content-Type: application/json" \
  -d '{
    "name": "Arabic Diraco Electronic Pulse",
    "genre": "Electronic",
    "streamUrl": "https://stream.diraco.com/live/pulse.aac",
    "description": "24/7 non-stop ambient, techno and synthwave broadcast.",
    "country": "US",
    "bitrateKbps": 320
  }'
```

### 21. List Radio Stations
```bash
curl -X GET http://localhost:5000/api/v1/radio
```

### 22. Create Book & Chapter
```bash
# 1. Create Digital Book (Editor/Admin/Creator)
curl -X POST http://localhost:5000/api/v1/books \
  -H "Authorization: Bearer <EDITOR_OR_ADMIN_TOKEN>" \
  -H "Content-Type: application/json" \
  -d '{
    "title": "Soundscapes & Modern Architecture",
    "author": "Marcus Thorne",
    "synopsis": "An exploration of acoustic design in modern urban spaces.",
    "genre": "Architecture",
    "isbn": "978-0-123456-78-9"
  }'

# 2. Add Chapter to Book
# Replace <BOOK_ID> with the ID returned above
curl -X POST http://localhost:5000/api/v1/books/<BOOK_ID>/chapters \
  -H "Authorization: Bearer <EDITOR_OR_ADMIN_TOKEN>" \
  -H "Content-Type: application/json" \
  -d '{
    "title": "Chapter 1: The Geometry of Reverberation",
    "chapterNumber": 1,
    "content": "# Chapter 1: The Geometry of Reverberation\n\nSound behaves as light in physical geometry..."
  }'
```

### 23. List Books & Read Chapter
```bash
# List available books
curl -X GET "http://localhost:5000/api/v1/books?page=1&pageSize=10"

# Fetch specific chapter content
curl -X GET http://localhost:5000/api/v1/books/<BOOK_ID>/chapters/<CHAPTER_ID>
```

### 24. Create Playlist, Add Audio, Reorder
```bash
# 1. Create Playlist
curl -X POST http://localhost:5000/api/v1/playlists \
  -H "Authorization: Bearer <YOUR_ACCESS_TOKEN>" \
  -H "Content-Type: application/json" \
  -d '{
    "title": "Night Focus & Deep Work",
    "description": "Curated ambient tracks for uninterrupted flow state.",
    "isPublic": true
  }'

# 2. Add Audio Track to Playlist
curl -X POST http://localhost:5000/api/v1/playlists/<PLAYLIST_ID>/items \
  -H "Authorization: Bearer <YOUR_ACCESS_TOKEN>" \
  -H "Content-Type: application/json" \
  -d '{
    "trackId": "<TRACK_GUID>"
  }'

# 3. Reorder Playlist Items
curl -X PUT http://localhost:5000/api/v1/playlists/<PLAYLIST_ID>/reorder \
  -H "Authorization: Bearer <YOUR_ACCESS_TOKEN>" \
  -H "Content-Type: application/json" \
  -d '{
    "itemIds": [
      "<ITEM_2_GUID>",
      "<ITEM_1_GUID>"
    ]
  }'
```

### 25. Like / Unlike Content
Polymorphic likes support Articles, Podcasts, Episodes, Audio tracks, and Books:
```bash
# Like an article
curl -X POST http://localhost:5000/api/v1/content/article/<ARTICLE_GUID>/like \
  -H "Authorization: Bearer <YOUR_ACCESS_TOKEN>"

# Unlike an article
curl -X DELETE http://localhost:5000/api/v1/content/article/<ARTICLE_GUID>/like \
  -H "Authorization: Bearer <YOUR_ACCESS_TOKEN>"

# Like an audio track
curl -X POST http://localhost:5000/api/v1/content/audio/<TRACK_GUID>/like \
  -H "Authorization: Bearer <YOUR_ACCESS_TOKEN>"
```

### 26. Global Search Query
Search across all media domains (News, Podcasts, Audio, Books, Radio, and Creators) with a single call:
```bash
curl -X GET "http://localhost:5000/api/v1/search?q=ambient&type=all"
```
**Response Format:**
```json
{
  "results": [
    {
      "type": "audiotrack",
      "id": "e0a1a8a2-2222-2222-2222-222222222222",
      "title": "Subsurface Reverie",
      "description": "Deep atmospheric ambient drone track with analog tape saturation."
    },
    {
      "type": "podcast",
      "id": "c0a1a8a2-3333-3333-3333-333333333333",
      "title": "The Ambient Dispatch",
      "description": "Explorations into modern ambient soundscapes."
    }
  ]
}
```

### 27. Standardized Error Response Example
All exceptions and API errors follow the standard RFC envelope `{ "success": false, "error": { "code": "...", "message": "..." } }`:

```bash
# Requesting a non-existent radio station
curl -X GET http://localhost:5000/api/v1/radio/99999999-9999-9999-9999-999999999999
```
**HTTP Status**: `404 Not Found`
```json
{
  "success": false,
  "error": {
    "code": "RESOURCE_NOT_FOUND",
    "message": "Radio station not found."
  }
```

### 28. Creator Profile & Dashboard (Step 4)
Retrieve public creator listings, lookup creator detail and aggregated content portfolio by username, access authenticated creator dashboard analytics, and manage creator profile:

```bash
# List creators with search query & verified filter
curl -X GET "http://localhost:5000/api/v1/creators?query=alex&isVerifiedOnly=false&page=1&pageSize=20"

# Public creator detail and multi-format portfolio by username
curl -X GET "http://localhost:5000/api/v1/creators/alex_sound"

# Get current authenticated creator profile
curl -X GET "http://localhost:5000/api/v1/creators/me" \
  -H "Authorization: Bearer $CREATOR_TOKEN"

# Update creator profile
curl -X PUT "http://localhost:5000/api/v1/creators/me" \
  -H "Authorization: Bearer $CREATOR_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "displayName": "Alex Vance",
    "username": "alex_sound",
    "bio": "Award-winning sound designer and ambient producer.",
    "website": "https://alexvance.audio",
    "location": "San Francisco, CA"
  }'

# Get creator dashboard metrics (aggregated plays, views, followers, top items)
curl -X GET "http://localhost:5000/api/v1/creators/me/dashboard" \
  -H "Authorization: Bearer $CREATOR_TOKEN"

# Get creator content across all media types with filtering
curl -X GET "http://localhost:5000/api/v1/creators/me/content?type=PodcastEpisode&status=Published&page=1&pageSize=20" \
  -H "Authorization: Bearer $CREATOR_TOKEN"
```

### 29. Creator Verification Workflow (Step 4)
Creators submit verification requests with editorial notes. Verification is strictly human-governed (never auto-granted solely on follower count). Admins inspect the queue and approve or reject:

```bash
# 1. Creator requests verification
curl -X POST "http://localhost:5000/api/v1/creators/me/verification" \
  -H "Authorization: Bearer $CREATOR_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "notes": "Verified journalist with published articles across multiple publications."
  }'

# 2. Admin retrieves pending verification requests
curl -X GET "http://localhost:5000/api/v1/admin/verification?page=1&pageSize=20" \
  -H "Authorization: Bearer $ADMIN_TOKEN"

# 3. Admin approves creator verification
curl -X POST "http://localhost:5000/api/v1/admin/creators/CREATOR_PROFILE_ID/verify" \
  -H "Authorization: Bearer $ADMIN_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "notes": "Editorial portfolio and identity verified by staff."
  }'

# 4. Admin rejects verification request
curl -X POST "http://localhost:5000/api/v1/admin/creators/CREATOR_PROFILE_ID/reject" \
  -H "Authorization: Bearer $ADMIN_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "notes": "Insufficient published material at this time."
  }'
```

### 30. Social Follow & Unfollow (Creators, Podcasts, Radio) (Step 4)
Follow and unfollow creators, podcasts, and radio stations with duplicate prevention and user subscriptions listing:

```bash
# Follow a creator
curl -X POST "http://localhost:5000/api/v1/creators/CREATOR_USER_ID/follow" \
  -H "Authorization: Bearer $USER_TOKEN"

# List followers of a creator
curl -X GET "http://localhost:5000/api/v1/creators/CREATOR_USER_ID/followers?page=1&pageSize=20"

# Unfollow a creator
curl -X DELETE "http://localhost:5000/api/v1/creators/CREATOR_USER_ID/follow" \
  -H "Authorization: Bearer $USER_TOKEN"

# Follow a podcast
curl -X POST "http://localhost:5000/api/v1/podcasts/PODCAST_ID/follow" \
  -H "Authorization: Bearer $USER_TOKEN"

# Follow a radio station
curl -X POST "http://localhost:5000/api/v1/radio/RADIO_STATION_ID/follow" \
  -H "Authorization: Bearer $USER_TOKEN"

# Get current user following subscriptions across all types
curl -X GET "http://localhost:5000/api/v1/users/me/following" \
  -H "Authorization: Bearer $USER_TOKEN"
```

### 31. Saved Items & Bookmarks (Step 4)
Universal bookmarking across all media types with duplicate prevention:

```bash
# Save / bookmark an article, episode, track, or book
curl -X POST "http://localhost:5000/api/v1/saved" \
  -H "Authorization: Bearer $USER_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "contentType": "NewsArticle",
    "contentId": "ARTICLE_ID"
  }'

# View user saved items (via /api/v1/saved or /api/v1/users/me/saved)
curl -X GET "http://localhost:5000/api/v1/saved?type=NewsArticle&page=1&pageSize=20" \
  -H "Authorization: Bearer $USER_TOKEN"

# Remove saved item
curl -X DELETE "http://localhost:5000/api/v1/saved/SAVED_ITEM_ID" \
  -H "Authorization: Bearer $USER_TOKEN"
```

### 32. Collections Management (Step 4)
Create, update, manage items, and delete editorial collections:

```bash
# Update collection metadata and visibility
curl -X PUT "http://localhost:5000/api/v1/collections/COLLECTION_ID" \
  -H "Authorization: Bearer $USER_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "title": "Updated Editorial Essentials",
    "description": "Curated collection of news, podcasts, and audio tracks.",
    "isPublic": true
  }'

# Delete collection
curl -X DELETE "http://localhost:5000/api/v1/collections/COLLECTION_ID" \
  -H "Authorization: Bearer $USER_TOKEN"
```

### 33. Comments with Rule-Based Moderation (Step 4)
Create, edit, reply to, and delete comments. Comments are automatically inspected by `ICommentModerationService` for length, prohibited vocabulary, rapid rate limits, and repetitive patterns:

```bash
# Post comment (prohibited words or spam triggers 400 Bad Request)
curl -X POST "http://localhost:5000/api/v1/comments" \
  -H "Authorization: Bearer $USER_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "contentType": "NewsArticle",
    "contentId": "ARTICLE_ID",
    "content": "Outstanding investigative reporting on decentralised energy microgrids."
  }'

# Edit comment
curl -X PUT "http://localhost:5000/api/v1/comments/COMMENT_ID" \
  -H "Authorization: Bearer $USER_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "content": "Edited: Outstanding reporting on decentralised energy microgrids and battery reserves."
  }'

# Delete comment
curl -X DELETE "http://localhost:5000/api/v1/comments/COMMENT_ID" \
  -H "Authorization: Bearer $USER_TOKEN"
```

### 34. Content Discovery Feed & Trending Content (Step 4)
Discovery feed unifying trending items, editorial features, personalized recommendations, and recent releases:

```bash
# Get discovery feed
curl -X GET "http://localhost:5000/api/v1/discovery/feed?limit=20" \
  -H "Authorization: Bearer $USER_TOKEN"

# Get trending content with multi-factor scoring and recency decay
curl -X GET "http://localhost:5000/api/v1/discovery/trending?type=news&window=week&limit=20"

# Get editorially curated active featured items
curl -X GET "http://localhost:5000/api/v1/discovery/featured"

# Get content recommendations with explainability reasons
curl -X GET "http://localhost:5000/api/v1/discovery/recommendations?limit=10" \
  -H "Authorization: Bearer $USER_TOKEN"
```

### 35. Breaking News with Active Window (Step 4)
Retrieve active breaking news articles filtered by current publication status and explicit validity window:

```bash
curl -X GET "http://localhost:5000/api/v1/news/breaking?limit=10"
```

### 36. Continue Listening, Continue Reading & History (Step 4)
Resume in-progress podcasts, audio tracks, and digital books:

```bash
# Get continue listening items
curl -X GET "http://localhost:5000/api/v1/users/me/continue-listening?limit=10" \
  -H "Authorization: Bearer $USER_TOKEN"

# Get continue reading books
curl -X GET "http://localhost:5000/api/v1/users/me/continue-reading?limit=10" \
  -H "Authorization: Bearer $USER_TOKEN"

# Get full reading history
curl -X GET "http://localhost:5000/api/v1/users/me/reading-history?page=1&pageSize=20" \
  -H "Authorization: Bearer $USER_TOKEN"
```

### 37. Content Reporting & Admin Moderation Queue (Step 4)
Users report problematic content, and moderators/admins inspect and resolve the moderation queue:

```bash
# 1. User reports content
curl -X POST "http://localhost:5000/api/v1/reports" \
  -H "Authorization: Bearer $USER_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "contentType": "NewsArticle",
    "contentId": "ARTICLE_ID",
    "reason": "Misinformation",
    "details": "Factual inaccuracy reported in article body."
  }'

# 2. Moderator checks admin moderation queue
curl -X GET "http://localhost:5000/api/v1/admin/moderation?status=Pending&page=1&pageSize=20" \
  -H "Authorization: Bearer $ADMIN_TOKEN"

# 3. Moderator resolves report
curl -X POST "http://localhost:5000/api/v1/admin/moderation/REPORT_ID/decision" \
  -H "Authorization: Bearer $ADMIN_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "status": "Approved",
    "notes": "Reviewed and verified accurate by editorial team."
  }'
```

### 38. Advanced Multi-Filter Search (Step 4)
Cross-content search with type, category, tag, creator, and date range filters:

```bash
curl -X GET "http://localhost:5000/api/v1/search?q=Clean+Energy&type=news&category=news-politics&sort=trending&page=1&pageSize=20"
```

---

## 10. Media Processing Pipeline (Step 3)

The Arabic Diraco backend features an enterprise-grade media processing and streaming pipeline designed for high concurrency:

```
┌─────────────────┐       ┌──────────────────────┐       ┌────────────────────────┐
│  Client Upload  │ ───>  │  UploadsController   │ ───>  │   IStorageService      │
│  (multipart)    │       │  - Moderation Check  │       │  - Local / S3 / MinIO  │
└─────────────────┘       │  - Quota Validation  │       └───────────┬────────────┘
                          └──────────┬───────────┘                   │
                                     │ (Enqueue)                     ▼
                                     ▼                   ┌────────────────────────┐
                          ┌──────────────────────┐       │   Background Worker    │
                          │ IMediaProcessingQueue│ ───>  │ - Duration & Bitrate   │
                          │ (Bounded Channel)    │       │ - 100-pt Waveform      │
                          └──────────────────────┘       │ - Image Thumbnails     │
                                                         │ - Status -> Ready      │
                                                         └────────────────────────┘
```

1. **Storage Abstraction (`IStorageService`)**:
   - `LocalStorageService`: Deterministic hierarchical storage paths (`uploads/audio/2026/09/`) with HMAC-SHA256 time-limited signed URL generation.
   - `S3StorageService`: Fully S3-compatible for AWS S3, MinIO, and Cloudflare R2 with pre-signed GET/PUT URLs.
2. **Background Ingestion Queue (`IMediaProcessingQueue`)**:
   - High-throughput asynchronous producer/consumer queue built on `System.Threading.Channels.Channel<Guid>`.
   - `MediaProcessingBackgroundWorker` runs as a hosted service continuously dequeuing and processing files without blocking upload requests.
3. **Audio Processing Pipeline (`IAudioProcessor`)**:
   - Automatic discovery and orchestration of `ffmpeg` and `ffprobe` if installed on host.
   - Built-in zero-dependency managed audio parser for MP3/ID3v2 headers, extracting duration, bitrate, sample rate, and audio channel count without external tools.
   - Generates 100-point normalized audio amplitude waveform preview for client players.
4. **Image Processing Pipeline (`IImageProcessor`)**:
   - Binary inspection of PNG, JPEG, and GIF headers for width/height dimension resolution.
   - Produces thumbnail (`300px`) and medium (`800px`) variants for cover artwork.
5. **Byte-Range Streaming**:
   - `GET /api/v1/media/{id}/stream` and `GET /api/v1/episodes/{id}/audio` support standard RFC 7233 `Range: bytes=start-end` requests (`HTTP 206 Partial Content`) enabling instant scrubbing and seekable playback in browsers and native apps.
6. **Integrity & Moderation Guardrails**:
   - Executable payload inspection blocks malicious binaries (`MZ` DOS / `PE` headers).
   - Unready media gating: content entities (Podcasts, Episodes, Books, Audio Tracks) reject publishing if their referenced media files have not finished processing (`MediaStatus.Ready`).

---

## 11. Content, Discovery & Creator Infrastructure (Step 4)

Step 4 extends Arabic Diraco into an advanced multi-format content, creator, and discovery ecosystem:

```
┌─────────────────────────────────────────────────────────────────────────────────────────┐
│                              ARABIC DIRACO DISCOVERY & CREATOR ENGINE                          │
└─────────────────────────────────────────────────────────────────────────────────────────┘
        │                                  │                                  │
        ▼                                  ▼                                  ▼
┌───────────────────────┐      ┌───────────────────────┐      ┌──────────────────────────┐
│   Trending Engine     │      │  Comment Moderation   │      │   Creator Verification   │
│ - Multi-factor weight │      │ - Content Length      │      │ - Human-governed review  │
│   (views/likes/saves) │      │ - Prohibited Words    │      │ - Never auto-granted on  │
│ - Gravity decay:      │      │ - Rapid Rate Limits   │      │   follower count alone   │
│   Score/(ageHours+2)^1.5│    │ - Repetitive Patterns │      │ - Full audit trail notes │
└───────────────────────┘      └───────────────────────┘      └──────────────────────────┘
```

1. **Multi-Factor Trending Score Algorithm (`ITrendingService`)**:
   - Computes weighted engagement score:
     $$\text{Base Score} = (\text{Views/Plays} \times 1.0) + (\text{Likes} \times 3.0) + (\text{Saves} \times 2.0) + (\text{Comments} \times 2.0)$$
   - Applies gravity-based recency decay:
     $$\text{Trending Score} = \frac{\text{Base Score}}{(\text{Age in Hours} + 2)^{1.5}}$$
   - High-performance caching layer with 10-minute TTL and window-based query evaluation (`day`, `week`, `month`, `all`).

2. **Rule-Based Comment Moderation (`ICommentModerationService`)**:
   - Inspects incoming comment text against prohibited/hate/spam vocabulary dictionaries.
   - Enforces length limits (1 to 2,000 characters).
   - Prevents rapid-fire comment flooding (enforces maximum 5 comments in 60 seconds per user).
   - Flags repetitive character spam (e.g., 20+ repeated identical characters).

3. **Creator Profile & Dashboard System (`CreatorService`)**:
   - Public creator profile listings and username-based lookup (`/api/v1/creators/{username}`).
   - Comprehensive creator dashboard returning aggregated lifetime plays, views, follower counts, and top-performing content across all media types.
   - Content management endpoint (`/api/v1/creators/me/content`) filtering by content type, publication status, date, and query.

4. **Creator Verification Workflow**:
   - Verification status state machine: `None` $\rightarrow$ `Pending` $\rightarrow$ `Verified` / `Rejected`.
   - **Strict Rule**: Creator verification is strictly human-governed by administrators and editors. Verification is never auto-granted solely on follower count.
   - Admin moderation queue and endpoints (`POST /api/v1/admin/creators/{id}/verify`, `POST /api/v1/admin/creators/{id}/reject`) requiring review notes.

5. **Universal Bookmarking (`SavedItem`) & Follow System**:
   - `SavedItem` entity with unique composite constraints `(UserId, ContentType, ContentId)` preventing duplicate bookmarks.
   - Follow system for Creators, Podcasts, and Radio Stations with idempotent follow/unfollow operations.

6. **In-Process Domain Event System (`IDomainEventDispatcher`)**:
   - Decoupled domain events (`CommentCreatedEvent`, `ContentLikedEvent`, `CreatorFollowedEvent`, `ContentReportedEvent`, `VerificationRequestedEvent`, `VerificationStatusChangedEvent`).
   - Dispatches async notifications via `INotificationService` and writes tamper-evident audit logs via `IAuditService`.

---

## 12. Testing Suite

The codebase includes comprehensive unit and integration test suites with **60 passing tests**:
- **`tests/ArabicDiraco.UnitTests`**: Tests business logic, token rotation, BCrypt hashing, media moderation, upload quotas, audio waveform computation, trending scoring with recency decay, comment moderation rules, domain event dispatching, and channel queues (**27 passing tests**).
- **`tests/ArabicDiraco.IntegrationTests`**: End-to-end integration tests using `WebApplicationFactory<Program>` with isolated in-memory test databases (**33 passing tests**):
  1. User registration & JWT login
  2. News publishing workflow & authorization gating
  3. Creator podcast & episode creation
  4. Audio file upload validation & storage metadata
  5. Radio station directory CRUD
  6. Book & chapter creation and reading
  7. Playlist creation, item addition, and reordering
  8. Content like/unlike operations
  9. Cross-domain unified search
  10. Health check and error handling middleware
  11. Unified media upload with metadata and visibility
  12. Upload status and audio waveform inspection
  13. HTTP Range streaming with 206 Partial Content
  14. Private media access authorization rules
  15. Creator media library pagination and storage usage
  16. Creator playback milestone tracking and listener analytics
  17. Episode direct audio streaming with range support
  18. Secure book file downloads with range support
  19. Media item deletion and object storage purge
  20. Creator profile creation, update, dashboard, and public lookup
  21. Creator verification request and administrative approval workflow
  22. Social follow and unfollow for creators with duplicate prevention
  23. Social likes across multi-format media (articles, podcasts, tracks, books)
  24. Saved items & bookmarks workflow (save, list, remove)
  25. Collections CRUD and multi-content item management
  26. Rule-based comment moderation (spam rejection, clean comment creation, edit, delete)
  27. Discovery feed, trending with decay, and curated featured content
  28. Advanced multi-filter search (type, category, tags, creator) and active breaking news window
  29. Content reporting and administrative moderation queue resolution
  30. Security isolation verifying users cannot modify or delete others' content

### Running Tests:
```bash
# Run all 60 tests in the solution
dotnet test ArabicDiraco.slnx

# Run unit tests only (27 tests)
dotnet test tests/ArabicDiraco.UnitTests/ArabicDiraco.UnitTests.csproj

# Run integration tests only (33 tests)
dotnet test tests/ArabicDiraco.IntegrationTests/ArabicDiraco.IntegrationTests.csproj
```

---

## 13. Architecture & Project Structure

The project strictly follows **Clean Architecture** with four decoupled layers:

```text
ArabicDiraco/
├── src/
│   ├── ArabicDiraco.Domain/             # Pure enterprise business entities, enums, results
│   ├── ArabicDiraco.Application/        # Use cases, interfaces, DTOs, service logic, validation
│   ├── ArabicDiraco.Infrastructure/     # EF Core, PostgreSQL, Redis, MinIO/S3, SignalR, Audio/Image
│   └── ArabicDiraco.Api/                # REST Controllers, Background Workers, Middleware, Program.cs
├── tests/
│   ├── ArabicDiraco.UnitTests/          # Isolated unit tests (Storage, Limits, Moderation, Queue, Scaling)
│   └── ArabicDiraco.IntegrationTests/   # End-to-end integration tests with WebApplicationFactory
├── Dockerfile                 # Multi-stage production container build
├── docker-compose.yml         # API + PostgreSQL 16 + Redis 7 + MinIO S3 orchestration
├── .env.example               # Complete environment variable template
└── README.md                  # Complete platform documentation
```

---

## 14. Step 5 — Production Media Delivery & Scaling

Step 5 upgrades Arabic Diraco to a **production-grade media delivery platform**.

### New Step 5 API Endpoints

#### Resumable Upload (Multipart)
```bash
# 1. Initialize upload session
curl -X POST http://localhost:5000/api/v1/uploads/resumable \
  -H "Authorization: Bearer <token>" \
  -H "Content-Type: application/json" \
  -d '{"fileName":"episode.mp3","contentType":"audio/mpeg","fileSizeBytes":52428800}'

# 2. Upload part 1
curl -X PUT http://localhost:5000/api/v1/uploads/resumable/<uploadId>/parts/1 \
  -H "Authorization: Bearer <token>" \
  -F "file=@chunk1.bin"

# 3. Complete assembly
curl -X POST http://localhost:5000/api/v1/uploads/resumable/<uploadId>/complete \
  -H "Authorization: Bearer <token>" \
  -H "Content-Type: application/json" \
  -d '{}'

# 4. Abort session
curl -X DELETE http://localhost:5000/api/v1/uploads/resumable/<uploadId> \
  -H "Authorization: Bearer <token>"
```

#### Media Detail & Streaming
```bash
# Full media detail (manifest, versions, streaming info)
curl http://localhost:5000/api/v1/media/<id>

# Processing status
curl http://localhost:5000/api/v1/media/<id>/status

# Stream with range support
curl -H "Range: bytes=0-1048575" http://localhost:5000/api/v1/media/<id>/stream

# Signed download URL
curl http://localhost:5000/api/v1/media/<id>/download \
  -H "Authorization: Bearer <token>"

# Replace media (zero downtime)
curl -X PUT http://localhost:5000/api/v1/media/<id>/replace \
  -H "Authorization: Bearer <token>" \
  -F "file=@new_version.mp3" \
  -F "notes=Updated audio quality"
```

#### Storage Quota
```bash
curl http://localhost:5000/api/v1/creators/me/storage \
  -H "Authorization: Bearer <creator-token>"
# → {"usedBytes":12345678,"limitBytes":53687091200,"remainingBytes":53674745522}
```

#### Admin Media Management
```bash
# List all media (admin)
curl http://localhost:5000/api/v1/admin/media?page=1&pageSize=20 \
  -H "Authorization: Bearer <admin-token>"

# Media detail with job history
curl http://localhost:5000/api/v1/admin/media/<id> \
  -H "Authorization: Bearer <admin-token>"

# Trigger reprocessing
curl -X POST http://localhost:5000/api/v1/admin/media/<id>/reprocess \
  -H "Authorization: Bearer <admin-token>"

# Platform storage analytics
curl http://localhost:5000/api/v1/admin/storage \
  -H "Authorization: Bearer <admin-token>"
```

#### Kubernetes Readiness Probe
```bash
curl http://localhost:5000/health/ready
# → {"status":"healthy","checks":{"database":{"status":"healthy"},...}}
```

### Storage Role Quotas

| Role | Quota |
|------|-------|
| User | 5 GB |
| Creator | 50 GB |
| Editor / Journalist | 100 GB |
| Admin / SuperAdmin | 1 TB |

### ABR Bitrate Tiers (no upscaling)

| Source Bitrate | Available Tiers |
|----------------|----------------|
| ≤ 64 kbps | `[32–64]` |
| 96 kbps | `[64, 96]` |
| 128 kbps | `[64, 128]` |
| 256 kbps | `[64, 128, 256]` |
| ≥ 320 kbps | `[64, 128, 256]` |

### Step 5 Environment Variables

Add to `.env` / `.env.example`:
```env
CDN_BASE_URL=https://cdn.diraco.com
STORAGE_PUBLIC_BASE_URL=https://storage.diraco.com
FFMPEG_PATH=/usr/bin/ffmpeg
UPLOADS__REQUIREKNOWNSIGNATURES=true
STORAGE__QUOTAS__CREATORGB=50
STORAGE__QUOTAS__USERGB=5
```

### Test Coverage (Cumulative)

```bash
# Run all 112 tests
dotnet test ArabicDiraco.slnx

# Run unit tests only (53 tests — includes 26 new Step 5 tests)
dotnet test tests/ArabicDiraco.UnitTests/ArabicDiraco.UnitTests.csproj

# Run integration tests only (59 tests — includes 26 new Step 5 tests)
dotnet test tests/ArabicDiraco.IntegrationTests/ArabicDiraco.IntegrationTests.csproj
```

---

## 📄 License
Proprietary — Arabic Diraco. All rights reserved.
