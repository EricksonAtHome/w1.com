using ArabicDiraco.Domain.Common;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Domain.Entities;

public class SavedItem : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public ContentType ContentType { get; set; }
    public Guid ContentId { get; set; }
}
