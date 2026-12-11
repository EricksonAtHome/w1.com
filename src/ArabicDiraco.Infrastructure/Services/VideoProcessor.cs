using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Infrastructure.Services;

public class VideoProcessor : IVideoProcessor
{
    private readonly ILogger<VideoProcessor> _logger;

    public VideoProcessor(ILogger<VideoProcessor> logger)
    {
        _logger = logger;
    }

    public Task<bool> ValidateVideoFileAsync(Stream stream, string fileName, CancellationToken ct = default)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        var isSupported = ext switch
        {
            ".mp4" or ".mov" or ".mkv" or ".webm" => true,
            _ => false
        };

        return Task.FromResult(isSupported && stream != null && stream.Length > 0);
    }

    public Task<MediaMetadataResult> ExtractMetadataAsync(Stream stream, string fileName, CancellationToken ct = default)
    {
        _logger.LogInformation("Video metadata extraction requested for {FileName} (Architecture placeholder).", fileName);

        return Task.FromResult(new MediaMetadataResult(
            DurationSeconds: 120,
            Width: 1920,
            Height: 1080,
            BitrateKbps: 4500,
            Codec: "H264",
            ThumbnailUrl: null,
            WaveformDataJson: null
        ));
    }
}
