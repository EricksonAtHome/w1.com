using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Services;

public class StorageQuotaService : IStorageQuotaService
{
    private readonly IApplicationDbContext _db;
    private readonly IConfiguration _config;
    private readonly ILogger<StorageQuotaService> _logger;

    public StorageQuotaService(
        IApplicationDbContext db,
        IConfiguration config,
        ILogger<StorageQuotaService> logger)
    {
        _db = db;
        _config = config;
        _logger = logger;
    }

    public async Task<StorageUsageResult> GetCreatorStorageUsageAsync(Guid creatorUserId, CancellationToken ct = default)
    {
        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == creatorUserId, ct);

        var role = user?.Role ?? UserRole.User;
        var limitBytes = GetRoleQuotaBytes(role);

        // Sum media file sizes owned by the creator
        var usedBytes = await _db.Media
            .AsNoTracking()
            .Where(m => m.OwnerId == creatorUserId && !m.IsDeleted)
            .SumAsync(m => m.FileSize, ct);

        // Also add versions size if present
        var additionalVersionBytes = await _db.MediaVersions
            .AsNoTracking()
            .Where(v => v.Media.OwnerId == creatorUserId && !v.Media.IsDeleted && !v.IsActive)
            .SumAsync(v => v.FileSize, ct);

        var totalUsed = usedBytes + additionalVersionBytes;
        var remaining = Math.Max(0, limitBytes - totalUsed);

        return new StorageUsageResult(totalUsed, limitBytes, remaining);
    }

    public async Task<bool> HasAvailableQuotaAsync(Guid creatorUserId, long uploadSizeBytes, CancellationToken ct = default)
    {
        var usage = await GetCreatorStorageUsageAsync(creatorUserId, ct);
        var available = usage.UsedBytes + uploadSizeBytes <= usage.LimitBytes;

        if (!available)
        {
            _logger.LogWarning("Storage quota exceeded for user {UserId}: Used={Used}, Request={Request}, Limit={Limit}",
                creatorUserId, usage.UsedBytes, uploadSizeBytes, usage.LimitBytes);
        }

        return available;
    }

    public long GetRoleQuotaBytes(UserRole role)
    {
        var configKey = $"Storage:Quotas:{role}GB";
        var configuredGb = _config.GetValue<long?>(configKey);
        if (configuredGb.HasValue)
            return configuredGb.Value * 1024L * 1024L * 1024L;

        return role switch
        {
            UserRole.Admin or UserRole.SuperAdmin => 1024L * 1024L * 1024L * 1024L, // 1 TB
            UserRole.Editor or UserRole.Journalist => 100L * 1024L * 1024L * 1024L, // 100 GB
            UserRole.Creator => 50L * 1024L * 1024L * 1024L, // 50 GB
            _ => 5L * 1024L * 1024L * 1024L // 5 GB
        };
    }
}
