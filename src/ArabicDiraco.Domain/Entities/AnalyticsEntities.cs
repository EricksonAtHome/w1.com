using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class DailyContentStats : BaseEntity
{
    public Guid ContentId { get; set; }
    public ContentType ContentType { get; set; }
    public DateOnly Date { get; set; }

    public long ViewsCount { get; set; }
    public long PlaysCount { get; set; }
    public long UniqueUsersCount { get; set; }
    public long CompletionsCount { get; set; }
    public long LikesCount { get; set; }
    public long SavesCount { get; set; }
    public long CommentsCount { get; set; }
    public long SharesCount { get; set; }
}

public class DailyCreatorStats : BaseEntity
{
    public Guid CreatorId { get; set; }
    public User Creator { get; set; } = null!;
    public DateOnly Date { get; set; }

    public long ViewsCount { get; set; }
    public long PlaysCount { get; set; }
    public long UniqueListenersCount { get; set; }
    public long NewFollowersCount { get; set; }
    public long NewSubscribersCount { get; set; }
    public decimal GrossRevenue { get; set; }
    public decimal NetRevenue { get; set; }
}
