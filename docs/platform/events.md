# Platform events (DIRACO 3.0 §16, phase G5)

Modules tell the rest of the platform what happened by publishing **events**. An event is written in the same database
transaction as the change it describes (the transactional outbox), so it exists if and only if the change was saved.
A background worker then hands it to every **consumer** that listens for its type, retries failures and keeps a
record of each delivery.

A delivered event means a consumer handled it. It never means money moved: a `ledger.entry.posted` event says an entry
was posted in the ledger, nothing about a bank.

## Pieces

| Piece | Where |
|---|---|
| Catalogue of event types: type, version, source, classification, JSON Schema (draft-07) of the data | `src/ArabicDiraco.Application/Events/event-catalogue.json` (embedded in the API) |
| Catalogue loader and validator (NJsonSchema) | `Events/PlatformEventCatalogue.cs` |
| Publishing: `PlatformEvents.Stage` / `StageOnceAsync` | `Events/PlatformEvents.cs` |
| Delivery: claim with a lease, one delivery per consumer, retries, dead letters | `Events/PlatformEventProcessor.cs`, run by `Api/BackgroundServices/OutboxProcessingWorker.cs` |
| Reading, replay, permissions | `Events/PlatformEventService.cs`, `Api/Controllers/v1/PlatformEventsController.cs` (`/api/v1/platform/events`) |
| Tables | `OutboxMessages` (one row per event), `OutboxDeliveries` (one row per event and consumer) |
| Migration and database guards | `CmsMigrator` migration `20261211_10_event_registry` |
| Admin page | Developers → Event log (`/events`) |
| SDK | `client.events` (`packages/arabicdiraco-sdk-typescript/src/events.ts`) |

## Event types today

| Type | Source | Classification | Published when |
|---|---|---|---|
| `user.registered` v1 | identity | personal | Someone registers with email and password |
| `product.created` v1 | products | internal | A product is added to the registry |
| `product.status_changed` v1 | products | internal | A product's status changes (draft, live, maintenance, retired) |
| `ledger.entry.posted` v1 | ledger | financial | A journal entry is posted |
| `ledger.entry.reversed` v1 | ledger | financial | A reversing entry is posted |
| `approval.decided` v1 | governance | internal | Someone approves or rejects an approval request |
| `content.article.published` v1 | content | public | An article becomes published (new or changed from another status) |
| `content.episode.published` v1 | content | public | A podcast episode becomes published |
| `technology.project.approved` v1 | technology | internal | A technology project is approved for integration |

An approval and what it caused share a **correlation id** (`approval:{requestId}`), so the Event log can show the vote
and the posting it led to together.

## Rules the code enforces

- **Schemas are strict.** Data must match its type's schema (no extra fields); otherwise staging throws and the change
  itself is not saved. Unknown types and versions are refused.
- **What happened can't be edited.** Database triggers refuse any change to an event's id, type, version, data, time,
  source, correlation, actor or key; only delivery state may change. Deleting old events (retention) stays possible.
- **At most one event per idempotency key and type**, enforced by a unique index; `StageOnceAsync` returns the existing
  event instead of adding a second.
- **One delivery per event and consumer** (unique index). A consumer gets an event until it succeeds once; after that
  it is never sent again unless someone replays it.
- **Two API instances can run side by side**: an event is claimed with a two-minute lease and an optimistic
  concurrency token, so only one worker delivers it at a time.
- **Retries** wait 5 s, 10 s, 20 s … up to 1 hour between attempts (±20 % jitter). After `MaxAttempts` (8 by default) the
  delivery becomes a **dead letter** and is not tried again on its own.
- **Replay** of a dead letter needs a reason of 10–500 characters, is audited (`events.delivery.replay`), and is refused
  while the event is being delivered. People who may not replay directly can ask through an approval request
  (`events.replay`, medium impact); the replay then runs once someone else approves.
- **Who sees what**: `platform-events` read shows the log. Personal and financial data, the actor and the idempotency
  key are only shown to people with manage; others see that the data is hidden.

## Adding an event type

1. Add an entry to `event-catalogue.json` with a JSON Schema for `data`. Keep `additionalProperties: false`.
2. Publish it where the change is made, before `SaveChanges`:
   `PlatformEvents.Stage(db, "invoice.issued", 1, new { invoiceId, ... }, actorUserId: userId, correlationId: ...)`.
3. Add a unit test that the catalogue accepts a real payload, and an integration test that the event is written.

To change the data of an existing type, add a **new version** next to the old one; old events keep their old version.
Mark the old one `"deprecated": true` once nothing publishes it.

## Adding a consumer

Implement `IPlatformEventConsumer` (a stable name, which types it handles, `HandleAsync`) and register it as a singleton
in `Application/DependencyInjection.cs`. `HandleAsync` runs in its own service scope; throw to fail the attempt.
Consumers must tolerate getting the same event twice (the event id is stable), because a worker can stop after the work
was done but before the success was saved.

Consumers are code, reviewed like any other change. None can be added from the admin.

Today one consumer exists: `developer-webhooks`, which queues public events for developer webhook subscriptions.

## Not done yet

See `docs/autonomous/KNOWN_ISSUES.md`: webhook subscriptions don't check event names against the catalogue, and
internal events have no consumers yet (they are kept as history until a module needs them).
