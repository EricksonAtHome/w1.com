using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class ResumableUpload : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public long ChunkSizeBytes { get; set; }
    public int TotalChunks { get; set; }
    public MediaType MediaType { get; set; } = MediaType.Audio;

    public string Status { get; set; } = "INITIALIZED"; // INITIALIZED, UPLOADING, COMPLETED, ABORTED
    public string StorageKey { get; set; } = string.Empty;
    public string? S3UploadId { get; set; }

    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }

    public ICollection<ResumableUploadPart> Parts { get; set; } = new List<ResumableUploadPart>();
}

public class ResumableUploadPart : BaseEntity
{
    public Guid UploadId { get; set; }
    public ResumableUpload Upload { get; set; } = null!;

    public int PartNumber { get; set; }
    public long PartSizeBytes { get; set; }
    public string? ETag { get; set; }
    public string StorageKey { get; set; } = string.Empty;
    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;
}
