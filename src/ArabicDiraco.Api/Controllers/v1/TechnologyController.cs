using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Technology;

namespace ArabicDiraco.Api.Controllers.v1;

/// <summary>
/// The technology registry (DIRACO 3.1 G2): open-source projects with licence policy, repository health and the
/// integration lifecycle. Checked by the platform permission engine on <c>technology-registry</c>; approval for
/// integration and licence acceptance go through approval requests that someone else decides.
/// </summary>
[ApiController]
[Route("api/v1/technology")]
[Authorize]
[EnableRateLimiting("cms")]
[TypeFilter(typeof(CmsExceptionFilter))]
[Produces("application/json")]
public sealed class TechnologyController : ControllerBase
{
    private readonly TechnologyRegistryService _registry;
    private readonly SbomService _sbom;

    public TechnologyController(TechnologyRegistryService registry, SbomService sbom)
    {
        _registry = registry;
        _sbom = sbom;
    }

    /// <summary>Stages, classifications, methods, categories and the licence policy.</summary>
    [HttpGet("catalog")]
    public ActionResult<TechnologyCatalogDto> Catalog() => _registry.Catalog();

    /// <summary>What the signed-in person may do in the registry and with SBOMs.</summary>
    [HttpGet("access")]
    public Task<TechnologyAccessDto> Access(CancellationToken ct) => _registry.AccessAsync(ct);

    /// <summary>What the licence policy says about a licence expression for each way of using it.</summary>
    [HttpGet("licence-check")]
    public async Task<ActionResult<TechnologyLicenceCheckDto>> LicenceCheck([FromQuery] string? expression, CancellationToken ct) =>
        await _registry.CheckLicenceAsync(expression, ct);

    [HttpGet("projects")]
    public async Task<ActionResult<TechnologyProjectListDto>> List([FromQuery] string? classification, [FromQuery] string? licenceClass,
        [FromQuery] string? stage, [FromQuery] string? q, CancellationToken ct) =>
        await _registry.ListAsync(classification, licenceClass, stage, q, ct);

    [HttpGet("projects/{key}")]
    public async Task<ActionResult<TechnologyProjectDto>> Get(string key, CancellationToken ct) => await _registry.GetAsync(key, ct);

    [HttpGet("projects/{key}/history")]
    public async Task<ActionResult<IReadOnlyList<TechnologyDecisionDto>>> History(string key, CancellationToken ct) =>
        Ok(await _registry.HistoryAsync(key, ct));

    [HttpPost("projects")]
    public async Task<ActionResult<TechnologyProjectDto>> Create([FromBody] TechnologyProjectInput input, CancellationToken ct)
    {
        var project = await _registry.CreateAsync(input, ct);
        return CreatedAtAction(nameof(Get), new { key = project.Key }, project);
    }

    [HttpPatch("projects/{key}")]
    public async Task<ActionResult<TechnologyProjectDto>> Update(string key, [FromBody] TechnologyProjectInput input, CancellationToken ct) =>
        await _registry.UpdateAsync(key, input, ct);

    [HttpDelete("projects/{key}")]
    public async Task<IActionResult> Delete(string key, CancellationToken ct)
    {
        await _registry.DeleteAsync(key, ct);
        return NoContent();
    }

    /// <summary>Reads the repository's public metadata from GitHub (licence, activity, latest release, published advisories).</summary>
    [HttpPost("projects/{key}/inspect")]
    [EnableRateLimiting("outbound")]
    public async Task<ActionResult<TechnologyProjectDto>> Inspect(string key, CancellationToken ct) => await _registry.InspectAsync(key, ct);

    /// <summary>Asks for approval for integration (someone else decides).</summary>
    [HttpPost("projects/{key}/submit")]
    public async Task<ActionResult<CmsApprovalDto>> Submit(string key, [FromBody] TechnologySubmitInput? input, CancellationToken ct) =>
        await _registry.SubmitAsync(key, input ?? new TechnologySubmitInput(), ct);

    /// <summary>Asks the owner to accept the licence terms for this use (critical: two people decide by default).</summary>
    [HttpPost("projects/{key}/licence-acceptance")]
    public async Task<ActionResult<CmsApprovalDto>> RequestLicenceAcceptance(string key, [FromBody] TechnologySubmitInput? input, CancellationToken ct) =>
        await _registry.RequestLicenceAcceptanceAsync(key, input ?? new TechnologySubmitInput(), ct);

    [HttpGet("sboms")]
    public async Task<ActionResult<IReadOnlyList<SbomSnapshotDto>>> Sboms(CancellationToken ct) => Ok(await _sbom.ListAsync(ct));

    [HttpGet("sboms/{id:guid}")]
    public async Task<ActionResult<SbomSnapshotDetailDto>> Sbom(Guid id, [FromQuery] string? outcome, [FromQuery] string? ecosystem,
        [FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 100, CancellationToken ct = default) =>
        await _sbom.GetAsync(id, outcome, ecosystem, q, page, pageSize, ct);

    /// <summary>Imports a CycloneDX JSON SBOM (the request body, at most 15 MB) and checks every component's licence.</summary>
    [HttpPost("sboms")]
    [RequestSizeLimit(SbomService.MaxBytes + 64 * 1024)]
    public async Task<ActionResult<SbomSnapshotDto>> ImportSbom([FromQuery] string? name, CancellationToken ct)
    {
        var snapshot = await _sbom.ImportAsync(Request.Body, name, ct);
        return CreatedAtAction(nameof(Sbom), new { id = snapshot.Id }, snapshot);
    }
}
