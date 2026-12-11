using System.Collections.Concurrent;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Infrastructure.Persistence.Cms;

/// <summary>
/// Seals audit rows into the hash chain and verifies it. Works in its own database scope, so it never saves another
/// request's pending changes. On PostgreSQL a transaction-scoped advisory lock makes sealing safe across API instances.
/// </summary>
public sealed class CmsAuditChainService : ICmsAuditChain
{
    private const long AdvisoryLockKey = 0x41_55_44_49_54; // "AUDIT"
    private const int BatchSize = 500;
    private static readonly SemaphoreSlim Gate = new(1, 1);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<CmsAuditChainService> _logger;
    private readonly byte[]? _key;

    public CmsAuditChainService(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<CmsAuditChainService> logger)
    {
        _scopes = scopes;
        _logger = logger;
        var key = configuration["Audit:ChainKey"];
        _key = string.IsNullOrWhiteSpace(key) ? null : Encoding.UTF8.GetBytes(key);
    }

    public bool Keyed => _key is not null;

    public async Task<int> SealAsync(bool recentOnly, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
            var total = 0;
            for (var round = 0; round < 200; round++)
            {
                var sealedNow = await SealBatchAsync(db, recentOnly, ct);
                total += sealedNow;
                if (sealedNow < BatchSize) break;
            }
            return total;
        }
        finally
        {
            Gate.Release();
        }
    }

    private async Task<int> SealBatchAsync(ArabicDiracoDbContext db, bool recentOnly, CancellationToken ct)
    {
        var postgres = CmsMigrator.IsPostgres(db);
        await using var transaction = postgres ? await db.Database.BeginTransactionAsync(ct) : null;
        try
        {
            if (postgres) await db.Database.ExecuteSqlRawAsync($"SELECT pg_advisory_xact_lock({AdvisoryLockKey})", ct);

            var head = await db.AuditChainEntries.AsNoTracking().OrderByDescending(e => e.Sequence).FirstOrDefaultAsync(ct);
            var pendingQuery = db.AuditLogs.AsNoTracking().Where(a => !db.AuditChainEntries.Any(c => c.AuditLogId == a.Id));
            if (recentOnly && head is not null)
            {
                // Rows written late with an older time are still caught within an hour; a full pass catches the rest.
                var headTime = await db.AuditLogs.AsNoTracking().Where(a => a.Id == head.AuditLogId).Select(a => (DateTime?)a.TimestampUtc).FirstOrDefaultAsync(ct);
                if (headTime is { } t) { var since = t.AddHours(-1); pendingQuery = pendingQuery.Where(a => a.TimestampUtc >= since); }
            }
            var pending = await pendingQuery.OrderBy(a => a.TimestampUtc).ThenBy(a => a.Id).Take(BatchSize).ToListAsync(ct);
            if (pending.Count == 0)
            {
                if (transaction is not null) await transaction.CommitAsync(ct);
                return 0;
            }

            var sequence = head?.Sequence ?? 0;
            var previous = head?.Hash ?? CmsAuditChainMath.GenesisHash;
            var keyId = CmsAuditChainMath.KeyId(_key);
            var now = DateTime.UtcNow;
            foreach (var row in pending)
            {
                sequence++;
                var hash = CmsAuditChainMath.Hash(_key, row, previous);
                db.AuditChainEntries.Add(new AuditChainEntry
                {
                    Sequence = sequence, AuditLogId = row.Id, PreviousHash = previous, Hash = hash, KeyId = keyId, SealedAtUtc = now
                });
                previous = hash;
            }
            await db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            db.ChangeTracker.Clear();
            return pending.Count;
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task<CmsAuditChainStatusDto> StatusAsync(CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
        var sealedCount = await db.AuditChainEntries.LongCountAsync(ct);
        var rows = await db.AuditLogs.LongCountAsync(ct);
        var head = await db.AuditChainEntries.AsNoTracking().OrderByDescending(e => e.Sequence).FirstOrDefaultAsync(ct);
        var guard = false;
        if (CmsMigrator.IsPostgres(db))
        {
            guard = await db.Database.SqlQueryRaw<bool>(
                "SELECT EXISTS (SELECT 1 FROM pg_trigger WHERE tgname = 'TR_AuditLogs_guard' AND NOT tgisinternal AND tgenabled <> 'D') AS \"Value\"")
                .SingleAsync(ct);
        }
        return new CmsAuditChainStatusDto(Keyed, CmsAuditChainMath.KeyId(_key), sealedCount, Math.Max(0, rows - sealedCount),
            head?.Sequence, head?.Hash, head?.SealedAtUtc, guard);
    }

    public async Task<CmsAuditChainCheck> VerifyAsync(CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
        long next = 1, totalChecked = 0, otherKey = 0;
        var previous = CmsAuditChainMath.GenesisHash;
        while (true)
        {
            var from = next;
            var entries = await db.AuditChainEntries.AsNoTracking().Where(e => e.Sequence >= from)
                .OrderBy(e => e.Sequence).Take(2000).ToListAsync(ct);
            if (entries.Count == 0) break;
            var ids = entries.Select(e => e.AuditLogId).ToList();
            var rows = await db.AuditLogs.AsNoTracking().Where(a => ids.Contains(a.Id)).ToDictionaryAsync(a => a.Id, ct);
            var check = CmsAuditChainMath.Verify(entries.Select(e => (e, rows.GetValueOrDefault(e.AuditLogId))), _key, next, previous);
            totalChecked += check.Checked;
            otherKey += check.SealedWithOtherKey;
            if (!check.Intact)
            {
                _logger.LogWarning("Audit chain broken at entry {Sequence}: {Problem}", check.BrokenAtSequence, check.Problem);
                return check with { Checked = totalChecked, SealedWithOtherKey = otherKey };
            }
            next = check.LastSequence + 1;
            previous = check.LastHash;
        }
        _logger.LogInformation("Audit chain verified: {Count} entries, head {Sequence} {Hash}.", totalChecked, next - 1, previous);
        return new CmsAuditChainCheck(true, totalChecked, otherKey, next - 1, previous, null, null, null);
    }
}

/// <summary>
/// Writes refused permission checks to the audit trail as security events, in their own database scope (the refused
/// request's own changes are never saved). At most one row per actor, resource and action a minute.
/// </summary>
public sealed class CmsSecurityEventSink : ICmsSecurityEventSink
{
    private static readonly ConcurrentDictionary<string, DateTime> Recent = new(StringComparer.Ordinal);
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopes;
    private readonly IHttpContextAccessor _http;
    private readonly ILogger<CmsSecurityEventSink> _logger;

    public CmsSecurityEventSink(IServiceScopeFactory scopes, IHttpContextAccessor http, ILogger<CmsSecurityEventSink> logger)
    {
        _scopes = scopes;
        _http = http;
        _logger = logger;
    }

    public async Task AccessDeniedAsync(ICmsRequestContext context, string resource, string action, string? reason, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var key = $"{context.UserId}|{context.ActorType}|{context.ActorId}|{resource}|{action}";
        if (Recent.TryGetValue(key, out var last) && now - last < Window) return;
        Recent[key] = now;
        if (Recent.Count > 10_000)
            foreach (var old in Recent.Where(p => now - p.Value > Window).Select(p => p.Key).ToList())
                Recent.TryRemove(old, out _);

        var request = _http.HttpContext?.Request;
        try
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            db.AuditLogs.Add(CmsAudit.Create(context, "security.access_denied", "security", resource,
                new { resource, action, reason, method = request?.Method, path = request?.Path.Value }, outcome: CmsAuditOutcomes.Denied));
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not record a refused access to {Resource} ({Action}).", resource, action);
        }
    }
}
