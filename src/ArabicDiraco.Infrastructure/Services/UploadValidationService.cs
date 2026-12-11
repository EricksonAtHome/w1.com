using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Services;

public class UploadValidationService : IUploadValidationService
{
    private readonly ILogger<UploadValidationService> _logger;
    private readonly bool _requireKnownSignatures;

    public UploadValidationService(ILogger<UploadValidationService> logger, IConfiguration? config = null)
    {
        _logger = logger;
        _requireKnownSignatures = config?.GetValue("Uploads:RequireKnownSignatures", false) ?? false;
    }

    public async Task<MagicBytesValidationResult> ValidateFileAsync(
        Stream stream,
        string fileName,
        string contentType,
        MediaType mediaType,
        CancellationToken ct = default)
    {
        if (stream == null || stream.Length == 0)
            return new MagicBytesValidationResult(false, "Unknown", "File content stream is empty.");

        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(ext))
            return new MagicBytesValidationResult(false, "Unknown", "File does not possess a valid extension.");

        var initialPosition = stream.CanSeek ? stream.Position : 0;
        if (stream.CanSeek) stream.Position = 0;

        var header = new byte[32];
        var bytesRead = await stream.ReadAsync(header.AsMemory(0, header.Length), ct);

        if (stream.CanSeek) stream.Position = initialPosition;

        if (bytesRead < 4)
            return new MagicBytesValidationResult(false, "Unknown", "File is too small to contain valid format headers.");

        var detected = DetectFormat(header, bytesRead);

        // Security check: Check for executable/script magic bytes disguised as media
        if (IsExecutableOrScript(header, bytesRead))
        {
            _logger.LogWarning("Security violation: Executable or script signature detected in file {FileName}", fileName);
            return new MagicBytesValidationResult(false, "Executable", "File contains executable or script signatures and was rejected.");
        }

        bool isValid = mediaType switch
        {
            MediaType.Audio => ValidateAudio(detected, ext),
            MediaType.Image => ValidateImage(detected, ext),
            MediaType.Book or MediaType.Epub or MediaType.Pdf => ValidateBookOrDoc(detected, ext),
            MediaType.Video => ValidateVideo(detected, ext),
            _ => true
        };

        if (!isValid)
        {
            _logger.LogWarning("File validation failed for {FileName}: Detected={Detected}, ExpectedExt={Ext}, MediaType={MediaType}",
                fileName, detected, ext, mediaType);
            return new MagicBytesValidationResult(
                false,
                detected,
                $"File content signature ({detected}) does not match the claimed file extension '{ext}' for media type {mediaType}."
            );
        }

        return new MagicBytesValidationResult(true, detected, null);
    }

    private static string DetectFormat(byte[] header, int length)
    {
        // MP3 with ID3 tag
        if (length >= 3 && header[0] == 0x49 && header[1] == 0x44 && header[2] == 0x33)
            return "MP3";

        // MP3 raw sync frame (MPEG-1/2 Audio Layer 3)
        if (length >= 2 && header[0] == 0xFF && (header[1] & 0xE0) == 0xE0)
            return "MP3";

        // RIFF (WAV or WEBP)
        if (length >= 12 && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46)
        {
            if (header[8] == 0x57 && header[9] == 0x41 && header[10] == 0x56 && header[11] == 0x45)
                return "WAV";
            if (header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50)
                return "WEBP";
            return "RIFF";
        }

        // Ogg container
        if (length >= 4 && header[0] == 0x4F && header[1] == 0x67 && header[2] == 0x67 && header[3] == 0x53)
            return "OGG";

        // FLAC
        if (length >= 4 && header[0] == 0x66 && header[1] == 0x4C && header[2] == 0x61 && header[3] == 0x43)
            return "FLAC";

        // ISO Base Media File Format (MP4 / M4A)
        if (length >= 8 && header[4] == 0x66 && header[5] == 0x74 && header[6] == 0x79 && header[7] == 0x70)
        {
            if (length >= 12)
            {
                var brand = System.Text.Encoding.ASCII.GetString(header, 8, 4).ToLowerInvariant();
                if (brand.Contains("m4a") || brand.Contains("mp42") || brand.Contains("isom"))
                    return "M4A/MP4";
            }
            return "MP4";
        }

        // JPEG
        if (length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            return "JPEG";

        // PNG
        if (length >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
            && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A)
            return "PNG";

        // GIF
        if (length >= 6 && header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x38)
            return "GIF";

        // PDF
        if (length >= 5 && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46 && header[4] == 0x2D)
            return "PDF";

        // ZIP / EPUB
        if (length >= 4 && header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x03 && header[3] == 0x04)
            return "ZIP/EPUB";

        return "Unknown";
    }

    private static bool IsExecutableOrScript(byte[] header, int length)
    {
        // DOS / PE executable: MZ (0x4D 0x5A)
        if (length >= 2 && header[0] == 0x4D && header[1] == 0x5A)
            return true;

        // ELF binary: 0x7F 'E' 'L' 'F'
        if (length >= 4 && header[0] == 0x7F && header[1] == 0x45 && header[2] == 0x4C && header[3] == 0x46)
            return true;

        // Mach-O binary (32/64 bit little/big endian)
        if (length >= 4 && (
            (header[0] == 0xFE && header[1] == 0xED && header[2] == 0xFA && (header[3] == 0xCE || header[3] == 0xCF)) ||
            (header[0] == 0xCF && header[1] == 0xFA && header[2] == 0xED && header[3] == 0xFE) ||
            (header[0] == 0xCE && header[1] == 0xFA && header[2] == 0xED && header[3] == 0xFE)))
            return true;

        // Unix shell script: #!
        if (length >= 2 && header[0] == 0x23 && header[1] == 0x21)
            return true;

        // Script / HTML: <script, <html, <!DOCTYPE
        if (length >= 5)
        {
            var text = System.Text.Encoding.ASCII.GetString(header, 0, Math.Min(length, 16)).ToLowerInvariant();
            if (text.StartsWith("<html") || text.StartsWith("<!doc") || text.StartsWith("<script"))
                return true;
        }

        return false;
    }

    private bool ValidateAudio(string detected, string ext)
    {
        if (detected == "Unknown")
            return !_requireKnownSignatures;

        return ext switch
        {
            ".mp3" => detected == "MP3",
            ".wav" => detected == "WAV" || detected == "RIFF",
            ".ogg" => detected == "OGG",
            ".flac" => detected == "FLAC",
            ".m4a" => detected == "M4A/MP4" || detected == "MP4",
            ".aac" => detected == "MP3" || detected == "Unknown", // AAC can be ADTS or raw
            _ => false
        };
    }

    private bool ValidateImage(string detected, string ext)
    {
        if (detected == "Unknown")
            return !_requireKnownSignatures;

        return ext switch
        {
            ".jpg" or ".jpeg" => detected == "JPEG",
            ".png" => detected == "PNG",
            ".webp" => detected == "WEBP" || detected == "RIFF",
            ".gif" => detected == "GIF",
            _ => false
        };
    }

    private bool ValidateBookOrDoc(string detected, string ext)
    {
        if (detected == "Unknown")
            return !_requireKnownSignatures;

        return ext switch
        {
            ".pdf" => detected == "PDF",
            ".epub" => detected == "ZIP/EPUB",
            _ => true
        };
    }

    private bool ValidateVideo(string detected, string ext)
    {
        if (detected == "Unknown")
            return !_requireKnownSignatures;

        return ext switch
        {
            ".mp4" or ".mov" or ".m4v" => detected == "MP4" || detected == "M4A/MP4",
            _ => true
        };
    }
}
