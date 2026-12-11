using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class Collection : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string Name
    {
        get => Title;
        set => Title = value;
    }

    public string? Description { get; set; }
    public string? CoverImageUrl { get; set; }

    public Guid UserId { get; set; }
    public Guid OwnerId
    {
        get => UserId;
        set => UserId = value;
    }
    public User User { get; set; } = null!;

    public bool IsPublic { get; set; } = true;
    public Visibility Visibility
    {
        get => IsPublic ? Visibility.Public : Visibility.Private;
        set => IsPublic = value == Visibility.Public;
    }

    public ICollection<CollectionItem> Items { get; set; } = new List<CollectionItem>();
}

public class CollectionItem : BaseEntity
{
    public Guid CollectionId { get; set; }
    public Collection Collection { get; set; } = null!;

    public ContentType ContentType { get; set; } // NewsArticle, Podcast, PodcastEpisode, Book, AudioTrack, Playlist
    public Guid ContentId { get; set; }
    public int SortOrder { get; set; }
}
