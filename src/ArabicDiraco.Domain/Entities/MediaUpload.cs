using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class MediaUpload : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty; // MIME
    public long FileSizeBytes { get; set; }
    public MediaType MediaType { get; set; } = MediaType.Audio;
    public ProcessingStatus Status { get; set; } = ProcessingStatus.Pending;

    public string StorageKey { get; set; } = string.Empty; // Path or S3 key
    public string? PublicUrl { get; set; }
    public string? StreamingUrl { get; set; }
    public string? ThumbnailUrl { get; set; }

    // Media metadata
    public int? DurationSeconds { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public int? BitrateKbps { get; set; }
    public string? Codec { get; set; }
    public string? MetadataJson { get; set; }

    public string? ErrorMessage { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
}
