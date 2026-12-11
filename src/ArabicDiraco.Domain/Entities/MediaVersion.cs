using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class MediaVersion : BaseEntity
{
    public Guid MediaId { get; set; }
    public Media Media { get; set; } = null!;

    public int VersionNumber { get; set; } = 1;
    public string StorageKey { get; set; } = string.Empty;
    public string? StreamingStorageKey { get; set; }
    public long FileSize { get; set; }
    public double? Duration { get; set; }
    public int? BitrateKbps { get; set; }
    public MediaStatus Status { get; set; } = MediaStatus.Ready;
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }
}
