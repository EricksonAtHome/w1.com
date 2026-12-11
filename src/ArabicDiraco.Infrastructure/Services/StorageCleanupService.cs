using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Infrastructure.Services;

public class StorageCleanupService : IStorageCleanupService
{
    private readonly IApplicationDbContext _db;
    private readonly IMultipartUploadService _multipartUploadService;
    private readonly IStorageService _storageService;
    private readonly ILogger<StorageCleanupService> _logger;

    public StorageCleanupService(
        IApplicationDbContext db,
        IMultipartUploadService multipartUploadService,
        IStorageService storageService,
        ILogger<StorageCleanupService> logger)
    {
        _db = db;
        _multipartUploadService = multipartUploadService;
        _storageService = storageService;
        _logger = logger;
    }

    public async Task<int> CleanupAbandonedUploadsAsync(TimeSpan olderThan, CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow.Subtract(olderThan);

        var abandoned = await _db.ResumableUploads
            .Include(r => r.Parts)
            .Where(r => r.Status != "COMPLETED" && (r.ExpiresAtUtc < DateTime.UtcNow || r.CreatedAtUtc < cutoff))
            .ToListAsync(ct);

        var cleanedCount = 0;
        foreach (var upload in abandoned)
        {
            try
            {
                await _multipartUploadService.AbortMultipartUploadAsync(upload.StorageKey, upload.S3UploadId ?? upload.Id.ToString("N"), ct);
                _db.ResumableUploadParts.RemoveRange(upload.Parts);
                _db.ResumableUploads.Remove(upload);
                cleanedCount++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to clean up abandoned upload {UploadId}", upload.Id);
            }
        }

        if (cleanedCount > 0)
        {
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("Cleaned up {Count} abandoned resumable uploads.", cleanedCount);
        }

        return cleanedCount;
    }

    public async Task<int> CleanupSoftDeletedMediaAsync(TimeSpan olderThan, CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow.Subtract(olderThan);

        var softDeleted = await _db.Media
            .IgnoreQueryFilters()
            .Where(m => m.IsDeleted && m.DeletedAtUtc < cutoff)
            .ToListAsync(ct);

        var cleanedCount = 0;
        foreach (var media in softDeleted)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(media.StorageKey))
                    await _storageService.DeleteAsync(media.StorageKey, ct);

                if (!string.IsNullOrWhiteSpace(media.StreamingStorageKey))
                    await _storageService.DeleteAsync(media.StreamingStorageKey, ct);

                if (!string.IsNullOrWhiteSpace(media.ThumbnailStorageKey))
                    await _storageService.DeleteAsync(media.ThumbnailStorageKey, ct);

                if (!string.IsNullOrWhiteSpace(media.MediumStorageKey))
                    await _storageService.DeleteAsync(media.MediumStorageKey, ct);

                cleanedCount++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to purge storage files for soft-deleted media {MediaId}", media.Id);
            }
        }

        _logger.LogInformation("Purged storage objects for {Count} soft-deleted media items.", cleanedCount);
        return cleanedCount;
    }
}
