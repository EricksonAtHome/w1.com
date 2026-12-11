using Microsoft.Extensions.Configuration;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Services;

public class UploadLimitService : IUploadLimitService
{
    private readonly IConfiguration _config;

    public UploadLimitService(IConfiguration config)
    {
        _config = config;
    }

    public long GetMaxUploadSizeBytes(UserRole role, MediaType mediaType)
    {
        // Check configuration overrides first
        var configKey = $"Media:UploadLimits:{role}:{mediaType}";
        var configuredMb = _config.GetValue<long?>(configKey);
        if (configuredMb.HasValue)
            return configuredMb.Value * 1024 * 1024;

        return role switch
        {
            UserRole.Admin or UserRole.SuperAdmin => 10L * 1024 * 1024 * 1024, // 10 GB
            UserRole.Creator or UserRole.Journalist or UserRole.Editor => mediaType switch
            {
                MediaType.Audio => 2L * 1024 * 1024 * 1024, // 2 GB
                MediaType.Image => 25L * 1024 * 1024, // 25 MB
                MediaType.Book => 500L * 1024 * 1024, // 500 MB
                MediaType.Video => 2L * 1024 * 1024 * 1024, // 2 GB
                _ => 100L * 1024 * 1024 // 100 MB
            },
            _ => mediaType switch
            {
                MediaType.Audio => 500L * 1024 * 1024, // 500 MB
                MediaType.Image => 10L * 1024 * 1024, // 10 MB
                MediaType.Book => 100L * 1024 * 1024, // 100 MB
                MediaType.Video => 200L * 1024 * 1024, // 200 MB
                _ => 50L * 1024 * 1024 // 50 MB
            }
        };
    }

    public bool IsAllowedMediaType(UserRole role, MediaType mediaType)
    {
        return true;
    }
}
