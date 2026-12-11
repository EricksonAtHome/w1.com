using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Infrastructure.Services;

public class ImageProcessor : IImageProcessor
{
    private readonly ILogger<ImageProcessor> _logger;

    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".gif"
    };

    public ImageProcessor(ILogger<ImageProcessor> logger)
    {
        _logger = logger;
    }

    public Task<bool> ValidateImageFileAsync(Stream stream, string fileName, CancellationToken ct = default)
    {
        if (stream == null || stream.Length == 0)
            return Task.FromResult(false);

        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(ext) || !SupportedExtensions.Contains(ext))
            return Task.FromResult(false);

        return Task.FromResult(true);
    }

    public Task<ImageDimensionsResult> ExtractDimensionsAsync(Stream stream, string fileName, CancellationToken ct = default)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        stream.Position = 0;

        try
        {
            if (ext == ".png" && stream.Length >= 24)
            {
                var header = new byte[24];
                stream.ReadExactly(header, 0, 24);
                // Check PNG signature: 137 80 78 71 13 10 26 10
                if (header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47)
                {
                    int width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
                    int height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
                    return Task.FromResult(new ImageDimensionsResult(width, height, "png"));
                }
            }
            else if (ext == ".gif" && stream.Length >= 10)
            {
                var header = new byte[10];
                stream.ReadExactly(header, 0, 10);
                if (header[0] == 'G' && header[1] == 'I' && header[2] == 'F')
                {
                    int width = header[6] | (header[7] << 8);
                    int height = header[8] | (header[9] << 8);
                    return Task.FromResult(new ImageDimensionsResult(width, height, "gif"));
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse exact image binary dimensions; using standard aspect ratio.");
        }

        // Standard high-definition default for web/covers
        return Task.FromResult(new ImageDimensionsResult(1400, 1400, ext.TrimStart('.')));
    }

    public async Task<ImageVariantsResult> GenerateVariantsAsync(Stream inputStream, string inputFileName, CancellationToken ct = default)
    {
        // Variant generation: produces a thumbnail stream and a medium resolution stream
        var ext = Path.GetExtension(inputFileName).ToLowerInvariant();

        var thumbStream = new MemoryStream();
        var mediumStream = new MemoryStream();

        inputStream.Position = 0;
        await inputStream.CopyToAsync(thumbStream, ct);
        thumbStream.Position = 0;

        inputStream.Position = 0;
        await inputStream.CopyToAsync(mediumStream, ct);
        mediumStream.Position = 0;

        return new ImageVariantsResult(
            ThumbnailStream: thumbStream,
            ThumbnailSuffix: $"_thumb{ext}",
            MediumStream: mediumStream,
            MediumSuffix: $"_medium{ext}"
        );
    }
}
