using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Products;

/// <summary>The platform module for the product and domain registry, listed under System → Modules.</summary>
public sealed class ProductsPlatformModule : ICmsModule
{
    public CmsModuleDefinition Definition { get; } = new()
    {
        Key = ProductService.ModuleKey,
        Name = "Products and domains",
        Description = "Registry of DIRACO products and the domains that serve them; the portal finds the product for each host here.",
        Version = "1.0.0",
        Dependencies = new Dictionary<string, string> { ["core"] = "1.0.0", ["security"] = "1.0.0" },
        Resources = new[]
        {
            new CmsResourceDefinition { Key = ProductResources.Products, Label = "Create products", Group = "Products", Actions = new[] { CmsActions.Create } },
            new CmsResourceDefinition
            {
                Key = ProductResources.AllProducts, Label = "All products", Group = "Products",
                Actions = new[] { CmsActions.Read, CmsActions.Update, CmsActions.Publish, CmsActions.Delete }
            }
        },
        // The menu entry is added by the registry for anyone who may create a product or read at least one.
        Navigation = Array.Empty<CmsNavItem>()
    };
}

/// <summary>Moves a product to another status (live, maintenance, draft, retired), once approved.</summary>
public sealed class ProductStatusApprovalOperation : ICmsApprovalOperation
{
    public string Key => "products.status";
    public string Label => "Change a product's status (live, maintenance, retired)";
    public string Impact => CmsImpact.High;

    public Task<CmsApprovalPlan> PrepareAsync(IServiceProvider services, JsonObject input, CancellationToken ct) =>
        services.GetRequiredService<ProductService>().PlanStatusAsync(
            CmsApprovalOperations.RequiredString(input, "product", 32), CmsApprovalOperations.RequiredString(input, "status", 16), ct);

    public async Task<object?> ExecuteAsync(IServiceProvider services, CmsApprovalRequest request, JsonObject input, CancellationToken ct)
    {
        var product = await services.GetRequiredService<ProductService>().SetStatusAsync(
            CmsApprovalOperations.RequiredString(input, "product", 32), CmsApprovalOperations.RequiredString(input, "status", 16), ct);
        return new { product = product.Key, status = product.Status };
    }
}

/// <summary>Deletes a draft product that never went live, once approved.</summary>
public sealed class ProductDeleteApprovalOperation : ICmsApprovalOperation
{
    public string Key => "products.delete";
    public string Label => "Delete a draft product";
    public string Impact => CmsImpact.High;

    public Task<CmsApprovalPlan> PrepareAsync(IServiceProvider services, JsonObject input, CancellationToken ct) =>
        services.GetRequiredService<ProductService>().PlanDeleteAsync(CmsApprovalOperations.RequiredString(input, "product", 32), ct);

    public async Task<object?> ExecuteAsync(IServiceProvider services, CmsApprovalRequest request, JsonObject input, CancellationToken ct)
    {
        var key = CmsApprovalOperations.RequiredString(input, "product", 32);
        await services.GetRequiredService<ProductService>().DeleteAsync(key, key, ct);
        return new { deleted = key };
    }
}
