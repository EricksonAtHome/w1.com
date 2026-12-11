# API Example: Webhooks Dispatch & Verification

### Incoming Webhook Request
```http
POST /webhooks/callback HTTP/1.1
Host: client.example.com
Content-Type: application/json
X-ArabicDiraco-Event-ID: evt_87361524
X-ArabicDiraco-Signature: t=1789238400,v1=5d41402abc4b2a76b9719d911017c592efc360814

{
  "id": "evt_87361524",
  "type": "episode.published",
  "version": "1",
  "createdAt": "2026-09-12T17:00:00Z",
  "data": {
    "id": "6f254b42-d6d7-46f0-b964-6d9b049d115e",
    "podcastId": "c0926713-1f19-48e0-a7d5-d05b8a6a6821",
    "title": "Audio Engineering Horizons"
  }
}
```
