# Runbook: PostgreSQL Database Failure & Connection Saturation

## 1. Symptoms & Alerts
- Alert: `PostgresPrimaryUnreachable`
- Alert: `DbConnectionPoolExhausted`
- `/health/ready` returns 503 with database connectivity error
- Application logs showing `Npgsql.NpgsqlException: Connection refused` or `Timeout waiting for connection pool`

## 2. Immediate Triage & Diagnostics
1. **Verify Database Health**:
   ```bash
   pg_isready -h db.prod.internal -p 5432 -U arabicdiraco_app
   ```
2. **Check Active Connections and Blocking Locks**:
   ```sql
   SELECT count(*), state FROM pg_stat_activity GROUP BY state;
   
   -- Find long-running queries (> 10s)
   SELECT pid, now() - pg_stat_activity.query_start AS duration, query, state
   FROM pg_stat_activity
   WHERE (now() - pg_stat_activity.query_start) > interval '10 seconds'
     AND state != 'idle';
   ```
3. **Inspect DB Resource Utilization**:
   - Check CPU, Memory, Disk IOPS, and Storage Volume free space on RDS/Cloud SQL console.

## 3. Mitigation Procedures
1. **Kill Runaway Queries**:
   ```sql
   SELECT pg_cancel_backend(pid); -- Graceful cancel
   SELECT pg_terminate_backend(pid); -- Force termination if hung
   ```
2. **Automated Primary Failover**:
   - If primary node is unresponsive, trigger managed failover to the synchronous standby replica via Cloud Console / patroni:
     ```bash
     patronictl -c /etc/patroni/arabicdiraco.yml failover
     ```
3. **Restore from Point-in-Time Backup (PITR)**:
   - In the event of data corruption, initiate PITR restore to a dedicated recovery instance.
   - Point application connection string to restored database once verified.
