using ArabicDiraco.Domain.Common;

namespace ArabicDiraco.Domain.Entities;

/// <summary>
/// The menu bar and footer shared by every DIRACO website: the main site and each product's site. One row (key
/// <see cref="SharedKey"/>) holds the whole document as JSON; each link records the sites it is hidden on. Until an
/// administrator saves it, the websites use the built-in default, which matches the main site's links.
/// </summary>
public class SharedNavigation : BaseEntity
{
    public const string SharedKey = "shared";

    public string Key { get; set; } = SharedKey;
    /// <summary>The navigation document (menu bar links, footer groups, main website address) as JSON.</summary>
    public string DocumentJson { get; set; } = "{}";
    /// <summary>Goes up by one on each save; a save based on an older revision is refused.</summary>
    public int Revision { get; set; }
    public Guid? UpdatedById { get; set; }
}
