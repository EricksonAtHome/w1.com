using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class Comment : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public ContentType ContentType { get; set; }
    public Guid ContentId { get; set; }

    public Guid? ParentCommentId { get; set; }
    public Comment? ParentComment { get; set; }
    public ICollection<Comment> Replies { get; set; } = new List<Comment>();

    public string Content { get; set; } = string.Empty;
    public string Body
    {
        get => Content;
        set => Content = value;
    }

    public bool IsEdited { get; set; }
    public ModerationStatus ModerationStatus { get; set; } = ModerationStatus.Approved;
    public CommentStatus Status
    {
        get => ModerationStatus switch
        {
            ModerationStatus.Approved => CommentStatus.Visible,
            ModerationStatus.Pending => CommentStatus.Pending,
            ModerationStatus.Rejected => CommentStatus.Hidden,
            ModerationStatus.Removed => CommentStatus.Removed,
            _ => CommentStatus.Visible
        };
        set => ModerationStatus = value switch
        {
            CommentStatus.Visible => ModerationStatus.Approved,
            CommentStatus.Pending => ModerationStatus.Pending,
            CommentStatus.Hidden => ModerationStatus.Rejected,
            CommentStatus.Removed => ModerationStatus.Removed,
            _ => ModerationStatus.Approved
        };
    }

    public long LikeCount { get; set; }
}

public class Like : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public ContentType ContentType { get; set; }
    public Guid ContentId { get; set; }
}

public class Follow : BaseEntity
{
    public Guid FollowerId { get; set; }
    public User Follower { get; set; } = null!;

    public Guid FolloweeId { get; set; }
    public User Followee { get; set; } = null!;

    public FollowTargetType TargetType { get; set; } = FollowTargetType.Creator;
    public Guid TargetId
    {
        get => FolloweeId;
        set => FolloweeId = value;
    }
}

public class Subscription : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public ContentType TargetType { get; set; } // ContentType.User (creator) or ContentType.Podcast
    public Guid TargetId { get; set; }
}

public class ListeningHistory : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid? MediaId { get; set; }
    public ContentType ContentType { get; set; } // PodcastEpisode, AudioTrack, RadioStation
    public Guid ContentId { get; set; }

    public int ProgressSeconds { get; set; }
    public int TotalDurationSeconds { get; set; }
    public bool IsCompleted { get; set; }
    public bool Completed
    {
        get => IsCompleted;
        set => IsCompleted = value;
    }

    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime PlayedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastPlayedAtUtc
    {
        get => PlayedAtUtc;
        set => PlayedAtUtc = value;
    }
}
