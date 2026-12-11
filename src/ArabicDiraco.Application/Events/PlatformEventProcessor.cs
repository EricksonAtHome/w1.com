using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Events;

/// <summary>
/// Delivers waiting events to their consumers. Safe to run on several servers at once: a worker claims an event with
/// a short lease guarded by a concurrency token, so no two workers handle the same event at the same moment. Each
/// consumer runs in its own scope, so one consumer's failure can't spoil another's work or the delivery records.
/// </summary>
public sealed class PlatformEventProcessor
{
    /// <summary>How long a claimed event stays with one worker before another may take it over (if the first one died).</summary>
    public static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(2);
    /// <summary>Longest pause between two attempts of one delivery.</summary>
    public static readonly TimeSpan MaxBackoff = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopes;
    private readonly IReadOnlyList<IPlatformEventConsumer> _consumers;
    private readonly ILogger<PlatformEventProcessor> _logger;

    public PlatformEventProcessor(IServiceScopeFactory scopes, IEnumerable<IPlatformEventConsumer> consumers, ILogger<PlatformEventProcessor> logger)
    {
        _scopes = scopes;
        _consumers = consumers.ToList();
        _logger = logger;
        var duplicate = _consumers.GroupBy(c => c.Name, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null) throw new InvalidOperationException($"Two event consumers are called '{duplicate.Key}'.");
    }

    public IReadOnlyList<IPlatformEventConsumer> Consumers => _consumers;

    /// <summary>The pause before attempt <paramref name="attempt"/> + 1: 5 s, 10 s, 20 s … up to an hour, with ±20 % jitter.</summary>
    public static TimeSpan Backoff(int attempt, double jitter)
    {
        var seconds = Math.Min(5 * Math.Pow(2, Math.Max(0, attempt - 1)), MaxBackoff.TotalSeconds);
        return TimeSpan.FromSeconds(seconds * (1 + Math.Clamp(jitter, -0.2, 0.2)));
    }

    /// <summary>Processes up to <paramref name="max"/> due events. Returns how many it handled.</summary>
    public async Task<int> ProcessDueAsync(string workerId, int max = 20, CancellationToken ct = default, DateTime? asOfUtc = null)
    {
        var now = asOfUtc ?? DateTime.UtcNow;
        List<Guid> due;
        using (var scope = _scopes.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            due = await db.OutboxMessages.AsNoTracking()
                .Where(m => m.Status == PlatformEventStatuses.Pending &&
                            (m.NextRetryAtUtc == null || m.NextRetryAtUtc <= now) &&
                            (m.LockedUntilUtc == null || m.LockedUntilUtc < now))
                .OrderByDescending(m => m.Priority).ThenBy(m => m.OccurredAtUtc)
                .Select(m => m.Id)
                .Take(Math.Clamp(max, 1, 200))
                .ToListAsync(ct);
        }

        var handled = 0;
        foreach (var id in due)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                if (await ProcessOneAsync(id, workerId, now, ct)) handled++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Processing event {MessageId} failed unexpectedly; it stays pending.", id);
            }
        }
        return handled;
    }

    private async Task<bool> ProcessOneAsync(Guid id, string workerId, DateTime now, CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var message = await db.OutboxMessages.Include(m => m.Deliveries).FirstOrDefaultAsync(m => m.Id == id, ct);
        if (message is null || message.Status != PlatformEventStatuses.Pending || (message.LockedUntilUtc is { } until && until >= now))
            return false;

        // Claim: the concurrency token makes a second worker's save fail.
        message.LockedBy = workerId.Length <= 100 ? workerId : workerId[..100];
        message.LockedUntilUtc = DateTime.UtcNow.Add(LeaseDuration);
        message.LockVersion++;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }

        var definition = PlatformEventCatalogue.Default.Find(message.Type, message.Version);
        var consumers = definition is null ? new List<IPlatformEventConsumer>() : _consumers.Where(c => c.Handles(definition)).ToList();
        foreach (var consumer in consumers.Where(c => message.Deliveries.All(d => d.Consumer != c.Name)))
        {
            var delivery = new OutboxDelivery
            {
                OutboxMessageId = message.Id, Consumer = consumer.Name, Status = PlatformDeliveryStatuses.Pending,
                MaxAttempts = Math.Clamp(consumer.MaxAttempts, 1, 50)
            };
            message.Deliveries.Add(delivery);
            db.OutboxDeliveries.Add(delivery);
        }

        if (message.Deliveries.Count == 0)
        {
            message.Status = PlatformEventStatuses.NoConsumers;
            message.ProcessedAtUtc = DateTime.UtcNow;
            message.Error = definition is null ? "This type and version are not in the event catalogue." : null;
            Release(message);
            await db.SaveChangesAsync(ct);
            return true;
        }

        var data = CmsJson.ParseObject(message.Payload);
        foreach (var delivery in message.Deliveries.Where(d => d.Status == PlatformDeliveryStatuses.Pending &&
                                                               (d.NextAttemptAtUtc is null || d.NextAttemptAtUtc <= now)))
        {
            var consumer = _consumers.FirstOrDefault(c => c.Name == delivery.Consumer);
            delivery.Attempts++;
            delivery.LastAttemptAtUtc = DateTime.UtcNow;
            if (consumer is null)
            {
                Fail(delivery, "No consumer with this name is installed any more.", permanent: true);
                continue;
            }

            var envelope = new PlatformEventEnvelope(message.EventId, message.Type, message.Version, message.Source, message.OccurredAtUtc,
                message.CorrelationId, message.ActorUserId, (System.Text.Json.Nodes.JsonObject)data.DeepClone(), delivery.Attempts);
            var watch = Stopwatch.StartNew();
            try
            {
                using var consumerScope = _scopes.CreateScope();
                await consumer.HandleAsync(envelope, consumerScope.ServiceProvider, ct);
                delivery.Status = PlatformDeliveryStatuses.Succeeded;
                delivery.SucceededAtUtc = DateTime.UtcNow;
                delivery.NextAttemptAtUtc = null;
                delivery.LastError = null;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Consumer {Consumer} failed on event {EventId} ({Type}), attempt {Attempt} of {Max}.",
                    delivery.Consumer, message.EventId, message.Type, delivery.Attempts, delivery.MaxAttempts);
                Fail(delivery, ex.Message, permanent: false);
            }
            finally
            {
                delivery.LastDurationMs = watch.ElapsedMilliseconds;
            }
        }

        Settle(message);
        Release(message);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static void Fail(OutboxDelivery delivery, string error, bool permanent)
    {
        delivery.LastError = string.IsNullOrWhiteSpace(error) ? "The consumer failed without a message." : CmsText.Truncate(error.Trim(), 1000);
        if (permanent || delivery.Attempts >= delivery.MaxAttempts)
        {
            delivery.Status = PlatformDeliveryStatuses.DeadLetter;
            delivery.DeadLetteredAtUtc = DateTime.UtcNow;
            delivery.NextAttemptAtUtc = null;
        }
        else
        {
            delivery.NextAttemptAtUtc = DateTime.UtcNow.Add(Backoff(delivery.Attempts, Random.Shared.NextDouble() * 0.4 - 0.2));
        }
    }

    /// <summary>Works out the event's status from its deliveries.</summary>
    public static void Settle(OutboxMessage message)
    {
        message.Attempts++;
        var pending = message.Deliveries.Where(d => d.Status == PlatformDeliveryStatuses.Pending).ToList();
        var dead = message.Deliveries.Where(d => d.Status == PlatformDeliveryStatuses.DeadLetter).ToList();
        message.Error = dead.Concat(pending).Select(d => d.LastError is null ? null : $"{d.Consumer}: {d.LastError}")
            .FirstOrDefault(e => e is not null) is { } error ? CmsText.Truncate(error, 1000) : null;
        if (pending.Count > 0)
        {
            message.Status = PlatformEventStatuses.Pending;
            message.NextRetryAtUtc = pending.Min(d => d.NextAttemptAtUtc ?? DateTime.UtcNow);
            message.ProcessedAtUtc = null;
        }
        else if (dead.Count > 0)
        {
            message.Status = PlatformEventStatuses.DeadLetter;
            message.DeadLetteredAtUtc ??= DateTime.UtcNow;
            message.NextRetryAtUtc = null;
            message.ProcessedAtUtc = null;
        }
        else
        {
            message.Status = PlatformEventStatuses.Delivered;
            message.ProcessedAtUtc = DateTime.UtcNow;
            message.NextRetryAtUtc = null;
            message.DeadLetteredAtUtc = null;
        }
    }

    private static void Release(OutboxMessage message)
    {
        message.LockedBy = null;
        message.LockedUntilUtc = null;
        message.LockVersion++;
    }
}
