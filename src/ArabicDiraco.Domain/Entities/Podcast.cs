using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class Podcast : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? CoverImageUrl { get; set; }
    public Guid? CoverMediaId { get; set; }
    public Media? CoverMedia { get; set; }
    public string? Language { get; set; } = "en";
    public string? WebsiteUrl { get; set; }
    public string? AuthorName { get; set; }
    public string? Category { get; set; }
    public string? SubCategory { get; set; }
    public bool IsExplicit { get; set; }

    public Guid CreatorId { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public Guid CreatorUserId => CreatorId;
    public User Creator { get; set; } = null!;

    public int SubscriberCount { get; set; }
    public int TotalEpisodes { get; set; }

    public ICollection<PodcastEpisode> Episodes { get; set; } = new List<PodcastEpisode>();
}

public class PodcastEpisode : BaseEntity
{
    public Guid PodcastId { get; set; }
    public Podcast Podcast { get; set; } = null!;

    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string AudioFileUrl { get; set; } = string.Empty;
    public string? StreamingUrl { get; set; }
    public Guid? AudioMediaId { get; set; }
    public Media? AudioMedia { get; set; }

    public int EpisodeNumber { get; set; }
    public int SeasonNumber { get; set; } = 1;
    public int DurationSeconds { get; set; }
    public long FileSizeBytes { get; set; }
    public bool IsExplicit { get; set; }

    public ContentPublishStatus Status { get; set; } = ContentPublishStatus.Published;
    public DateTime? PublishedAtUtc { get; set; }
    public DateTime? ScheduledPublishAtUtc { get; set; }
    public string? Language { get; set; } = "en";
    public ContentAccessTier AccessTier { get; set; } = ContentAccessTier.Free;


    public string? Hosts { get; set; }
    public string? Guests { get; set; }

    public long PlayCount { get; set; }
    public long LikeCount { get; set; }
    public long CommentCount { get; set; }
}
