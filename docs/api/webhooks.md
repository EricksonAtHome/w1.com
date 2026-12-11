# Webhook Architecture & Event Delivery

Arabic Diraco provides asynchronous HTTP callbacks for platform domain events.

## Supported Events
- `article.published`, `article.updated`
- `podcast.created`, `podcast.published`, `episode.published`
- `audio.published`, `book.published`
- `creator.verified`, `comment.created`, `content.removed`
- `payment.completed`, `subscription.created`, `subscription.cancelled`
- `test.event`

## Payload Structure
```json
{
  "id": "evt_9837a4b08d2446a8bfef993411",
  "type": "episode.published",
  "version": "1",
  "createdAt": "2026-09-12T17:00:00Z",
  "data": {
    "id": "4a712f21-bb5c-43f1-b9ea-c4e8e19c9918",
    "podcastId": "c0926713-1f19-48e0-a7d5-d05b8a6a6821",
    "title": "Episode 42: The Future of Media",
    "durationSeconds": 3600
  }
}
```

## Security: HMAC Signature Verification
Every webhook request includes an `X-ArabicDiraco-Signature` header:
```http
X-ArabicDiraco-Signature: t=1789238400,v1=5d41402abc4b2a76b9719d911017c592efc360814
```
To verify the payload authenticity in Node.js / TypeScript:
```typescript
import crypto from "crypto";

function verifyWebhookSignature(payload: string, header: string, secret: string): boolean {
  const parts = header.split(",");
  const t = parts.find(p => p.startsWith("t="))?.substring(2);
  const v1 = parts.find(p => p.startsWith("v1="))?.substring(3);
  if (!t || !v1) return false;

  const stringToSign = `${t}.${payload}`;
  const expected = crypto.createHmac("sha256", secret).update(stringToSign).digest("hex");
  return crypto.timingSafeEqual(Buffer.from(v1), Buffer.from(expected));
}
```

## Retry Policy
Failed deliveries are automatically retried up to 5 times using exponential backoff:
- **Attempt 1**: Immediate
- **Attempt 2**: 1 minute
- **Attempt 3**: 5 minutes
- **Attempt 4**: 15 minutes
- **Attempt 5**: 30 minutes
- Permanent 4xx errors (400, 401, 403, 404, 422) are not retried.

## SSRF Defense
Arabic Diraco strictly rejects webhooks destined to internal, loopback, or cloud-metadata IP ranges (`127.0.0.0/8`, `10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`, `169.254.169.254`).
