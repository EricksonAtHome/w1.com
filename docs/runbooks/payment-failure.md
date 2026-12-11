# Runbook: Payment Gateway & Payout Processing Failure

## 1. Symptoms & Alerts
- Alert: `PaymentWebhookFailures` (> 2% failure rate)
- Alert: `StripeApiUnreachable`
- Users reporting subscriptions not activating after checkout
- Creator payout batch job failing

## 2. Diagnostics
1. **Check Payment Webhook Health**:
   ```bash
   kubectl logs -l app=arabicdiraco-api --tail=100 | grep "StripeWebhook"
   ```
2. **Verify Stripe Status**:
   - Inspect status.stripe.com and Stripe Dashboard Webhooks panel for failed deliveries.
3. **Verify Reconciliation Job**:
   - Check logs of `ReconciliationService` for subscription discrepancies:
     ```bash
     kubectl logs -l app=arabicdiraco-api --tail=100 | grep "Reconciliation"
     ```

## 3. Mitigation & Recovery
1. **Webhook Replay**:
   - From Stripe Dashboard -> Webhooks -> Select failed events -> Click "Resend".
   - All webhook processors in Arabic Diraco are strictly **idempotent** and safe for replay.
2. **Re-run Subscription Reconciliation**:
   - The scheduled reconciliation job will automatically detect active Stripe subscriptions without local active records and reconcile them safely.
3. **Ledger Consistency Verification**:
   - Verify that all transactions balance (`SUM(Amount) == 0` for double-entry ledger).
