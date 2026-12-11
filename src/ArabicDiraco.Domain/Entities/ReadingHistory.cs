using ArabicDiraco.Domain.Common;

namespace ArabicDiraco.Domain.Entities;

public class ReadingHistory : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid BookId { get; set; }
    public Book Book { get; set; } = null!;

    public Guid? ChapterId { get; set; }
    public BookChapter? Chapter { get; set; }

    public int Position { get; set; }
    public DateTime LastReadAtUtc { get; set; } = DateTime.UtcNow;
    public bool Completed { get; set; }
}
