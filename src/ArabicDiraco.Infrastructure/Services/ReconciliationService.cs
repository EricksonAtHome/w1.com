using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Services;

public interface IReconciliationService
{
    Task<StorageReconciliationReport> ReconcileStorageAsync(CancellationToken ct = default);
    Task<SubscriptionReconciliationReport> ReconcileSubscriptionsAsync(CancellationToken ct = default);
}

public record StorageReconciliationReport(
    int TotalDatabaseMedia,
    int MissingStorageFilesCount,
    List<string> MissingStorageKeys,
    int SuspiciousOrphanedFilesCount,
    DateTime ReconciledAtUtc
);

public record SubscriptionReconciliationReport(
    int TotalActiveSubscriptions,
    int ExpiredSubscriptionsCount,
    int RenewedSubscriptionsCount,
    int DiscrepanciesFound,
    DateTime ReconciledAtUtc
);

public class ReconciliationService : IReconciliationService
{
    private readonly IApplicationDbContext _db;
    private readonly IStorageService _storage;
    private readonly ILogger<ReconciliationService> _logger;

    public ReconciliationService(
        IApplicationDbContext db,
        IStorageService storage,
        ILogger<ReconciliationService> logger)
    {
        _db = db;
        _storage = storage;
        _logger = logger;
    }

    public async Task<StorageReconciliationReport> ReconcileStorageAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Starting scheduled Storage Reconciliation check...");

        var mediaList = await _db.Media
            .AsNoTracking()
            .Where(m => m.Status == MediaStatus.Ready)
            .ToListAsync(ct);

        var missingKeys = new List<string>();

        foreach (var media in mediaList)
        {
            if (!string.IsNullOrEmpty(media.StorageKey))
            {
                var exists = await _storage.ExistsAsync(media.StorageKey, ct);
                if (!exists)
                {
                    missingKeys.Add(media.StorageKey);
                    _logger.LogWarning("Storage discrepancy: Media {MediaId} (Key: {StorageKey}) not found in storage.",
                        media.Id, media.StorageKey);
                }
            }
        }

        var report = new StorageReconciliationReport(
            TotalDatabaseMedia: mediaList.Count,
            MissingStorageFilesCount: missingKeys.Count,
            MissingStorageKeys: missingKeys,
            SuspiciousOrphanedFilesCount: 0, // In non-destructive audit, mark for review
            ReconciledAtUtc: DateTime.UtcNow
        );

        _logger.LogInformation("Storage reconciliation completed. Examined {Total} files. Missing: {Missing}",
            report.TotalDatabaseMedia, report.MissingStorageFilesCount);

        return report;
    }

    public async Task<SubscriptionReconciliationReport> ReconcileSubscriptionsAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Starting scheduled Subscription Reconciliation check...");

        var now = DateTime.UtcNow;
        var activeSubs = await _db.CreatorSubscriptions
            .Where(s => s.Status == SubscriptionStatus.Active)
            .ToListAsync(ct);

        int expiredCount = 0;
        int discrepancies = 0;

        foreach (var sub in activeSubs)
        {
            if (sub.ExpiresAtUtc < now)
            {
                // Grace period: allow 24h grace before hard expiration
                if (sub.ExpiresAtUtc < now.AddDays(-1))
                {
                    sub.Status = SubscriptionStatus.Expired;
                    sub.UpdatedAtUtc = now;
                    expiredCount++;
                    _logger.LogInformation("Subscription {SubId} for User {UserId} transitioned to Expired.",
                        sub.Id, sub.UserId);
                }
                else
                {
                    discrepancies++;
                    _logger.LogWarning("Subscription {SubId} past due within grace period.", sub.Id);
                }
            }
        }

        if (expiredCount > 0)
        {
            await _db.SaveChangesAsync(ct);
        }

        var report = new SubscriptionReconciliationReport(
            TotalActiveSubscriptions: activeSubs.Count,
            ExpiredSubscriptionsCount: expiredCount,
            RenewedSubscriptionsCount: 0,
            DiscrepanciesFound: discrepancies,
            ReconciledAtUtc: DateTime.UtcNow
        );

        _logger.LogInformation("Subscription reconciliation completed. Active: {Active}, Expired: {Expired}, Grace discrepancies: {Disc}",
            report.TotalActiveSubscriptions, report.ExpiredSubscriptionsCount, report.DiscrepanciesFound);

        return report;
    }
}
