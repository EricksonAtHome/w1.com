using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class FeaturedContent : BaseEntity
{
    public ContentType ContentType { get; set; }
    public Guid ContentId { get; set; }
    public int Position { get; set; }

    public DateTime? StartAtUtc { get; set; }
    public DateTime? EndAtUtc { get; set; }

    public Guid? CreatedById { get; set; }
    public User? CreatedBy { get; set; }
}
