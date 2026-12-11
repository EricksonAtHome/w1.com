using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;

namespace ArabicDiraco.Api.Controllers.v1;

/// <summary>
/// Images for CMS websites: editors upload a picture in the CMS and get a public address to use on
/// pages, items and site settings. Only JPEG, PNG, WebP and GIF are accepted (checked on the file's
/// content, not its name), up to 10 MB. Files are served from the API, so the storage itself stays private.
/// </summary>
[ApiController]
[Produces("application/json")]
public class SiteImagesController : ControllerBase
{
    public const long MaxBytes = 10 * 1024 * 1024;

    private static readonly Regex FileNamePattern = new("^[a-f0-9]{32}\\.(jpg|png|webp|gif)$", RegexOptions.Compiled);

    private static readonly Dictionary<string, string> ContentTypes = new()
    {
        [".jpg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
        [".gif"] = "image/gif",
    };

    private readonly SiteContentService _sites;
    private readonly IStorageService _storage;
    private readonly IConfiguration _config;

    public SiteImagesController(SiteContentService sites, IStorageService storage, IConfiguration config)
    {
        _sites = sites;
        _storage = storage;
        _config = config;
    }

    /// <summary>Uploads an image for a site and returns its public address.</summary>
    [HttpPost("api/v1/admin/sites/{key}/images")]
    [Authorize(Policy = "Editorial")]
    [RequestSizeLimit(MaxBytes + 64 * 1024)]
    public async Task<IActionResult> Upload(string key, IFormFile? file, CancellationToken ct)
    {
        var site = await _sites.GetSiteAsync(key, ct);
        if (site.IsFailure) return NotFound(new { error = site.Error });
        if (file is null || file.Length == 0) return BadRequest(new { error = "Choose an image to upload" });
        if (file.Length > MaxBytes) return BadRequest(new { error = "The image is larger than 10 MB" });

        await using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        var extension = DetectImage(stream.GetBuffer().AsSpan(0, (int)Math.Min(stream.Length, 16)));
        if (extension is null) return BadRequest(new { error = "Only JPEG, PNG, WebP and GIF images can be uploaded" });

        var fileName = $"{Guid.NewGuid():N}{extension}";
        stream.Position = 0;
        await _storage.UploadAsync(stream, StorageKey(site.Value.Key, fileName), ContentTypes[extension], ct);

        var path = $"/api/v1/sites/{site.Value.Key}/images/{fileName}";
        return Ok(new { url = PublicBase() + path });
    }

    /// <summary>Public: an image uploaded for a site.</summary>
    [HttpGet("api/v1/sites/{key}/images/{fileName}")]
    [AllowAnonymous]
    [EnableRateLimiting("public")]
    public async Task<IActionResult> Get(string key, string fileName, CancellationToken ct)
    {
        var siteKey = (key ?? string.Empty).Trim().ToLowerInvariant();
        if (!FileNamePattern.IsMatch(fileName ?? string.Empty) || !Regex.IsMatch(siteKey, "^[a-z0-9]+(?:-[a-z0-9]+)*$"))
            return NotFound();

        var stream = await _storage.DownloadAsync(StorageKey(siteKey, fileName!), ct);
        if (stream is null) return NotFound();

        Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(stream, ContentTypes[Path.GetExtension(fileName!)]);
    }

    private static string StorageKey(string siteKey, string fileName) => $"sites/{siteKey}/images/{fileName}";

    /// <summary>The API's public address (App:BaseUrl), so the image works on the website and in the CMS alike.</summary>
    private string PublicBase()
    {
        var configured = _config["App:BaseUrl"];
        if (!string.IsNullOrWhiteSpace(configured)) return configured.TrimEnd('/');
        return $"{Request.Scheme}://{Request.Host}";
    }

    /// <summary>The file type from the first bytes of the file, or null when it is not a supported image.</summary>
    public static string? DetectImage(ReadOnlySpan<byte> head)
    {
        if (head.Length >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF) return ".jpg";
        if (head.Length >= 8 && head[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return ".png";
        if (head.Length >= 6 && (head[..6].SequenceEqual("GIF87a"u8) || head[..6].SequenceEqual("GIF89a"u8))) return ".gif";
        if (head.Length >= 12 && head[..4].SequenceEqual("RIFF"u8) && head[8..12].SequenceEqual("WEBP"u8)) return ".webp";
        return null;
    }
}
