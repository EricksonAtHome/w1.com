# Runbook: Redis Cache & Distributed Lock Failure

## 1. Symptoms & Alerts
- Alert: `RedisConnectionFailed`
- Alert: `RedisMemoryUsageHigh` (> 90% maxmemory)
- Logs containing `StackExchange.Redis.RedisConnectionException`
- Increased latency on home feed and recommendation generation due to cache bypass

## 2. Diagnostics
1. **Ping Redis Server**:
   ```bash
   redis-cli -h redis.prod.internal -p 6379 -a "<PASSWORD>" ping
   ```
2. **Check Memory Usage & Eviction**:
   ```bash
   redis-cli -h redis.prod.internal -p 6379 -a "<PASSWORD>" info memory
   ```
3. **Verify Slowlog**:
   ```bash
   redis-cli -h redis.prod.internal -p 6379 -a "<PASSWORD>" slowlog get 10
   ```

## 3. Mitigation & Recovery
1. **Graceful Fallback Mode**:
   - The Arabic Diraco application architecture treats Redis as a non-fatal cache. When Redis is down, services transparently fall back to direct database reads with local in-memory fallback.
2. **Clear Stale or Large Cache Keys**:
   ```bash
   # Flush cache database if poisoned (DB 0 is cache, avoid flushing session db if separate)
   redis-cli -h redis.prod.internal -n 0 flushdb async
   ```
3. **Failover to Redis Replica**:
   - For AWS ElastiCache / Redis Sentinel:
     ```bash
     redis-cli -p 26379 SENTINEL failover mymaster
     ```
