# Runbook: CDN Edge & Streaming Delivery Failure

## 1. Symptoms & Alerts
- Alert: `CdnCacheHitRateLow` (< 80%)
- Alert: `CdnOrigin5xxErrors`
- Clients unable to stream audio segments (`.m3u8` or `.ts` chunks returning 403 or 504)
- Sudden spike in direct origin bandwidth

## 2. Diagnostics
1. **Test CDN Edge PoP**:
   ```bash
   curl -I https://cdn.diraco.com/media/test-track/index.m3u8
   # Check headers: CF-Cache-Status, x-cache, Age
   ```
2. **Verify Origin Storage & Signed URL Validity**:
   - Inspect whether signed tokens or CDN key signatures have expired or drifted in time.
3. **Check Cloudflare / Fastly Status**:
   - Verify provider status page for network routing anomalies.

## 3. Mitigation
1. **Purge Poisoned CDN Cache**:
   ```bash
   # Via Cloudflare API / CLI: purge broken asset
   curl -X POST "https://api.cloudflare.com/client/v4/zones/{ZONE_ID}/purge_cache" \
        -H "Authorization: Bearer <CF_API_KEY>" \
        -H "Content-Type: application/json" \
        -d '{"files":["https://cdn.diraco.com/media/..."]}'
   ```
2. **Bypass CDN / Direct Origin Failover**:
   - Update `Cdn__BaseUrl` to point to origin load balancer temporarily if CDN edge has global outage.
