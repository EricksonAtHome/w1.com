using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ArabicDiraco.Application.Products;

namespace ArabicDiraco.Api.Controllers.v1;

/// <summary>
/// The product and domain registry (admin). Every call is checked by the platform permission engine:
/// <c>products</c> (create) and <c>product:{key}</c> (read, update, publish, delete).
/// </summary>
[ApiController]
[Route("api/v1/products")]
[Authorize]
[EnableRateLimiting("cms")]
[TypeFilter(typeof(CmsExceptionFilter))]
[Produces("application/json")]
public sealed class ProductsController : ControllerBase
{
    private readonly ProductService _products;

    public ProductsController(ProductService products) => _products = products;

    /// <summary>Products the signed-in user may read, and whether they may create one.</summary>
    [HttpGet]
    public async Task<ActionResult<ProductListDto>> List(CancellationToken ct) => await _products.ListAsync(ct);

    /// <summary>Product modules, settings fields and platform domains, for the product forms.</summary>
    [HttpGet("catalog")]
    public async Task<ActionResult<ProductCatalogDto>> Catalog(CancellationToken ct) => await _products.CatalogAsync(ct);

    [HttpPost]
    public async Task<ActionResult<ProductDto>> Create([FromBody] ProductCreateRequest request, CancellationToken ct)
    {
        var product = await _products.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { key = product.Key }, product);
    }

    [HttpGet("{key}")]
    public async Task<ActionResult<ProductDto>> Get(string key, CancellationToken ct) => await _products.GetAsync(key, ct);

    /// <summary>The product's latest changes and domain checks.</summary>
    [HttpGet("{key}/activity")]
    public async Task<ActionResult<List<ArabicDiraco.Application.Cms.CmsActivityDto>>> Activity(string key, CancellationToken ct) =>
        await _products.ActivityAsync(key, ct);

    [HttpPatch("{key}")]
    public async Task<ActionResult<ProductDto>> Update(string key, [FromBody] ProductUpdateRequest request, CancellationToken ct) =>
        await _products.UpdateAsync(key, request, ct);

    /// <summary>Puts the product live, in maintenance, back to draft, or retires it.</summary>
    [HttpPost("{key}/status")]
    public async Task<ActionResult<ProductDto>> Status(string key, [FromBody] ProductStatusRequest request, CancellationToken ct) =>
        await _products.SetStatusAsync(key, request.Status, ct);

    /// <summary>Deletes a draft that never went live. <paramref name="confirm"/> must be the product's identifier.</summary>
    [HttpDelete("{key}")]
    public async Task<IActionResult> Delete(string key, [FromQuery] string? confirm, CancellationToken ct)
    {
        await _products.DeleteAsync(key, confirm, ct);
        return NoContent();
    }

    [HttpPost("{key}/domains")]
    public async Task<ActionResult<ProductDto>> AddDomain(string key, [FromBody] ProductDomainRequest request, CancellationToken ct) =>
        await _products.AddDomainAsync(key, request, ct);

    [HttpPatch("{key}/domains/{id:guid}")]
    public async Task<ActionResult<ProductDto>> UpdateDomain(string key, Guid id, [FromBody] ProductDomainUpdateRequest request, CancellationToken ct) =>
        await _products.UpdateDomainAsync(key, id, request, ct);

    [HttpDelete("{key}/domains/{id:guid}")]
    public async Task<ActionResult<ProductDto>> RemoveDomain(string key, Guid id, CancellationToken ct) =>
        await _products.RemoveDomainAsync(key, id, ct);

    /// <summary>Checks now whether the domain reaches the portal, and its certificate.</summary>
    [HttpPost("{key}/domains/{id:guid}/check")]
    public async Task<ActionResult<ProductDomainDto>> CheckDomain(string key, Guid id, CancellationToken ct) =>
        await _products.CheckDomainAsync(key, id, ct);
}

/// <summary>Finds the live product behind a host name. Called by the portal for each host it serves (it caches answers).</summary>
[ApiController]
[Route("api/v1/products/resolve")]
[AllowAnonymous]
[EnableRateLimiting("resolve")]
[Produces("application/json")]
public sealed class ProductResolveController : ControllerBase
{
    private readonly ProductResolver _resolver;

    public ProductResolveController(ProductResolver resolver) => _resolver = resolver;

    /// <summary>The product for <paramref name="host"/>, or 404 when no live product has that host.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ResolvedProductDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Resolve([FromQuery] string? host, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await _resolver.ResolveAsync(host, ct);
        if (result is null)
            return NotFound(new { success = false, error = new { code = "PRODUCT_NOT_FOUND", message = "No live product uses this host." } });
        return Ok(result);
    }
}
