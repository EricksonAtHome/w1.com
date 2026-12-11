# Runbook: Background Worker & Transcoding Failure

## 1. Symptoms & Alerts
- Alert: `MediaQueueBacklogHigh` (> 100 queued jobs waiting > 10 minutes)
- Alert: `DeadLetterRateSpike` (> 5 jobs entering DEAD_LETTER status)
- Alert: `StuckJobReclamationTriggered`
- Users reporting media uploads stay in "PROCESSING" indefinitely

## 2. Diagnostics
1. **Inspect Queue Statistics**:
   ```bash
   curl -H "Authorization: Bearer <ADMIN_TOKEN>" https://api.diraco.com/api/v1/admin/jobs/stats
   ```
2. **Inspect Dead-Letter Jobs**:
   ```bash
   curl -H "Authorization: Bearer <ADMIN_TOKEN>" https://api.diraco.com/api/v1/admin/jobs/dead-letter
   ```
3. **Check Worker Logs**:
   ```bash
   kubectl logs -l app=arabicdiraco-api --tail=200 | grep "MediaProcessingBackgroundWorker"
   ```

## 3. Mitigation & Recovery
1. **Reclaim Stuck Jobs**:
   - The supervisor worker runs `ReclaimStuckJobsAsync` every 60 seconds automatically. Any job with no heartbeat for 60s is reset to `QUEUED`.
2. **Retry Dead-Letter Jobs (After Fixing Cause)**:
   ```bash
   # Retry individual failed job with high priority
   curl -X POST -H "Authorization: Bearer <ADMIN_TOKEN>" https://api.diraco.com/api/v1/admin/jobs/{jobId}/retry
   ```
3. **Scale Worker Processing Capacity**:
   - Increase replica count of worker containers:
     ```bash
     kubectl scale deployment arabicdiraco-worker -n production --replicas=8
     ```
