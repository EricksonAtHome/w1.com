using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Cms;

// ---------------------------------------------------------------- Hash chain

/// <summary>
/// The rules of the tamper-evident audit chain. Each audit row is sealed, in order, by a chain entry whose hash is
/// <c>HMAC-SHA-256(key, canonical(row) | previousHash)</c>, or plain SHA-256 when no key is configured. Personal details
/// (email, IP address, user agent) are left out of the hash so they can be erased without breaking the chain.
/// </summary>
public static class CmsAuditChainMath
{
    public const string GenesisHash = "0000000000000000000000000000000000000000000000000000000000000000";
    public const string UnkeyedId = "sha256";

    /// <summary>A fingerprint of the key, stored with each entry so a later key change is visible.</summary>
    public static string KeyId(byte[]? key) =>
        key is null || key.Length == 0 ? UnkeyedId : "hmac:" + Convert.ToHexString(SHA256.HashData(key))[..12].ToLowerInvariant();

    private static string Part(string? value) => value is null ? "∅" : value.Replace("\\", "\\\\").Replace("|", "\\|");

    public static string Canonical(AuditLog row) => string.Join('|', new[]
    {
        "v1",
        row.Id.ToString("D"),
        row.TimestampUtc.Ticks.ToString(CultureInfo.InvariantCulture),
        Part(row.UserId?.ToString("D")),
        Part(row.ActorType),
        Part(row.ActorId),
        Part(row.OnBehalfOfUserId?.ToString("D")),
        Part(row.Action),
        Part(row.EntityName),
        Part(row.EntityId),
        Part(row.DetailsJson),
        Part(row.BeforeJson),
        Part(row.AfterJson),
        Part(row.Outcome),
        Part(row.ApprovalId?.ToString("D"))
    });

    public static string Hash(byte[]? key, AuditLog row, string previousHash)
    {
        var bytes = Encoding.UTF8.GetBytes(Canonical(row) + "|" + previousHash);
        var hash = key is null || key.Length == 0 ? SHA256.HashData(bytes) : HMACSHA256.HashData(key, bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>
    /// Checks entries in sequence order against their rows. Stops at the first problem. Entries sealed with another key
    /// can't be checked; they are counted and the chain continues from their stored hash.
    /// </summary>
    public static CmsAuditChainCheck Verify(IEnumerable<(AuditChainEntry Entry, AuditLog? Row)> chain, byte[]? key, long expectedFirst = 1, string? previousHash = null)
    {
        var keyId = KeyId(key);
        var expected = expectedFirst;
        var previous = previousHash ?? GenesisHash;
        long checkedCount = 0, otherKey = 0;
        foreach (var (entry, row) in chain)
        {
            if (entry.Sequence != expected)
                return CmsAuditChainCheck.Broken(checkedCount, otherKey, expected, entry.AuditLogId, $"Entry {expected} is missing.");
            if (!string.Equals(entry.PreviousHash, previous, StringComparison.Ordinal))
                return CmsAuditChainCheck.Broken(checkedCount, otherKey, entry.Sequence, entry.AuditLogId, "The link to the previous entry was changed.");
            if (row is null)
                return CmsAuditChainCheck.Broken(checkedCount, otherKey, entry.Sequence, entry.AuditLogId, "The audit record was deleted.");
            if (entry.KeyId != keyId)
                otherKey++;
            else if (!string.Equals(Hash(key, row, previous), entry.Hash, StringComparison.Ordinal))
                return CmsAuditChainCheck.Broken(checkedCount, otherKey, entry.Sequence, entry.AuditLogId, "The audit record was changed after it was sealed.");
            checkedCount++;
            previous = entry.Hash;
            expected++;
        }
        return new CmsAuditChainCheck(true, checkedCount, otherKey, expected - 1, previous, null, null, null);
    }
}

public sealed record CmsAuditChainCheck(
    bool Intact, long Checked, long SealedWithOtherKey, long LastSequence, string LastHash,
    long? BrokenAtSequence, Guid? BrokenAuditLogId, string? Problem)
{
    public static CmsAuditChainCheck Broken(long checkedCount, long otherKey, long sequence, Guid auditLogId, string problem) =>
        new(false, checkedCount, otherKey, sequence - 1, string.Empty, sequence, auditLogId, problem);
}

public sealed record CmsAuditChainStatusDto(
    bool Keyed, string KeyId, long SealedCount, long UnsealedCount, long? HeadSequence, string? HeadHash, DateTime? LastSealedAtUtc,
    bool DatabaseGuard);

public sealed record CmsAuditChainReportDto(CmsAuditChainStatusDto Status, CmsAuditChainCheck Check, DateTime VerifiedAtUtc);

/// <summary>Seals and verifies the audit chain (implemented next to the database, which provides locking).</summary>
public interface ICmsAuditChain
{
    /// <summary>
    /// Seals audit rows that have no chain entry yet, oldest first. <paramref name="recentOnly"/> looks only at rows from
    /// the last hour before the newest sealed row (cheap, for the background sealer). Returns how many were sealed.
    /// </summary>
    Task<int> SealAsync(bool recentOnly, CancellationToken ct);
    Task<CmsAuditChainStatusDto> StatusAsync(CancellationToken ct);
    Task<CmsAuditChainCheck> VerifyAsync(CancellationToken ct);
}

// ---------------------------------------------------------------- Search and export

public sealed class CmsAuditQuery
{
    public string? Q { get; set; }
    public string? ActorType { get; set; }
    public Guid? UserId { get; set; }
    public string? Action { get; set; }
    public string? Entity { get; set; }
    public string? EntityId { get; set; }
    public string? Outcome { get; set; }
    public Guid? ApprovalId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}

public sealed record CmsAuditItemDto(
    Guid Id, DateTime TimestampUtc, string ActorType, string? ActorId, Guid? UserId, string? UserEmail, Guid? OnBehalfOfUserId,
    string Action, string EntityName, string? EntityId, string Outcome, Guid? ApprovalId, string? IpAddress, long? Sequence,
    bool HasChanges);

public sealed record CmsAuditDetailDto(
    CmsAuditItemDto Item, JsonNode? Details, JsonNode? Before, JsonNode? After, List<CmsDiffEntry> Changes, string? UserAgent,
    string? Hash, string? PreviousHash, CmsApprovalSummaryDto? Approval);

public sealed record CmsApprovalSummaryDto(Guid Id, string Title, string Status, string? RequestedByEmail, string? DecidedByEmail, DateTime? DecidedAtUtc);

public sealed record CmsAuditPageDto(List<CmsAuditItemDto> Items, int Total, int Page, int PageSize, CmsAuditChainStatusDto Chain);

public sealed record CmsAuditExport(byte[] Content, string ContentType, string FileName, int Rows);

/// <summary>Search, detail, export and verification of the audit trail. Needs <c>system.audit: read</c>.</summary>
public sealed class CmsAuditService
{
    public const int MaxExportRows = 50_000;

    private readonly IApplicationDbContext _db;
    private readonly CmsAccessService _access;
    private readonly ICmsAuditChain _chain;

    public CmsAuditService(IApplicationDbContext db, CmsAccessService access, ICmsAuditChain chain)
    {
        _db = db;
        _access = access;
        _chain = chain;
    }

    public static string ActorTypeOf(AuditLog row) =>
        !string.IsNullOrEmpty(row.ActorType) ? row.ActorType : row.UserId is null ? CmsActorTypes.System : CmsActorTypes.User;

    private IQueryable<AuditLog> Filter(CmsAuditQuery q)
    {
        var query = _db.AuditLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q.ActorType))
        {
            var type = q.ActorType.Trim();
            query = type switch
            {
                CmsActorTypes.User => query.Where(a => a.ActorType == type || (a.ActorType == null && a.UserId != null)),
                CmsActorTypes.System => query.Where(a => a.ActorType == type || (a.ActorType == null && a.UserId == null)),
                _ => query.Where(a => a.ActorType == type)
            };
        }
        if (q.UserId is { } uid) query = query.Where(a => a.UserId == uid || a.OnBehalfOfUserId == uid);
        if (!string.IsNullOrWhiteSpace(q.Action)) { var p = q.Action.Trim(); query = query.Where(a => a.Action.StartsWith(p)); }
        if (!string.IsNullOrWhiteSpace(q.Entity)) { var e = q.Entity.Trim(); query = query.Where(a => a.EntityName == e); }
        if (!string.IsNullOrWhiteSpace(q.EntityId)) { var id = q.EntityId.Trim(); query = query.Where(a => a.EntityId == id); }
        if (!string.IsNullOrWhiteSpace(q.Outcome))
        {
            var o = q.Outcome.Trim();
            query = o == CmsAuditOutcomes.Success ? query.Where(a => a.Outcome == o || a.Outcome == null) : query.Where(a => a.Outcome == o);
        }
        if (q.ApprovalId is { } approval)
        {
            // The rows written under the approval, and the request's own rows (asked, approved, carried out).
            var approvalKey = approval.ToString();
            query = query.Where(a => a.ApprovalId == approval || (a.EntityName == "approval" && a.EntityId == approvalKey));
        }
        if (q.From is { } from) { var f = from.ToUniversalTime(); query = query.Where(a => a.TimestampUtc >= f); }
        if (q.To is { } to) { var t = to.ToUniversalTime(); query = query.Where(a => a.TimestampUtc <= t); }
        if (!string.IsNullOrWhiteSpace(q.Q))
        {
            var term = q.Q.Trim().ToLower();
            query = query.Where(a => (a.UserEmail != null && a.UserEmail.ToLower().Contains(term)) || a.Action.ToLower().Contains(term) ||
                                     (a.EntityId != null && a.EntityId.ToLower().Contains(term)) || (a.DetailsJson != null && a.DetailsJson.ToLower().Contains(term)));
        }
        return query;
    }

    private static CmsAuditItemDto ToItem(AuditLog a, long? sequence) => new(
        a.Id, a.TimestampUtc, ActorTypeOf(a), a.ActorId, a.UserId, a.UserEmail, a.OnBehalfOfUserId, a.Action, a.EntityName, a.EntityId,
        a.Outcome ?? CmsAuditOutcomes.Success, a.ApprovalId, a.IpAddress, sequence, a.BeforeJson is not null || a.AfterJson is not null);

    public async Task<CmsAuditPageDto> SearchAsync(CmsAuditQuery q, CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SystemAudit, CmsActions.Read, ct);
        var page = Math.Max(1, q.Page);
        var size = Math.Clamp(q.PageSize, 1, 200);
        var query = Filter(q);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(a => a.TimestampUtc).ThenByDescending(a => a.Id).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        var ids = rows.Select(r => r.Id).ToList();
        var sequences = await _db.AuditChainEntries.AsNoTracking().Where(c => ids.Contains(c.AuditLogId))
            .ToDictionaryAsync(c => c.AuditLogId, c => c.Sequence, ct);
        return new CmsAuditPageDto(rows.Select(r => ToItem(r, sequences.TryGetValue(r.Id, out var s) ? s : null)).ToList(), total, page, size,
            await _chain.StatusAsync(ct));
    }

    public async Task<CmsAuditDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SystemAudit, CmsActions.Read, ct);
        var row = await _db.AuditLogs.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw CmsException.NotFound("The audit record");
        var entry = await _db.AuditChainEntries.AsNoTracking().FirstOrDefaultAsync(c => c.AuditLogId == id, ct);
        var before = Parse(row.BeforeJson);
        var after = Parse(row.AfterJson);
        var changes = before is null && after is null ? new List<CmsDiffEntry>() : CmsJsonDiff.Compare(before, after, 200);
        CmsApprovalSummaryDto? approval = null;
        if (row.ApprovalId is { } approvalId)
            approval = await _db.CmsApprovalRequests.AsNoTracking().Where(a => a.Id == approvalId)
                .Select(a => new CmsApprovalSummaryDto(a.Id, a.Title, a.Status, a.RequestedByEmail, a.DecidedByEmail, a.DecidedAtUtc))
                .FirstOrDefaultAsync(ct);
        return new CmsAuditDetailDto(ToItem(row, entry?.Sequence), Parse(row.DetailsJson), before, after, changes, row.UserAgent,
            entry?.Hash, entry?.PreviousHash, approval);
    }

    private static JsonNode? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonNode.Parse(json); }
        catch (System.Text.Json.JsonException) { return JsonValue.Create(json); }
    }

    /// <summary>CSV or JSON of the matching rows, newest first, at most <see cref="MaxExportRows"/>. The export is itself audited.</summary>
    public async Task<CmsAuditExport> ExportAsync(CmsAuditQuery q, string? format, CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SystemAudit, CmsActions.Read, ct);
        format = string.IsNullOrWhiteSpace(format) ? "csv" : format.ToLowerInvariant();
        if (format is not ("csv" or "json")) throw CmsException.Invalid("Export as csv or json.");
        await _chain.SealAsync(false, ct);
        var rows = await Filter(q).OrderByDescending(a => a.TimestampUtc).ThenByDescending(a => a.Id).Take(MaxExportRows).ToListAsync(ct);
        var ids = rows.Select(r => r.Id).ToList();
        var entries = new Dictionary<Guid, AuditChainEntry>();
        foreach (var batch in ids.Chunk(2000))
            foreach (var e in await _db.AuditChainEntries.AsNoTracking().Where(c => batch.Contains(c.AuditLogId)).ToListAsync(ct))
                entries[e.AuditLogId] = e;

        byte[] content;
        if (format == "json")
        {
            var array = new JsonArray();
            foreach (var r in rows)
            {
                entries.TryGetValue(r.Id, out var e);
                array.Add(new JsonObject
                {
                    ["id"] = r.Id, ["timestampUtc"] = r.TimestampUtc, ["actorType"] = ActorTypeOf(r), ["actorId"] = r.ActorId,
                    ["userId"] = r.UserId, ["userEmail"] = r.UserEmail, ["onBehalfOfUserId"] = r.OnBehalfOfUserId,
                    ["action"] = r.Action, ["entity"] = r.EntityName, ["entityId"] = r.EntityId, ["outcome"] = r.Outcome ?? CmsAuditOutcomes.Success,
                    ["approvalId"] = r.ApprovalId, ["ipAddress"] = r.IpAddress, ["details"] = Parse(r.DetailsJson),
                    ["before"] = Parse(r.BeforeJson), ["after"] = Parse(r.AfterJson),
                    ["sequence"] = e?.Sequence, ["hash"] = e?.Hash, ["previousHash"] = e?.PreviousHash
                });
            }
            content = Encoding.UTF8.GetBytes(array.ToJsonString(CmsJson.Options));
        }
        else
        {
            var sb = new StringBuilder();
            sb.AppendLine("timestamp_utc,sequence,actor_type,actor_id,user_id,user_email,on_behalf_of,action,entity,entity_id,outcome,approval_id,ip_address,details,before,after,hash");
            foreach (var r in rows)
            {
                entries.TryGetValue(r.Id, out var e);
                sb.AppendJoin(',', new[]
                {
                    r.TimestampUtc.ToString("O", CultureInfo.InvariantCulture), e?.Sequence.ToString(CultureInfo.InvariantCulture), ActorTypeOf(r), r.ActorId,
                    r.UserId?.ToString(), r.UserEmail, r.OnBehalfOfUserId?.ToString(), r.Action, r.EntityName, r.EntityId,
                    r.Outcome ?? CmsAuditOutcomes.Success, r.ApprovalId?.ToString(), r.IpAddress, r.DetailsJson, r.BeforeJson, r.AfterJson, e?.Hash
                }.Select(Csv)).AppendLine();
            }
            content = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        }

        CmsAudit.Add(_db, _access.Context, "audit.export", "audit", null, new
        {
            format, rows = rows.Count, filter = new { q.Q, q.ActorType, q.UserId, q.Action, q.Entity, q.EntityId, q.Outcome, q.ApprovalId, q.From, q.To }
        });
        await _db.SaveChangesAsync(ct);
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        return new CmsAuditExport(content, format == "json" ? "application/json" : "text/csv; charset=utf-8", $"audit-{stamp}.{format}", rows.Count);
    }

    /// <summary>Quotes a CSV cell, and neutralises values a spreadsheet would run as a formula.</summary>
    public static string Csv(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r') value = "'" + value;
        return value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }

    public async Task<CmsAuditChainStatusDto> ChainStatusAsync(CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SystemAudit, CmsActions.Read, ct);
        return await _chain.StatusAsync(ct);
    }

    /// <summary>Seals what is waiting, then checks the whole chain. The check is recorded in the audit trail.</summary>
    public async Task<CmsAuditChainReportDto> VerifyAsync(CancellationToken ct)
    {
        await _access.RequireAsync(CmsResources.SystemAudit, CmsActions.Read, ct);
        await _chain.SealAsync(false, ct);
        var check = await _chain.VerifyAsync(ct);
        CmsAudit.Add(_db, _access.Context, "audit.verify", "audit", null,
            new { check.Intact, check.Checked, check.SealedWithOtherKey, check.BrokenAtSequence, check.Problem },
            outcome: check.Intact ? CmsAuditOutcomes.Success : CmsAuditOutcomes.Failed);
        await _db.SaveChangesAsync(ct);
        await _chain.SealAsync(true, ct); // the check's own record
        return new CmsAuditChainReportDto(await _chain.StatusAsync(ct), check, DateTime.UtcNow);
    }
}
