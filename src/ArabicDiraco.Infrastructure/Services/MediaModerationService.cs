using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Infrastructure.Services;

public class MediaModerationService : IMediaModerationService
{
    private readonly ILogger<MediaModerationService> _logger;

    private static readonly HashSet<string> BannedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".bat", ".cmd", ".sh", ".msi", ".dll", ".com", ".ps1", ".vbs", ".scr", ".pif"
    };

    private static readonly string[] ProhibitedKeywords = new[]
    {
        "malware", "ransomware", "trojan", "keylogger", "exploit"
    };

    public MediaModerationService(ILogger<MediaModerationService> logger)
    {
        _logger = logger;
    }

    public Task<(bool IsAllowed, string? Reason)> ValidateContentAsync(Stream stream, string fileName, string contentType, CancellationToken ct = default)
    {
        var ext = Path.GetExtension(fileName);
        if (!string.IsNullOrWhiteSpace(ext) && BannedExtensions.Contains(ext))
        {
            _logger.LogWarning("Blocked upload with dangerous extension: {FileName}", fileName);
            return Task.FromResult((false, (string?)"Executable or script files are strictly prohibited."));
        }

        foreach (var keyword in ProhibitedKeywords)
        {
            if (fileName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Blocked upload matching prohibited keyword '{Keyword}': {FileName}", keyword, fileName);
                return Task.FromResult((false, (string?)"File contains prohibited content patterns."));
            }
        }

        // Validate file headers for executable disguise (MZ signature: 0x4D 0x5A)
        if (stream.Length >= 2)
        {
            var currentPos = stream.Position;
            try
            {
                stream.Position = 0;
                var b1 = stream.ReadByte();
                var b2 = stream.ReadByte();
                if (b1 == 0x4D && b2 == 0x5A && !ext.Equals(".txt", StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning("Blocked file with disguised PE executable header: {FileName}", fileName);
                    return Task.FromResult((false, (string?)"File format validation failed; executable signature detected."));
                }
            }
            finally
            {
                stream.Position = currentPos;
            }
        }

        return Task.FromResult((true, (string?)null));
    }
}
