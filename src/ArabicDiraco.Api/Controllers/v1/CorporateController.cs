using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ArabicDiraco.Application.Corporate;

namespace ArabicDiraco.Api.Controllers.v1;

/// <summary>
/// The corporate record of the group (DIRACO 3.0 §2): shareholdings with history, officers, board and shareholders'
/// resolutions and the governance calendar. Each legal entity is its own resource <c>corporate:{entity}</c>; people and
/// organisations outside the group are <c>corporate-parties</c>. A resolution becomes adopted only through an approval
/// request (operation <c>corporate.resolution.adopt</c>), approved by someone other than the requester.
/// </summary>
[ApiController]
[Route("api/v1/corporate")]
[Authorize]
[EnableRateLimiting("cms")]
[TypeFilter(typeof(CmsExceptionFilter))]
[Produces("application/json")]
public sealed class CorporateController : ControllerBase
{
    private readonly CorporateService _corporate;
    private readonly BoardResolutionService _resolutions;
    private readonly GovernanceCalendarService _calendar;

    public CorporateController(CorporateService corporate, BoardResolutionService resolutions, GovernanceCalendarService calendar)
    {
        _corporate = corporate;
        _resolutions = resolutions;
        _calendar = calendar;
    }

    /// <summary>The fixed lists the forms use: officer roles, signing authority, resolution bodies, calendar kinds.</summary>
    [HttpGet("catalog")]
    public ActionResult<CorporateCatalogDto> Catalog() => new CorporateCatalogDto(CorporateRoles.All, CorporateSigning.All, ResolutionBodies.All,
        CalendarKinds.All, CalendarRecurrences.All, CorporatePartyKinds.All);

    /// <summary>The group chart on a given day (today by default), limited to the entities the reader may read.</summary>
    [HttpGet("structure")]
    public async Task<ActionResult<CorporateStructureDto>> Structure([FromQuery] DateOnly? asOf, CancellationToken ct) =>
        await _corporate.StructureAsync(asOf, ct);

    [HttpGet("parties")]
    public async Task<ActionResult<CorporatePartyListDto>> Parties([FromQuery] string? query, CancellationToken ct) =>
        await _corporate.PartiesAsync(query, ct);

    [HttpPost("parties")]
    public async Task<ActionResult<CorporatePartyDto>> CreateParty([FromBody] CorporatePartyInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _corporate.CreatePartyAsync(input, ct));

    [HttpPut("parties/{id:guid}")]
    public async Task<ActionResult<CorporatePartyDto>> UpdateParty(Guid id, [FromBody] CorporatePartyInput input, CancellationToken ct) =>
        await _corporate.UpdatePartyAsync(id, input, ct);

    /// <summary>One entity's corporate record: profile, owners, holdings, officers, resolutions and its calendar.</summary>
    [HttpGet("entities/{entity}")]
    public async Task<ActionResult<CorporateEntityDto>> Entity(string entity, CancellationToken ct)
    {
        var record = await _corporate.EntityAsync(entity, ct);
        var resolutions = await _resolutions.ListAsync(entity, ct);
        var calendar = await _calendar.ListAsync(new GovernanceCalendarQuery { Entity = entity }, ct);
        return record with { Resolutions = resolutions, Calendar = calendar.Items };
    }

    [HttpPut("entities/{entity}/profile")]
    public async Task<ActionResult<CorporateProfileDto>> UpdateProfile(string entity, [FromBody] CorporateProfileInput input, CancellationToken ct) =>
        await _corporate.UpdateProfileAsync(entity, input, ct);

    [HttpPost("entities/{entity}/ownership")]
    public async Task<ActionResult<CorporateOwnershipDto>> AddOwnership(string entity, [FromBody] CorporateOwnershipInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _corporate.AddOwnershipAsync(entity, input, ct));

    [HttpPut("entities/{entity}/ownership/{id:guid}")]
    public async Task<ActionResult<CorporateOwnershipDto>> UpdateOwnership(string entity, Guid id, [FromBody] CorporateOwnershipInput input, CancellationToken ct) =>
        await _corporate.UpdateOwnershipAsync(entity, id, input, ct);

    /// <summary>Records the first day the holding no longer applies. The row stays, for the history.</summary>
    [HttpPost("entities/{entity}/ownership/{id:guid}/end")]
    public async Task<ActionResult<CorporateOwnershipDto>> EndOwnership(string entity, Guid id, [FromBody] CorporateEndInput input, CancellationToken ct) =>
        await _corporate.EndOwnershipAsync(entity, id, input, ct);

    [HttpPost("entities/{entity}/appointments")]
    public async Task<ActionResult<CorporateAppointmentDto>> AddAppointment(string entity, [FromBody] CorporateAppointmentInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _corporate.AddAppointmentAsync(entity, input, ct));

    [HttpPut("entities/{entity}/appointments/{id:guid}")]
    public async Task<ActionResult<CorporateAppointmentDto>> UpdateAppointment(string entity, Guid id, [FromBody] CorporateAppointmentInput input, CancellationToken ct) =>
        await _corporate.UpdateAppointmentAsync(entity, id, input, ct);

    [HttpPost("entities/{entity}/appointments/{id:guid}/end")]
    public async Task<ActionResult<CorporateAppointmentDto>> EndAppointment(string entity, Guid id, [FromBody] CorporateEndInput input, CancellationToken ct) =>
        await _corporate.EndAppointmentAsync(entity, id, input, ct);

    [HttpGet("entities/{entity}/resolutions")]
    public async Task<ActionResult<List<BoardResolutionDto>>> Resolutions(string entity, CancellationToken ct) =>
        await _resolutions.ListAsync(entity, ct);

    /// <summary>Creates a draft. Recording it as adopted goes through an approval request, never through this API.</summary>
    [HttpPost("entities/{entity}/resolutions")]
    public async Task<ActionResult<BoardResolutionDto>> CreateResolution(string entity, [FromBody] BoardResolutionInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _resolutions.CreateAsync(entity, input, ct));

    [HttpGet("entities/{entity}/resolutions/{id:guid}")]
    public async Task<ActionResult<BoardResolutionDto>> Resolution(string entity, Guid id, CancellationToken ct) =>
        await _resolutions.GetAsync(entity, id, ct);

    [HttpPut("entities/{entity}/resolutions/{id:guid}")]
    public async Task<ActionResult<BoardResolutionDto>> UpdateResolution(string entity, Guid id, [FromBody] BoardResolutionInput input, CancellationToken ct) =>
        await _resolutions.UpdateAsync(entity, id, input, ct);

    [HttpPost("entities/{entity}/resolutions/{id:guid}/withdraw")]
    public async Task<ActionResult<BoardResolutionDto>> WithdrawResolution(string entity, Guid id, CancellationToken ct) =>
        await _resolutions.WithdrawAsync(entity, id, ct);

    /// <summary>Calendar items of the readable entities in a period, with overdue open items and regulatory expiries.</summary>
    [HttpGet("calendar")]
    public async Task<ActionResult<GovernanceCalendarDto>> Calendar([FromQuery] GovernanceCalendarQuery query, CancellationToken ct) =>
        await _calendar.ListAsync(query, ct);

    [HttpPost("entities/{entity}/calendar")]
    public async Task<ActionResult<GovernanceCalendarItemDto>> CreateCalendarItem(string entity, [FromBody] GovernanceCalendarInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _calendar.CreateAsync(entity, input, ct));

    [HttpPut("calendar/{id:guid}")]
    public async Task<ActionResult<GovernanceCalendarItemDto>> UpdateCalendarItem(Guid id, [FromBody] GovernanceCalendarInput input, CancellationToken ct) =>
        await _calendar.UpdateAsync(id, input, ct);

    /// <summary>Marks an item done. A recurring item adds the next one.</summary>
    [HttpPost("calendar/{id:guid}/complete")]
    public async Task<ActionResult<GovernanceCalendarItemDto>> CompleteCalendarItem(Guid id, CancellationToken ct) =>
        await _calendar.CompleteAsync(id, ct);

    [HttpPost("calendar/{id:guid}/cancel")]
    public async Task<ActionResult<GovernanceCalendarItemDto>> CancelCalendarItem(Guid id, CancellationToken ct) =>
        await _calendar.CancelAsync(id, ct);
}
