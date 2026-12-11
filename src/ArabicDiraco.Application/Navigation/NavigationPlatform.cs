using ArabicDiraco.Application.Cms;

namespace ArabicDiraco.Application.Navigation;

/// <summary>
/// The menu bar and footer shared by every DIRACO website. It can't be switched off: the websites read it on every
/// page. Only roles with <c>site.navigation</c> may change it (administrators, by default).
/// </summary>
public sealed class NavigationPlatformModule : ICmsModule
{
    public const string ModuleKey = "navigation";

    public CmsModuleDefinition Definition { get; } = new()
    {
        Key = ModuleKey,
        Name = "Shared navigation",
        Description = "One menu bar and footer for the main website and every product's website, with the choice per link of the sites it is shown on.",
        Version = "1.0.0",
        CanDisable = false,
        Dependencies = new Dictionary<string, string> { ["core"] = "1.0.0", ["security"] = "1.0.0" },
        Resources = new[]
        {
            new CmsResourceDefinition
            {
                Key = NavigationResources.Shared, Label = "Menu bar and footer of all websites", Group = "Websites",
                Actions = new[] { CmsActions.Read, CmsActions.Update }
            }
        },
        Navigation = new[]
        {
            new CmsNavItem
            {
                Label = "Menu & footer", Path = "/navigation", Icon = "menu", Group = "websites",
                Resource = NavigationResources.Shared, Action = CmsActions.Read,
                Keywords = "navigation navbar menu bar header footer links hide show sites products"
            }
        }
    };
}
