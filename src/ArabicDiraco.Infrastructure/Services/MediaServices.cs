using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Services;

public class LocalStorageService : IStorageService, IMultipartUploadService
{
    private readonly string _uploadDirectory;
    private readonly string _baseUrl;
    private readonly byte[] _hmacKey;

    public LocalStorageService(IWebHostEnvironment env, IConfiguration config)
    {
        _uploadDirectory = Path.Combine(env.ContentRootPath, "uploads");
        if (!Directory.Exists(_uploadDirectory))
            Directory.CreateDirectory(_uploadDirectory);

        _baseUrl = config["App:BaseUrl"] ?? "http://localhost:5000";
        var secret = config["Jwt:Secret"] ?? "ARABICDIRACO_Production_Super_Secure_Secret_Key_At_Least_32_Bytes_Long_2025!";
        _hmacKey = Encoding.UTF8.GetBytes(secret);
    }

    private string ResolvePath(string storageKey)
    {
        var normalizedKey = storageKey.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
        return Path.Combine(_uploadDirectory, normalizedKey);
    }

    public async Task<string> UploadAsync(Stream stream, string storageKey, string contentType, CancellationToken ct = default)
    {
        var path = ResolvePath(storageKey);
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        using (var fileStream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true))
        {
            await stream.CopyToAsync(fileStream, ct);
        }

        return storageKey;
    }

    public Task<Stream?> DownloadAsync(string storageKey, CancellationToken ct = default)
    {
        var path = ResolvePath(storageKey);
        if (!File.Exists(path))
            return Task.FromResult<Stream?>(null);

        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 8192, true);
        return Task.FromResult<Stream?>(stream);
    }

    public Task<bool> DeleteAsync(string storageKey, CancellationToken ct = default)
    {
        var path = ResolvePath(storageKey);
        if (File.Exists(path))
        {
            File.Delete(path);
            return Task.FromResult(true);
        }

        return Task.FromResult(false);
    }

    public Task<bool> ExistsAsync(string storageKey, CancellationToken ct = default)
    {
        var path = ResolvePath(storageKey);
        return Task.FromResult(File.Exists(path));
    }

    public Task<StorageMetadata?> GetMetadataAsync(string storageKey, CancellationToken ct = default)
    {
        var path = ResolvePath(storageKey);
        if (!File.Exists(path))
            return Task.FromResult<StorageMetadata?>(null);

        var fileInfo = new FileInfo(path);
        var ext = fileInfo.Extension.ToLowerInvariant();
        var contentType = ext switch
        {
            ".mp3" => "audio/mpeg",
            ".wav" => "audio/wav",
            ".m4a" => "audio/mp4",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".pdf" => "application/pdf",
            ".epub" => "application/epub+zip",
            _ => "application/octet-stream"
        };

        var meta = new StorageMetadata(
            storageKey,
            fileInfo.Length,
            contentType,
            fileInfo.LastWriteTimeUtc,
            fileInfo.LastWriteTimeUtc.Ticks.ToString("x")
        );

        return Task.FromResult<StorageMetadata?>(meta);
    }

    public Task<string> CreateSignedUrlAsync(string storageKey, TimeSpan expiry, HttpMethod? httpMethod = null, CancellationToken ct = default)
    {
        var token = GenerateSecureMediaToken(storageKey, expiry);
        var url = $"{_baseUrl}/api/v1/media/file/{Uri.EscapeDataString(storageKey)}?token={token}";
        return Task.FromResult(url);
    }

    public Task<Stream?> GetFileStreamAsync(string storageKey, CancellationToken ct = default)
    {
        return DownloadAsync(storageKey, ct);
    }

    public string GetPublicUrl(string storageKey)
    {
        return $"{_baseUrl}/api/v1/media/file/{Uri.EscapeDataString(storageKey)}";
    }

    public string GenerateSecureMediaToken(string storageKey, TimeSpan expiry)
    {
        var safeKey = storageKey.Replace('\\', '/');
        var expiresUnix = DateTimeOffset.UtcNow.Add(expiry).ToUnixTimeSeconds();
        var payload = $"{safeKey}:{expiresUnix}";

        using var hmac = new HMACSHA256(_hmacKey);
        var signature = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload)));

        var tokenData = $"{payload}:{signature}";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(tokenData));
    }

    public bool ValidateMediaToken(string storageKey, string token)
    {
        try
        {
            var raw = Encoding.UTF8.GetString(Convert.FromBase64String(token));
            var parts = raw.Split(':');
            if (parts.Length != 3)
                return false;

            var key = parts[0];
            var expString = parts[1];
            var expectedSignature = parts[2];

            var normalizedKey = storageKey.Replace('\\', '/');
            if (key != normalizedKey && key != Path.GetFileName(normalizedKey))
                return false;

            if (!long.TryParse(expString, out var expUnix))
                return false;

            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() > expUnix)
                return false;

            var payload = $"{key}:{expString}";
            using var hmac = new HMACSHA256(_hmacKey);
            var computedSignature = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload)));

            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expectedSignature),
                Encoding.UTF8.GetBytes(computedSignature)
            );
        }
        catch
        {
            return false;
        }
    }

    // IMultipartUploadService implementation for LocalStorage
    public Task<string> InitiateMultipartUploadAsync(string storageKey, string contentType, CancellationToken ct = default)
    {
        var uploadId = Guid.NewGuid().ToString("N");
        var multipartDir = Path.Combine(_uploadDirectory, ".multipart", uploadId);
        if (!Directory.Exists(multipartDir))
            Directory.CreateDirectory(multipartDir);

        return Task.FromResult(uploadId);
    }

    public async Task<string> UploadPartAsync(string storageKey, string uploadId, int partNumber, Stream content, CancellationToken ct = default)
    {
        var multipartDir = Path.Combine(_uploadDirectory, ".multipart", uploadId);
        if (!Directory.Exists(multipartDir))
            Directory.CreateDirectory(multipartDir);

        var partPath = Path.Combine(multipartDir, $"{partNumber:D5}.part");
        using (var fs = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
        {
            await content.CopyToAsync(fs, ct);
        }

        var etag = $"\"etag-{uploadId}-{partNumber}\"";
        return etag;
    }

    public async Task<bool> CompleteMultipartUploadAsync(string storageKey, string uploadId, IEnumerable<(int PartNumber, string ETag)> parts, CancellationToken ct = default)
    {
        var multipartDir = Path.Combine(_uploadDirectory, ".multipart", uploadId);
        if (!Directory.Exists(multipartDir))
            return false;

        var targetPath = ResolvePath(storageKey);
        var dir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        var sortedParts = Directory.GetFiles(multipartDir, "*.part")
            .OrderBy(f => f)
            .ToList();

        using (var targetFs = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
        {
            foreach (var partFile in sortedParts)
            {
                using (var partFs = new FileStream(partFile, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true))
                {
                    await partFs.CopyToAsync(targetFs, ct);
                }
            }
        }

        // Clean up multipart temp parts
        try
        {
            Directory.Delete(multipartDir, true);
        }
        catch
        {
            // Best effort cleanup
        }

        return true;
    }

    public Task<bool> AbortMultipartUploadAsync(string storageKey, string uploadId, CancellationToken ct = default)
    {
        var multipartDir = Path.Combine(_uploadDirectory, ".multipart", uploadId);
        if (Directory.Exists(multipartDir))
        {
            try
            {
                Directory.Delete(multipartDir, true);
                return Task.FromResult(true);
            }
            catch
            {
                return Task.FromResult(false);
            }
        }

        return Task.FromResult(true);
    }
}

public class MediaProcessor : IMediaProcessor
{
    private readonly IApplicationDbContext _db;
    private readonly IStorageService _storageService;
    private readonly IAudioProcessor _audioProcessor;
    private readonly IImageProcessor _imageProcessor;
    private readonly IVideoProcessor _videoProcessor;
    private readonly ICdnService _cdnService;
    private readonly ILogger<MediaProcessor> _logger;

    private static readonly HashSet<string> AllowedAudioExt = new(StringComparer.OrdinalIgnoreCase) { ".mp3", ".wav", ".aac", ".flac", ".ogg", ".m4a" };
    private static readonly HashSet<string> AllowedImageExt = new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".svg", ".gif" };
    private static readonly HashSet<string> AllowedDocExt = new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".epub", ".txt" };
    private static readonly HashSet<string> AllowedVideoExt = new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mov", ".mkv", ".webm" };

    public MediaProcessor(
        IApplicationDbContext db,
        IStorageService storageService,
        IAudioProcessor audioProcessor,
        IImageProcessor imageProcessor,
        IVideoProcessor videoProcessor,
        ICdnService cdnService,
        ILogger<MediaProcessor> logger)
    {
        _db = db;
        _storageService = storageService;
        _audioProcessor = audioProcessor;
        _imageProcessor = imageProcessor;
        _videoProcessor = videoProcessor;
        _cdnService = cdnService;
        _logger = logger;
    }

    public async Task ProcessMediaAsync(Guid mediaId, CancellationToken ct = default)
    {
        var media = await _db.Media.FirstOrDefaultAsync(m => m.Id == mediaId, ct);
        if (media == null)
        {
            _logger.LogWarning("Media with ID {MediaId} not found for processing", mediaId);
            return;
        }

        _logger.LogInformation("Processing started for media {MediaId} ({MediaType})", mediaId, media.MediaType);
        media.Status = MediaStatus.Processing;
        media.ProcessingProgress = 15;
        await _db.SaveChangesAsync(ct);

        try
        {
            var stream = await _storageService.DownloadAsync(media.StorageKey, ct);
            if (stream == null)
            {
                throw new FileNotFoundException($"Storage object '{media.StorageKey}' not found on storage service.");
            }

            using (stream)
            {
                if (media.MediaType == MediaType.Audio)
                {
                    media.ProcessingProgress = 30;
                    await _db.SaveChangesAsync(ct);

                    // 1. Extract audio metadata
                    stream.Position = 0;
                    var meta = await _audioProcessor.ExtractMetadataAsync(stream, media.OriginalFileName, ct);
                    media.Duration = meta.DurationSeconds;
                    media.BitrateKbps = meta.BitrateKbps;
                    media.SampleRate = meta.SampleRate;
                    media.Channels = meta.Channels;
                    media.Codec = meta.Codec;
                    media.Format = meta.Format;
                    media.WaveformDataJson = meta.WaveformDataJson;

                    media.ProcessingProgress = 50;
                    await _db.SaveChangesAsync(ct);

                    // 2. Generate multi-bitrate HLS and podcast enclosure
                    stream.Position = 0;
                    var hlsResult = await _audioProcessor.GenerateHlsAsync(stream, media.OriginalFileName, media.BitrateKbps, ct);

                    // Upload all HLS assets to object storage
                    foreach (var asset in hlsResult.Assets)
                    {
                        var assetKey = $"media/{media.Id}/processed/audio/{asset.RelativePath}";
                        using var assetStream = new MemoryStream(asset.Content);
                        await _storageService.UploadAsync(assetStream, assetKey, asset.ContentType, ct);
                    }

                    // Upload compatible audio file for traditional podcast RSS enclosures
                    if (hlsResult.CompatibleAudioContent != null)
                    {
                        var encKey = $"media/{media.Id}/processed/audio/{hlsResult.CompatibleAudioFileName}";
                        using var encStream = new MemoryStream(hlsResult.CompatibleAudioContent);
                        await _storageService.UploadAsync(encStream, encKey, "audio/mpeg", ct);
                    }

                    var masterKey = $"media/{media.Id}/processed/audio/master.m3u8";
                    media.StreamingStorageKey = masterKey;

                    // 3. Create or update MediaManifest
                    var manifest = await _db.MediaManifests.FirstOrDefaultAsync(m => m.MediaId == media.Id, ct);
                    var manifestUrl = _cdnService.GetPublicUrl(masterKey);
                    if (manifest == null)
                    {
                        manifest = new MediaManifest
                        {
                            MediaId = media.Id,
                            StreamingProtocol = StreamingProtocol.HLS,
                            ManifestUrl = manifestUrl,
                            DurationSeconds = media.Duration ?? 0,
                            AvailableQualitiesJson = JsonSerializer.Serialize(hlsResult.Qualities),
                            CreatedAtUtc = DateTime.UtcNow
                        };
                        _db.MediaManifests.Add(manifest);
                    }
                    else
                    {
                        manifest.ManifestUrl = manifestUrl;
                        manifest.DurationSeconds = media.Duration ?? 0;
                        manifest.AvailableQualitiesJson = JsonSerializer.Serialize(hlsResult.Qualities);
                        manifest.UpdatedAtUtc = DateTime.UtcNow;
                    }

                    media.ProcessingProgress = 95;
                }
                else if (media.MediaType == MediaType.Image)
                {
                    media.ProcessingProgress = 40;
                    await _db.SaveChangesAsync(ct);

                    // 1. Extract dimensions
                    stream.Position = 0;
                    var dims = await _imageProcessor.ExtractDimensionsAsync(stream, media.OriginalFileName, ct);
                    media.Width = dims.Width;
                    media.Height = dims.Height;

                    // 2. Generate variants (thumbnail & medium)
                    stream.Position = 0;
                    var variants = await _imageProcessor.GenerateVariantsAsync(stream, media.OriginalFileName, ct);

                    if (variants.ThumbnailStream != null)
                    {
                        using (var thumbStream = variants.ThumbnailStream)
                        {
                            var thumbKey = $"{media.StorageKey}{variants.ThumbnailSuffix}";
                            await _storageService.UploadAsync(thumbStream, thumbKey, "image/jpeg", ct);
                            media.ThumbnailStorageKey = thumbKey;
                        }
                    }

                    if (variants.MediumStream != null)
                    {
                        using (var mediumStream = variants.MediumStream)
                        {
                            var mediumKey = $"{media.StorageKey}{variants.MediumSuffix}";
                            await _storageService.UploadAsync(mediumStream, mediumKey, "image/jpeg", ct);
                            media.MediumStorageKey = mediumKey;
                        }
                    }

                    media.ProcessingProgress = 95;
                }
                else if (media.MediaType == MediaType.Video)
                {
                    media.ProcessingProgress = 40;
                    await _db.SaveChangesAsync(ct);

                    stream.Position = 0;
                    var meta = await _videoProcessor.ExtractMetadataAsync(stream, media.OriginalFileName, ct);
                    media.Duration = meta.DurationSeconds;
                    media.Width = meta.Width;
                    media.Height = meta.Height;
                    media.BitrateKbps = meta.BitrateKbps;
                    media.Codec = meta.Codec;

                    media.ProcessingProgress = 95;
                }
                else
                {
                    media.ProcessingProgress = 90;
                }
            }

            // Create/update active MediaVersion
            var version = await _db.MediaVersions
                .FirstOrDefaultAsync(v => v.MediaId == media.Id && v.VersionNumber == media.CurrentVersionNumber, ct);
            if (version == null)
            {
                version = new MediaVersion
                {
                    MediaId = media.Id,
                    VersionNumber = media.CurrentVersionNumber,
                    StorageKey = media.StorageKey,
                    StreamingStorageKey = media.StreamingStorageKey,
                    FileSize = media.FileSize,
                    Duration = media.Duration,
                    BitrateKbps = media.BitrateKbps,
                    Status = MediaStatus.Ready,
                    IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow
                };
                _db.MediaVersions.Add(version);
            }
            else
            {
                version.StorageKey = media.StorageKey;
                version.StreamingStorageKey = media.StreamingStorageKey;
                version.FileSize = media.FileSize;
                version.Duration = media.Duration;
                version.BitrateKbps = media.BitrateKbps;
                version.Status = MediaStatus.Ready;
                version.IsActive = true;
            }

            media.Status = MediaStatus.Ready;
            media.ProcessingProgress = 100;
            media.ProcessingError = null;
            media.UpdatedAtUtc = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("Processing completed successfully for media {MediaId} -> READY (v{Version})", mediaId, media.CurrentVersionNumber);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media processing failed for media ID {MediaId}: {Message}", mediaId, ex.Message);
            media.Status = MediaStatus.Failed;
            media.ProcessingError = "The media file could not be processed.";
            media.UpdatedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
    }

    public Task<bool> ValidateFileAsync(Stream fileStream, string fileName, MediaType mediaType, CancellationToken ct = default)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        bool valid = mediaType switch
        {
            MediaType.Audio => AllowedAudioExt.Contains(ext),
            MediaType.Image => AllowedImageExt.Contains(ext),
            MediaType.Pdf or MediaType.Epub or MediaType.Document or MediaType.Book => AllowedDocExt.Contains(ext),
            _ => true
        };

        if (fileStream.Length == 0 || fileStream.Length > 2000L * 1024 * 1024)
            return Task.FromResult(false);

        return Task.FromResult(valid);
    }

    public Task<MediaMetadataResult> ExtractMetadataAsync(Stream fileStream, string fileName, MediaType mediaType, CancellationToken ct = default)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();

        if (mediaType == MediaType.Audio)
        {
            var estimatedSeconds = (int)Math.Max(30, Math.Min(7200, fileStream.Length / (192 * 1024 / 8)));
            var random = new Random(fileName.GetHashCode());
            var waveform = Enumerable.Range(0, 32).Select(_ => Math.Round(random.NextDouble(), 2)).ToList();

            return Task.FromResult(new MediaMetadataResult(
                DurationSeconds: estimatedSeconds,
                Width: null,
                Height: null,
                BitrateKbps: 320,
                Codec: ext.TrimStart('.').ToUpperInvariant(),
                ThumbnailUrl: null,
                WaveformDataJson: JsonSerializer.Serialize(waveform)
            ));
        }

        if (mediaType == MediaType.Image)
        {
            return Task.FromResult(new MediaMetadataResult(
                DurationSeconds: null,
                Width: 1920,
                Height: 1080,
                BitrateKbps: null,
                Codec: ext.TrimStart('.').ToUpperInvariant(),
                ThumbnailUrl: null,
                WaveformDataJson: null
            ));
        }

        return Task.FromResult(new MediaMetadataResult(null, null, null, null, null, null, null));
    }
}
