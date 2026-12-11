# API Example: Creator Metadata Export

### Request
```http
GET /api/v1/creators/me/export HTTP/1.1
Host: api.diraco.com
Authorization: Bearer <creator_jwt>
```

### Response
```http
HTTP/1.1 200 OK
Content-Type: application/json

{
  "creatorId": "48b16c80-c213-4371-bfbe-5530a6125026",
  "displayName": "Sarah Jenkins",
  "handle": "sarah_tech",
  "bio": "Tech journalist & podcast host covering AI and open platforms.",
  "followersCount": 1250,
  "articles": [],
  "podcasts": [],
  "episodes": [],
  "audioTracks": [],
  "playlists": [],
  "analyticsSummary": {
    "totalArticles": 0,
    "totalPodcasts": 0,
    "totalEpisodes": 0,
    "totalAudioTracks": 0,
    "exportedAtUtc": "2026-09-12T17:30:00Z"
  }
}
```
