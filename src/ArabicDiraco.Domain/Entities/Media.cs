using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class Media : BaseEntity, ISoftDeletable, IAuditableEntity
{
    public Guid OwnerId { get; set; }
    public User Owner { get; set; } = null!;

    public string FileName { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public string? StreamingStorageKey { get; set; }
    public string? ThumbnailStorageKey { get; set; }
    public string? MediumStorageKey { get; set; }

    public string ContentType { get; set; } = string.Empty;
    public long FileSize { get; set; } // in bytes
    public double? Duration { get; set; } // in seconds
    public int? Width { get; set; }
    public int? Height { get; set; }

    public MediaType MediaType { get; set; } = MediaType.Audio;
    public MediaStatus Status { get; set; } = MediaStatus.Uploading;
    public int ProcessingProgress { get; set; } // 0 to 100
    public string? ProcessingError { get; set; }

    public Visibility Visibility { get; set; } = Visibility.Public;

    // Audio / Media metadata
    public int? BitrateKbps { get; set; }
    public int? SampleRate { get; set; }
    public int? Channels { get; set; }
    public string? Codec { get; set; }
    public string? Format { get; set; }
    public string? WaveformDataJson { get; set; }

    // Step 5: Versioning & Manifest
    public int CurrentVersionNumber { get; set; } = 1;
    public ICollection<MediaVersion> Versions { get; set; } = new List<MediaVersion>();
    public MediaManifest? Manifest { get; set; }
    public ICollection<MediaProcessingJob> ProcessingJobs { get; set; } = new List<MediaProcessingJob>();

    // Convenient aliases matching prompt
    public DateTime CreatedAt => CreatedAtUtc;
    public DateTime? UpdatedAt => UpdatedAtUtc;
}
