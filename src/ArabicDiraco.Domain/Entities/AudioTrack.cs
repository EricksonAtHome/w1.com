using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class AudioTrack : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ArtworkUrl { get; set; }

    public Guid CreatorId { get; set; }
    public Guid CreatorUserId => CreatorId;
    public User Creator { get; set; } = null!;

    public Guid? MediaId { get; set; }
    public Media? Media { get; set; }

    public Guid? ArtworkMediaId { get; set; }
    public Media? ArtworkMedia { get; set; }

    // Backward compatibility with Step 2
    public Guid? AudioMediaId
    {
        get => MediaId;
        set => MediaId = value;
    }

    public string AudioFileUrl { get; set; } = string.Empty;
    public string? StreamingUrl { get; set; }
    public int DurationSeconds { get; set; }
    public string? Genre { get; set; }
    public string? TagsJson { get; set; } // stored as comma or JSON list
    public string? Tags
    {
        get => TagsJson;
        set => TagsJson = value;
    }

    public AudioType AudioType { get; set; } = AudioType.Music;
    public Visibility Visibility { get; set; } = Visibility.Public;
    public ContentPublishStatus Status { get; set; } = ContentPublishStatus.Published;
    public DateTime? PublishedAt { get; set; } = DateTime.UtcNow;
    public string? Language { get; set; } = "en";
    public ContentAccessTier AccessTier { get; set; } = ContentAccessTier.Free;


    public string? WaveformDataJson { get; set; }

    public long PlayCount { get; set; }
    public long LikeCount { get; set; }
    public long CommentCount { get; set; }
}
