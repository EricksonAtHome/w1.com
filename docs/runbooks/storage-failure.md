# Runbook: Cloud Object Storage Failure & Quota Exceeded

## 1. Symptoms & Alerts
- Alert: `MediaUploadFailures` (> 5% of uploads failing)
- Alert: `Storage5xxErrors`
- Clients receiving 500 on `POST /api/v1/uploads/audio` or multipart upload initialization
- S3 / GCS returning `SlowDown`, `ServiceUnavailable`, or `AccessDenied`

## 2. Diagnostics
1. **Check Cloud Provider Status**:
   - Verify AWS S3 / Google Cloud Storage health dashboard in the target region.
2. **Test Credentials & Bucket Access**:
   ```bash
   aws s3 ls s3://arabicdiraco-media-production/ --region us-east-1
   ```
3. **Inspect Application Error Logs**:
   ```bash
   kubectl logs -l app=arabicdiraco-api --tail=100 | grep "StorageException"
   ```

## 3. Mitigation Procedures
1. **S3 Rate Throttling / Partitioning**:
   - If receiving `503 SlowDown`, ensure upload keys use random prefixes/GUIDs (`uploads/{uuid}/{filename}`) to distribute requests across S3 partitions.
2. **Credential Rotation**:
   - If `AccessDenied`, verify IAM role expiration or update secret in AWS Secrets Manager / Azure Key Vault.
3. **Failover to Secondary Storage Bucket**:
   - Update `Storage__Bucket` and restart API replicas if primary bucket suffers multi-AZ disaster.
