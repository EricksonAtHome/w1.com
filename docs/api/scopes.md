# API Permission Scopes

Arabic Diraco enforces least-privilege scope authorization across all developer credentials.

| Scope | Category | Description |
|---|---|---|
| `news:read` | Content | Read published articles, categories, and tags |
| `news:write` | Content | Create, update, or archive articles (Editorial) |
| `podcasts:read` | Audio | Read public podcasts and published episodes |
| `podcasts:write` | Audio | Create and manage creator podcasts and episodes |
| `audio:read` | Audio | Stream tracks and read music/audio metadata |
| `audio:write` | Audio | Upload and manage creator audio tracks |
| `books:read` | Literature | Read books, chapters, and bookmarks |
| `books:write` | Literature | Publish and manage creator books |
| `radio:read` | Broadcast | Read radio station directories and schedules |
| `creator:read` | Identity | Read public creator profile information |
| `creator:write` | Identity | Update creator profile, bio, and channel settings |
| `media:upload` | Media | Upload media files and raw binaries |
| `media:read` | Media | Inspect media transcode status and manifests |
| `media:delete` | Media | Delete uploaded media assets |
| `playlists:read` | Library | Read playlists and curated collections |
| `playlists:write` | Library | Create, modify, or delete user playlists |
| `analytics:read` | Insights | Retrieve content consumption metrics and audience rollups |
| `webhooks:manage` | Developer | Register, modify, or rotate webhook endpoints |
| `developer:manage`| Developer | Create and manage applications and credentials |
| `payments:read` | Finance | Read user receipts and transaction history |
