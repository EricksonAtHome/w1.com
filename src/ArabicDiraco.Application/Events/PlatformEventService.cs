using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Events;

/// <summary>
/// The event log (DIRACO 3.0 §16): the catalogue of event types, every published event with its deliveries, the
/// dead-letter list and replay. Reading needs <c>platform-events</c> read; personal and financial payloads need manage;
/// replaying a failed delivery needs update, or an approved <c>events.replay</c> request when update needs approval.
/// A delivered event says only that a consumer handled it: it is never proof that money moved.
/// </summary>
public sealed class PlatformEventService
{
    public const string ReplayOperationKey = "events.replay";
    public const int MinReasonLength = 10, MaxReasonLength = 500;

    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;
    private readonly PlatformEventProcessor _processor;
    private readonly PlatformEventCatalogue _catalogue = PlatformEventCatalogue.Default;

    public PlatformEventService(IApplicationDbContext db, CmsAccessService access, PlatformEventProcessor processor)
    {
        _db = db;
        _access = access;
        _processor = processor;
    }

    public async Task<PlatformEventAccessDto> AccessAsync(CancellationToken ct)
    {
        _access.RequireUserId();
        return new PlatformEventAccessDto(
            await _access.CanAsync(PlatformEventResources.Events, CmsActions.Read, ct),
            await _access.CanAsync(PlatformEventResources.Events, CmsActions.Manage, ct),
            await _access.CanAsync(PlatformEventResources.Events, CmsActions.Update, ct),
            await _access.CanRequestAsync(PlatformEventResources.Events, CmsActions.Update, ct));
    }

    /// <summary>Every event type and version, with the consumers that receive it and how often it was published.</summary>
    public async Task<PlatformEventCatalogueDto> CatalogueAsync(CancellationToken ct)
    {
        await _access.RequireAsync(PlatformEventResources.Events, CmsActions.Read, ct);
        var counts = await _db.OutboxMessages.AsNoTracking()
            .GroupBy(m => new { m.Type, m.Version })
            .Select(g => new { g.Key.Type, g.Key.Version, Count = g.Count(), Last = g.Max(m => m.OccurredAtUtc) })
            .ToListAsync(ct);
        var types = _catalogue.Events
            .OrderBy(e => e.Source).ThenBy(e => e.Type).ThenBy(e => e.Version)
            .Select(e =>
            {
                var count = counts.FirstOrDefault(c => c.Type == e.Type && c.Version == e.Version);
                return new PlatformEventTypeDto(e.Type, e.Version, e.Title, e.Description, e.Source, e.Classification,
                    _catalogue.ClassificationLabels.GetValueOrDefault(e.Classification, e.Classification), e.Deprecated, e.IsPublic,
                    (JsonObject)e.SchemaJson.DeepClone(), _processor.Consumers.Where(c => c.Handles(e)).Select(c => c.Name).ToList(),
                    count?.Count ?? 0, count?.Last);
            })
            .ToList();
        var unknown = counts.Where(c => _catalogue.Find(c.Type, c.Version) is null)
            .Select(c => new PlatformUnknownEventTypeDto(c.Type, c.Version, c.Count, c.Last)).ToList();
        return new PlatformEventCatalogueDto(types,
            PlatformEventClassifications.All.Select(k => new PlatformEventLabelDto(k, _catalogue.ClassificationLabels.GetValueOrDefault(k, k))).ToList(),
            unknown);
    }

    /// <summary>The consumers installed in this build, with their delivery totals.</summary>
    public async Task<IReadOnlyList<PlatformEventConsumerDto>> ConsumersAsync(CancellationToken ct)
    {
        await _access.RequireAsync(PlatformEventResources.Events, CmsActions.Read, ct);
        var totals = await _db.OutboxDeliveries.AsNoTracking()
            .GroupBy(d => new { d.Consumer, d.Status })
            .Select(g => new { g.Key.Consumer, g.Key.Status, Count = g.Count() })
            .ToListAsync(ct);
        int Count(string consumer, string status) => totals.Where(t => t.Consumer == consumer && t.Status == status).Sum(t => t.Count);
        var installed = _processor.Consumers.Select(c => new PlatformEventConsumerDto(c.Name, c.Description, Math.Clamp(c.MaxAttempts, 1, 50), true,
            _catalogue.Events.Where(c.Handles).Select(e => $"{e.Type}@{e.Version}").ToList(),
            Count(c.Name, PlatformDeliveryStatuses.Succeeded), Count(c.Name, PlatformDeliveryStatuses.Pending), Count(c.Name, PlatformDeliveryStatuses.DeadLetter)));
        // Consumers that have deliveries on record but are no longer part of this build.
        var gone = totals.Select(t => t.Consumer).Distinct().Where(n => _processor.Consumers.All(c => c.Name != n))
            .Select(n => new PlatformEventConsumerDto(n, "No longer installed.", 0, false, Array.Empty<string>(),
                Count(n, PlatformDeliveryStatuses.Succeeded), Count(n, PlatformDeliveryStatuses.Pending), Count(n, PlatformDeliveryStatuses.DeadLetter)));
        return installed.Concat(gone).ToList();
    }

    /// <summary>Health of the outbox: events by status, the oldest waiting event, failed deliveries.</summary>
    public async Task<PlatformEventStatsDto> StatsAsync(CancellationToken ct)
    {
        await _access.RequireAsync(PlatformEventResources.Events, CmsActions.Read, ct);
        var now = DateTime.UtcNow;
        var byStatus = await _db.OutboxMessages.AsNoTracking().GroupBy(m => m.Status)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var oldestPending = await _db.OutboxMessages.AsNoTracking().Where(m => m.Status == PlatformEventStatuses.Pending)
            .OrderBy(m => m.OccurredAtUtc).Select(m => (DateTime?)m.OccurredAtUtc).FirstOrDefaultAsync(ct);
        var last = await _db.OutboxMessages.AsNoTracking().OrderByDescending(m => m.OccurredAtUtc)
            .Select(m => (DateTime?)m.OccurredAtUtc).FirstOrDefaultAsync(ct);
        var since = now.AddHours(-24);
        var deliveries = await _db.OutboxDeliveries.AsNoTracking().GroupBy(d => d.Status)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var failing24h = await _db.OutboxDeliveries.AsNoTracking()
            .CountAsync(d => d.LastError != null && d.LastAttemptAtUtc >= since && d.Status == PlatformDeliveryStatuses.Pending, ct);
        var published24h = await _db.OutboxMessages.AsNoTracking().CountAsync(m => m.OccurredAtUtc >= since, ct);
        return new PlatformEventStatsDto(
            byStatus.Sum(s => s.Count),
            PlatformEventStatuses.All.ToDictionary(s => s, s => byStatus.Where(x => x.Key == s).Sum(x => x.Count)),
            PlatformDeliveryStatuses.All.ToDictionary(s => s, s => deliveries.Where(x => x.Key == s).Sum(x => x.Count)),
            published24h, failing24h,
            oldestPending is { } o ? Math.Max(0, (now - o).TotalSeconds) : null,
            last);
    }

    public async Task<PlatformEventListDto> ListAsync(PlatformEventQuery query, CancellationToken ct)
    {
        await _access.RequireAsync(PlatformEventResources.Events, CmsActions.Read, ct);
        var q = _db.OutboxMessages.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(query.Type)) q = q.Where(m => m.Type == query.Type.Trim());
        if (!string.IsNullOrWhiteSpace(query.Status)) q = q.Where(m => m.Status == query.Status.Trim());
        if (!string.IsNullOrWhiteSpace(query.Source)) q = q.Where(m => m.Source == query.Source.Trim());
        if (!string.IsNullOrWhiteSpace(query.Correlation)) q = q.Where(m => m.CorrelationId == query.Correlation.Trim());
        if (!string.IsNullOrWhiteSpace(query.EventId)) q = q.Where(m => m.EventId == query.EventId.Trim());
        if (!string.IsNullOrWhiteSpace(query.Consumer)) q = q.Where(m => m.Deliveries.Any(d => d.Consumer == query.Consumer.Trim()));
        if (query.FromUtc is { } from) q = q.Where(m => m.OccurredAtUtc >= from);
        if (query.ToUtc is { } to) q = q.Where(m => m.OccurredAtUtc < to);

        var total = await q.CountAsync(ct);
        var pageSize = Math.Clamp(query.PageSize <= 0 ? 50 : query.PageSize, 1, 200);
        var page = Math.Max(1, query.Page);
        var rows = await q.OrderByDescending(m => m.OccurredAtUtc).ThenByDescending(m => m.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(m => new
            {
                m.Id, m.EventId, m.Type, m.Version, m.Source, m.Status, m.OccurredAtUtc, m.CorrelationId, m.Error,
                Deliveries = m.Deliveries.Count(),
                Succeeded = m.Deliveries.Count(d => d.Status == PlatformDeliveryStatuses.Succeeded),
                Dead = m.Deliveries.Count(d => d.Status == PlatformDeliveryStatuses.DeadLetter)
            })
            .ToListAsync(ct);
        var items = rows.Select(r => new PlatformEventSummaryDto(r.Id, r.EventId, r.Type, r.Version, r.Source, ClassificationOf(r.Type, r.Version),
            r.Status, r.OccurredAtUtc, r.CorrelationId, r.Deliveries, r.Succeeded, r.Dead, r.Error)).ToList();
        return new PlatformEventListDto(items, total, page, pageSize);
    }

    /// <summary>One event with its deliveries. Personal and financial payloads are left out unless the reader may manage events.</summary>
    public async Task<PlatformEventDetailDto> GetAsync(string eventId, CancellationToken ct)
    {
        await _access.RequireAsync(PlatformEventResources.Events, CmsActions.Read, ct);
        var message = await _db.OutboxMessages.AsNoTracking().Include(m => m.Deliveries)
            .FirstOrDefaultAsync(m => m.EventId == eventId, ct) ?? throw CmsException.NotFound("The event");
        return await DetailAsync(message, ct);
    }

    /// <summary>Deliveries that gave up, newest first. Each can be replayed.</summary>
    public async Task<IReadOnlyList<PlatformDeadLetterDto>> DeadLettersAsync(string? consumer, string? type, CancellationToken ct)
    {
        await _access.RequireAsync(PlatformEventResources.Events, CmsActions.Read, ct);
        var q = _db.OutboxDeliveries.AsNoTracking().Where(d => d.Status == PlatformDeliveryStatuses.DeadLetter);
        if (!string.IsNullOrWhiteSpace(consumer)) q = q.Where(d => d.Consumer == consumer.Trim());
        if (!string.IsNullOrWhiteSpace(type)) q = q.Where(d => d.OutboxMessage!.Type == type.Trim());
        return await q.OrderByDescending(d => d.DeadLetteredAtUtc).Take(500)
            .Select(d => new PlatformDeadLetterDto(d.Id, d.Consumer, d.Attempts, d.MaxAttempts, d.LastError, d.LastAttemptAtUtc, d.DeadLetteredAtUtc,
                d.ReplayCount, d.OutboxMessage!.EventId, d.OutboxMessage.Type, d.OutboxMessage.Version, d.OutboxMessage.OccurredAtUtc))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Sends a dead-lettered delivery back to its consumer: attempts start again from zero. The consumer must be
    /// idempotent on the event id, so a replay can never apply the same event twice.
    /// </summary>
    public async Task<PlatformEventDetailDto> ReplayAsync(Guid deliveryId, string? reason, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(PlatformEventResources.Events, CmsActions.Update, ct);
        var why = CheckReason(reason);
        var delivery = await LoadReplayableAsync(deliveryId, track: true, ct);
        var message = delivery.OutboxMessage!;
        var before = new { delivery = delivery.Status, attempts = delivery.Attempts, replays = delivery.ReplayCount, @event = message.Status };

        delivery.Status = PlatformDeliveryStatuses.Pending;
        delivery.Attempts = 0;
        delivery.NextAttemptAtUtc = null;
        delivery.DeadLetteredAtUtc = null;
        delivery.ReplayCount++;
        message.Status = PlatformEventStatuses.Pending;
        message.NextRetryAtUtc = null;
        message.DeadLetteredAtUtc = null;
        message.ProcessedAtUtc = null;
        // A worker holding this event with an older version can no longer save over the replay.
        message.LockVersion++;

        CmsAudit.Add(_db, _access.Context, "events.delivery.replay", "platform-event-delivery", delivery.Id.ToString(),
            new { eventId = message.EventId, type = message.Type, version = message.Version, consumer = delivery.Consumer, reason = why },
            before, new { delivery = delivery.Status, attempts = 0, replays = delivery.ReplayCount, @event = message.Status });
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw CmsException.Conflict("EVENT_BUSY", "A worker is handling this event right now. Try again in a moment.");
        }
        return await DetailAsync(message, ct);
    }

    internal async Task<CmsApprovalPlan> PlanReplayAsync(Guid deliveryId, string? reason, CancellationToken ct)
    {
        _access.RequireUserId();
        await _access.RequireAsync(PlatformEventResources.Events, CmsActions.Read, ct);
        if (!await _access.CanRequestAsync(PlatformEventResources.Events, CmsActions.Update, ct)) throw CmsException.Forbidden();
        var why = CheckReason(reason);
        var delivery = await LoadReplayableAsync(deliveryId, track: false, ct);
        var message = delivery.OutboxMessage!;
        return new CmsApprovalPlan(PlatformEventResources.Events, CmsActions.Update,
            $"Replay {message.Type} to {delivery.Consumer}",
            $"Event {message.EventId} gave up after {delivery.Attempts} attempt(s): {CmsText.Truncate(delivery.LastError ?? "no error recorded", 300)} Reason for the replay: {why}",
            new { delivery = delivery.Status, attempts = delivery.Attempts, replays = delivery.ReplayCount },
            new { delivery = PlatformDeliveryStatuses.Pending, attempts = 0, replays = delivery.ReplayCount + 1, eventId = message.EventId, consumer = delivery.Consumer });
    }

    private async Task<OutboxDelivery> LoadReplayableAsync(Guid deliveryId, bool track, CancellationToken ct)
    {
        var query = _db.OutboxDeliveries.Include(d => d.OutboxMessage).AsQueryable();
        if (!track) query = query.AsNoTracking();
        var delivery = await query.FirstOrDefaultAsync(d => d.Id == deliveryId, ct) ?? throw CmsException.NotFound("The delivery");
        if (delivery.Status != PlatformDeliveryStatuses.DeadLetter)
            throw CmsException.Conflict("NOT_DEAD_LETTER", "Only a delivery that gave up can be replayed.");
        if (_processor.Consumers.All(c => c.Name != delivery.Consumer))
            throw CmsException.Conflict("CONSUMER_GONE", "The consumer of this delivery is no longer installed, so a replay would fail again.");
        if (delivery.OutboxMessage!.LockedUntilUtc is { } until && until > DateTime.UtcNow)
            throw CmsException.Conflict("EVENT_BUSY", "A worker is handling this event right now. Try again in a moment.");
        return delivery;
    }

    private static string CheckReason(string? reason)
    {
        var why = reason?.Trim() ?? string.Empty;
        if (why.Length < MinReasonLength || why.Length > MaxReasonLength)
            throw CmsException.Invalid($"Say why in {MinReasonLength} to {MaxReasonLength} characters.", new { reason = "length" });
        return why;
    }

    private async Task<PlatformEventDetailDto> DetailAsync(OutboxMessage message, CancellationToken ct)
    {
        var definition = _catalogue.Find(message.Type, message.Version);
        // Unknown types are treated as sensitive: nothing describes what they hold.
        var sensitive = definition?.IsSensitive ?? true;
        var canReadSensitive = await _access.CanAsync(PlatformEventResources.Events, CmsActions.Manage, ct);
        var hidden = sensitive && !canReadSensitive;
        string? actorEmail = null;
        if (canReadSensitive && message.ActorUserId is { } actor)
            actorEmail = await _db.Users.AsNoTracking().Where(u => u.Id == actor).Select(u => u.Email).FirstOrDefaultAsync(ct);
        return new PlatformEventDetailDto(message.Id, message.EventId, message.Type, message.Version, message.Source,
            definition?.Classification ?? PlatformEventClassifications.Internal, definition?.Title, message.Status, message.OccurredAtUtc,
            message.CorrelationId, hidden ? null : message.ActorUserId, actorEmail, hidden ? null : message.IdempotencyKey,
            hidden ? null : CmsJson.ParseObject(message.Payload), hidden, message.Error, message.Attempts, message.ProcessedAtUtc,
            message.DeadLetteredAtUtc, message.NextRetryAtUtc,
            message.Deliveries.OrderBy(d => d.Consumer).Select(d => new PlatformEventDeliveryDto(d.Id, d.Consumer, d.Status, d.Attempts, d.MaxAttempts,
                d.LastError, d.LastAttemptAtUtc, d.NextAttemptAtUtc, d.SucceededAtUtc, d.DeadLetteredAtUtc, d.ReplayCount, d.LastDurationMs)).ToList());
    }

    private string ClassificationOf(string type, int version) =>
        _catalogue.Find(type, version)?.Classification ?? PlatformEventClassifications.Internal;
}

// ---------------------------------------------------------------- consumers

/// <summary>
/// Sends public events to the developer webhooks subscribed to their type (as <c>WebhookDelivery</c> rows, which the
/// webhook worker signs and sends). Only events classified public ever leave DIRACO this way.
/// </summary>
public sealed class DeveloperWebhooksConsumer : IPlatformEventConsumer
{
    public const string ConsumerName = "developer-webhooks";
    public string Name => ConsumerName;
    public string Description => "Queues public events for the developer webhooks subscribed to them.";
    public bool Handles(PlatformEventDefinition definition) => definition.IsPublic;

    public Task HandleAsync(PlatformEventEnvelope envelope, IServiceProvider services, CancellationToken ct) =>
        services.GetRequiredService<IWebhookService>()
            .QueuePlatformEventAsync(envelope.EventId, envelope.Type, envelope.Version, envelope.OccurredAtUtc, envelope.Data, ct);
}

// ---------------------------------------------------------------- module and approval operation

/// <summary>Event registry, outbox and dead letters (DIRACO 3.0 §16).</summary>
public sealed class PlatformEventsModule : ICmsModule
{
    public const string ModuleKey = "events";

    public CmsModuleDefinition Definition { get; } = new()
    {
        Key = ModuleKey,
        Name = "Event registry",
        Description = "The catalogue of platform event types with versioned schemas, the event log with per-consumer deliveries, retries, the dead-letter list and replay.",
        Version = "1.0.0",
        CanDisable = false,
        Dependencies = new Dictionary<string, string> { ["core"] = "1.0.0", ["security"] = "1.0.0" },
        Resources = new[]
        {
            new CmsResourceDefinition
            {
                Key = PlatformEventResources.Events, Label = "Event log", Group = "Developers",
                Actions = new[] { CmsActions.Read, CmsActions.Update, CmsActions.Manage }
            }
        },
        Navigation = new[]
        {
            new CmsNavItem
            {
                Label = "Event log", Path = "/events", Icon = "activity", Group = "developers",
                Resource = PlatformEventResources.Events, Action = CmsActions.Read,
                Keywords = "events outbox event bus dead letter replay webhooks retries schema catalogue"
            }
        }
    };
}

/// <summary>Replays a dead-lettered delivery for someone who may only replay with approval.</summary>
public sealed class EventReplayApprovalOperation : ICmsApprovalOperation
{
    public string Key => PlatformEventService.ReplayOperationKey;
    public string Label => "Replay a failed event delivery";
    public string Impact => CmsImpact.Medium;

    public Task<CmsApprovalPlan> PrepareAsync(IServiceProvider services, JsonObject input, CancellationToken ct) =>
        services.GetRequiredService<PlatformEventService>().PlanReplayAsync(DeliveryOf(input), CmsJson.AsString(input["reason"]), ct);

    public async Task<object?> ExecuteAsync(IServiceProvider services, CmsApprovalRequest request, JsonObject input, CancellationToken ct) =>
        await services.GetRequiredService<PlatformEventService>().ReplayAsync(DeliveryOf(input), CmsJson.AsString(input["reason"]), ct);

    private static Guid DeliveryOf(JsonObject input) =>
        Guid.TryParse(CmsApprovalOperations.RequiredString(input, "delivery", 64), out var id) ? id : throw CmsException.Invalid("The request needs a valid 'delivery'.");
}

// ---------------------------------------------------------------- DTOs

public sealed record PlatformEventAccessDto(bool CanRead, bool CanReadSensitive, bool CanReplay, bool CanRequestReplay);

public sealed record PlatformEventLabelDto(string Key, string Label);

public sealed record PlatformEventTypeDto(string Type, int Version, string Title, string Description, string Source, string Classification,
    string ClassificationLabel, bool Deprecated, bool IsPublic, JsonObject Schema, IReadOnlyList<string> Consumers, int Count, DateTime? LastOccurredAtUtc);

public sealed record PlatformUnknownEventTypeDto(string Type, int Version, int Count, DateTime? LastOccurredAtUtc);

public sealed record PlatformEventCatalogueDto(IReadOnlyList<PlatformEventTypeDto> Types, IReadOnlyList<PlatformEventLabelDto> Classifications,
    IReadOnlyList<PlatformUnknownEventTypeDto> Unknown);

public sealed record PlatformEventConsumerDto(string Name, string Description, int MaxAttempts, bool Installed, IReadOnlyList<string> Types,
    int Succeeded, int Pending, int DeadLetters);

public sealed record PlatformEventStatsDto(int Total, IReadOnlyDictionary<string, int> Events, IReadOnlyDictionary<string, int> Deliveries,
    int PublishedLast24h, int FailingLast24h, double? OldestPendingSeconds, DateTime? LastEventAtUtc);

public sealed record PlatformEventQuery(string? Type, string? Status, string? Source, string? Consumer, string? Correlation, string? EventId,
    DateTime? FromUtc, DateTime? ToUtc, int Page = 1, int PageSize = 50);

public sealed record PlatformEventSummaryDto(Guid Id, string EventId, string Type, int Version, string Source, string Classification, string Status,
    DateTime OccurredAtUtc, string? CorrelationId, int DeliveryCount, int SucceededCount, int DeadLetterCount, string? Error);

public sealed record PlatformEventListDto(IReadOnlyList<PlatformEventSummaryDto> Items, int Total, int Page, int PageSize);

public sealed record PlatformEventDeliveryDto(Guid Id, string Consumer, string Status, int Attempts, int MaxAttempts, string? LastError,
    DateTime? LastAttemptAtUtc, DateTime? NextAttemptAtUtc, DateTime? SucceededAtUtc, DateTime? DeadLetteredAtUtc, int ReplayCount, long? LastDurationMs);

public sealed record PlatformEventDetailDto(Guid Id, string EventId, string Type, int Version, string Source, string Classification, string? Title,
    string Status, DateTime OccurredAtUtc, string? CorrelationId, Guid? ActorUserId, string? ActorEmail, string? IdempotencyKey, JsonObject? Data,
    bool DataHidden, string? Error, int Attempts, DateTime? ProcessedAtUtc, DateTime? DeadLetteredAtUtc, DateTime? NextRetryAtUtc,
    IReadOnlyList<PlatformEventDeliveryDto> Deliveries);

public sealed record PlatformDeadLetterDto(Guid DeliveryId, string Consumer, int Attempts, int MaxAttempts, string? LastError,
    DateTime? LastAttemptAtUtc, DateTime? DeadLetteredAtUtc, int ReplayCount, string EventId, string Type, int Version, DateTime OccurredAtUtc);

public sealed record PlatformEventReplayInput(string? Reason);
