using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Events;

public static class PlatformEventResources
{
    /// <summary>The event log: read (types, events, deliveries, failures), update (replay a failed delivery), manage (read personal and financial payloads).</summary>
    public const string Events = "platform-events";
}

public static class PlatformEventStatuses
{
    /// <summary>Waiting for at least one consumer.</summary>
    public const string Pending = "pending";
    /// <summary>Every consumer handled it.</summary>
    public const string Delivered = "delivered";
    /// <summary>At least one consumer gave up after its last attempt; nothing is left to try.</summary>
    public const string DeadLetter = "dead_letter";
    /// <summary>No consumer listens to this type. Kept as history.</summary>
    public const string NoConsumers = "no_consumers";
    public static readonly IReadOnlyList<string> All = new[] { Pending, Delivered, DeadLetter, NoConsumers };
}

public static class PlatformDeliveryStatuses
{
    public const string Pending = "pending", Succeeded = "succeeded", DeadLetter = "dead_letter";
    public static readonly IReadOnlyList<string> All = new[] { Pending, Succeeded, DeadLetter };
}

/// <summary>What a consumer receives. <see cref="EventId"/> is the idempotency key: the same event may arrive again after a crash or a replay.</summary>
public sealed record PlatformEventEnvelope(
    string EventId, string Type, int Version, string Source, DateTime OccurredAtUtc, string? CorrelationId, Guid? ActorUserId,
    JsonObject Data, int Attempt);

/// <summary>
/// Handles platform events, compiled into the application and registered with
/// <c>services.AddSingleton&lt;IPlatformEventConsumer, …&gt;()</c>. Each consumer gets each event it handles until it
/// succeeds once; failures are retried with growing pauses and end in the dead-letter list after <see cref="MaxAttempts"/>.
/// Consumers must be idempotent on <see cref="PlatformEventEnvelope.EventId"/>.
/// </summary>
public interface IPlatformEventConsumer
{
    /// <summary>Stable name in lower-case words joined by hyphens; stored on every delivery.</summary>
    string Name { get; }
    string Description { get; }
    int MaxAttempts => 8;
    bool Handles(PlatformEventDefinition definition);
    /// <summary>Runs in its own service scope. Throw to fail the attempt.</summary>
    Task HandleAsync(PlatformEventEnvelope envelope, IServiceProvider services, CancellationToken ct);
}

/// <summary>
/// Publishes platform events through the transactional outbox: the event is added to the same unit of work as the
/// change it describes, so it is saved if and only if that change is saved. A worker delivers it afterwards.
/// </summary>
public static class PlatformEvents
{
    /// <summary>
    /// Adds an event to <paramref name="db"/> without saving. The payload is checked against the catalogue: an unknown
    /// type or a payload that doesn't match its schema is a programming error and throws.
    /// </summary>
    public static OutboxMessage Stage(IApplicationDbContext db, string type, int version, object data,
        ICmsRequestContext? context = null, string? correlationId = null, Guid? actorUserId = null, string? idempotencyKey = null)
    {
        var definition = PlatformEventCatalogue.Default.Find(type, version)
            ?? throw new InvalidOperationException($"Event type '{type}' version {version} is not in the event catalogue.");
        var payload = data as JsonObject ?? JsonSerializer.SerializeToNode(data, PlatformEventCatalogue.PayloadJson) as JsonObject
            ?? throw new InvalidOperationException($"The payload of {type} must serialize to a JSON object.");
        var problems = PlatformEventCatalogue.Default.Validate(type, version, payload);
        if (problems.Count > 0)
            throw new InvalidOperationException($"The payload of {type} v{version} doesn't match its schema: {string.Join("; ", problems)}");

        var message = new OutboxMessage
        {
            EventId = NewEventId(),
            Type = type,
            Version = version,
            Source = definition.Source,
            Payload = payload.ToJsonString(),
            OccurredAtUtc = DateTime.UtcNow,
            CorrelationId = Truncate(correlationId ?? (context?.Approval is { } grant ? $"approval:{grant.RequestId}" : null), 100),
            ActorUserId = actorUserId ?? context?.UserId,
            IdempotencyKey = Truncate(idempotencyKey, 200),
            Status = PlatformEventStatuses.Pending
        };
        db.OutboxMessages.Add(message);
        return message;
    }

    /// <summary>
    /// Like <see cref="Stage"/>, but keeps the first event when one with the same type and key already exists (saved or
    /// waiting in this unit of work). Returns null when it was already there.
    /// </summary>
    public static async Task<OutboxMessage?> StageOnceAsync(IApplicationDbContext db, string type, int version, string idempotencyKey, object data,
        ICmsRequestContext? context = null, string? correlationId = null, Guid? actorUserId = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey)) throw new ArgumentException("An idempotency key is required.", nameof(idempotencyKey));
        var key = Truncate(idempotencyKey.Trim(), 200)!;
        if (db.OutboxMessages.Local.Any(m => m.Type == type && m.IdempotencyKey == key)) return null;
        if (await db.OutboxMessages.IgnoreQueryFilters().AnyAsync(m => m.Type == type && m.IdempotencyKey == key, ct)) return null;
        return Stage(db, type, version, data, context, correlationId, actorUserId, key);
    }

    public static string NewEventId() => $"evt_{Guid.NewGuid():N}";

    private static string? Truncate(string? value, int max) => value is null ? null : value.Length <= max ? value : value[..max];
}
