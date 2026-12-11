using ArabicDiraco.Application.Cms;

namespace ArabicDiraco.Application.Legal;

/// <summary>
/// The legal context: legal entities of the group and the regulatory register per product and jurisdiction. It can't be
/// switched off, because the product launch gate depends on it.
/// </summary>
public sealed class LegalPlatformModule : ICmsModule
{
    public const string ModuleKey = "legal";

    public CmsModuleDefinition Definition { get; } = new()
    {
        Key = ModuleKey,
        Name = "Legal entities and regulatory register",
        Description = "Companies of the group that operate products, and per product and jurisdiction the licences, legal reviews and registrations that must be approved before launch.",
        Version = "1.0.0",
        CanDisable = false,
        Dependencies = new Dictionary<string, string> { ["core"] = "1.0.0", ["security"] = "1.0.0" },
        Resources = new[]
        {
            new CmsResourceDefinition
            {
                Key = LegalResources.Entities, Label = "Legal entities", Group = "Legal",
                Actions = new[] { CmsActions.Read, CmsActions.Create, CmsActions.Update }
            },
            new CmsResourceDefinition
            {
                Key = LegalResources.AllRegulatory, Label = "Regulatory register of all products", Group = "Legal",
                Actions = new[] { CmsActions.Read, CmsActions.Create, CmsActions.Update, CmsActions.Delete, CmsActions.Manage }
            }
        },
        // The register's menu entry is added by the registry for anyone who may read the register of at least one product.
        Navigation = new[]
        {
            new CmsNavItem
            {
                Label = "Legal entities", Path = "/legal/entities", Icon = "building", Group = "legal",
                Resource = LegalResources.Entities, Action = CmsActions.Read,
                Keywords = "companies group entity uae netherlands belgium registration tax country currency"
            }
        }
    };
}
