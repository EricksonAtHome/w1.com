# Runbook: Security Incident Response & Account Compromise

## 1. Trigger Conditions
- Alert: `TokenReuseDetected` (stolen refresh token submitted)
- Alert: `BruteForceAuthDetected` (> 100 failed logins in 5 minutes against single IP or user)
- Suspected compromised admin/creator credentials or active credential stuffing campaign

## 2. Immediate Containment Procedures
1. **Emergency Revocation of User Sessions**:
   - For an affected user or admin:
     ```bash
     # User self-service or admin emergency invocation
     curl -X POST -H "Authorization: Bearer <TOKEN>" https://api.diraco.com/api/v1/users/me/security/revoke-all
     ```
2. **Block Offending IP Addresses at WAF**:
   ```bash
   # Add IP to Cloudflare WAF block list
   curl -X POST "https://api.cloudflare.com/client/v4/zones/{ZONE_ID}/firewall/access_rules/rules" \
        -H "Authorization: Bearer <CF_TOKEN>" \
        -H "Content-Type: application/json" \
        -d '{"mode":"block","configuration":{"target":"ip","value":"<ATTACKER_IP>"},"notes":"Security Incident"}'
   ```
3. **Lock / Suspend Compromised Accounts**:
   ```sql
   UPDATE "Users" SET "Status" = 2 WHERE "Email" = 'victim@example.com'; -- Status 2 = Suspended
   ```

## 3. Investigation & Forensic Audit
1. **Query Immutable Audit Logs**:
   ```sql
   SELECT "TimestampUtc", "UserId", "Action", "EntityType", "EntityId", "MetadataJson"
   FROM "AuditLogs"
   WHERE "UserId" = '<USER_ID>' OR "Action" LIKE 'SecurityAlert_%'
   ORDER BY "TimestampUtc" DESC
   LIMIT 100;
   ```
2. **Review Abuse Events**:
   ```sql
   SELECT "TimestampUtc", "IpAddress", "EventType", "Severity", "PayloadJson"
   FROM "AbuseEvents"
   ORDER BY "TimestampUtc" DESC
   LIMIT 100;
   ```

## 4. Secret & Key Rotation
- If JWT Secret was exposed:
  1. Generate new 32+ byte cryptographic secret.
  2. Update secret in cloud provider secret vault.
  3. Perform zero-downtime rolling restart. All active access tokens will immediately be invalidated and users must re-authenticate.
