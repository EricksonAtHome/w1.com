using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class MediaManifest : BaseEntity
{
    public Guid MediaId { get; set; }
    public Media Media { get; set; } = null!;

    public StreamingProtocol StreamingProtocol { get; set; } = StreamingProtocol.HLS;
    public string ManifestUrl { get; set; } = string.Empty;
    public double DurationSeconds { get; set; }
    public string AvailableQualitiesJson { get; set; } = "[]"; // e.g. "[64, 128, 256]"
}
