using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ArabicDiraco.Application.Ledger;
using ArabicDiraco.Application.Legal;

namespace ArabicDiraco.Api.Controllers.v1;

/// <summary>Legal entities of the group. Checked by the platform permission engine on <c>legal-entities</c>.</summary>
[ApiController]
[Route("api/v1/legal-entities")]
[Authorize]
[EnableRateLimiting("cms")]
[TypeFilter(typeof(CmsExceptionFilter))]
[Produces("application/json")]
public sealed class LegalEntitiesController : ControllerBase
{
    private readonly LegalEntityService _entities;

    public LegalEntitiesController(LegalEntityService entities) => _entities = entities;

    [HttpGet]
    public async Task<ActionResult<LegalEntityListDto>> List(CancellationToken ct) => await _entities.ListAsync(ct);

    [HttpGet("{key}")]
    public async Task<ActionResult<LegalEntityDto>> Get(string key, CancellationToken ct) => await _entities.GetAsync(key, ct);

    [HttpPost]
    public async Task<ActionResult<LegalEntityDto>> Create([FromBody] LegalEntityInput input, CancellationToken ct)
    {
        var entity = await _entities.CreateAsync(input, ct);
        return CreatedAtAction(nameof(Get), new { key = entity.Key }, entity);
    }

    [HttpPatch("{key}")]
    public async Task<ActionResult<LegalEntityDto>> Update(string key, [FromBody] LegalEntityInput input, CancellationToken ct) =>
        await _entities.UpdateAsync(key, input, ct);
}

/// <summary>
/// The regulatory register per product and jurisdiction (<c>regulatory:{product}</c>). Decisions need <c>manage</c> and
/// a second person.
/// </summary>
[ApiController]
[Route("api/v1/regulatory")]
[Authorize]
[EnableRateLimiting("cms")]
[TypeFilter(typeof(CmsExceptionFilter))]
[Produces("application/json")]
public sealed class RegulatoryController : ControllerBase
{
    private readonly RegulatoryService _register;

    public RegulatoryController(RegulatoryService register) => _register = register;

    [HttpGet("catalog")]
    public ActionResult<RegulatoryCatalogDto> Catalog() => _register.Catalog();

    /// <summary>Counts per product whose register the user may read.</summary>
    [HttpGet]
    public async Task<ActionResult<List<RegulatoryProductSummaryDto>>> Overview(CancellationToken ct) => await _register.OverviewAsync(ct);

    [HttpGet("{product}")]
    public async Task<ActionResult<RegulatoryListDto>> List(string product, CancellationToken ct) => await _register.ListAsync(product, ct);

    [HttpPost("{product}")]
    public async Task<ActionResult<RegulatoryRequirementDto>> Create(string product, [FromBody] RegulatoryRequirementInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _register.CreateAsync(product, input, ct));

    [HttpPatch("{product}/{id:guid}")]
    public async Task<ActionResult<RegulatoryRequirementDto>> Update(string product, Guid id, [FromBody] RegulatoryRequirementInput input, CancellationToken ct) =>
        await _register.UpdateAsync(product, id, input, ct);

    [HttpPost("{product}/{id:guid}/decision")]
    public async Task<ActionResult<RegulatoryRequirementDto>> Decide(string product, Guid id, [FromBody] RegulatoryDecisionInput input, CancellationToken ct) =>
        await _register.DecideAsync(product, id, input, ct);

    [HttpPost("{product}/{id:guid}/reopen")]
    public async Task<ActionResult<RegulatoryRequirementDto>> Reopen(string product, Guid id, [FromBody] RegulatoryReopenInput input, CancellationToken ct) =>
        await _register.ReopenAsync(product, id, input.Reason, ct);

    [HttpDelete("{product}/{id:guid}")]
    public async Task<IActionResult> Delete(string product, Guid id, CancellationToken ct)
    {
        await _register.DeleteAsync(product, id, ct);
        return NoContent();
    }
}

public sealed class RegulatoryReopenInput
{
    public string? Reason { get; set; }
}

public sealed class LedgerPeriodStatusInput
{
    public string Status { get; set; } = string.Empty;
}

/// <summary>
/// The general ledger per legal entity (<c>ledger:{entity}</c>) and the currency list (<c>ledger.currencies</c>).
/// Amounts are sent and returned as decimal text in the currency's decimals, and as whole minor units.
/// </summary>
[ApiController]
[Route("api/v1/ledger")]
[Authorize]
[EnableRateLimiting("cms")]
[TypeFilter(typeof(CmsExceptionFilter))]
[Produces("application/json")]
public sealed class LedgerController : ControllerBase
{
    private readonly LedgerService _ledger;

    public LedgerController(LedgerService ledger) => _ledger = ledger;

    [HttpGet("currencies")]
    public async Task<ActionResult<LedgerCurrencyListDto>> Currencies(CancellationToken ct) => await _ledger.CurrenciesAsync(ct);

    [HttpPost("currencies")]
    public async Task<ActionResult<LedgerCurrencyDto>> CreateCurrency([FromBody] LedgerCurrencyInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _ledger.CreateCurrencyAsync(input, ct));

    [HttpPatch("currencies/{code}")]
    public async Task<ActionResult<LedgerCurrencyDto>> UpdateCurrency(string code, [FromBody] LedgerCurrencyInput input, CancellationToken ct) =>
        await _ledger.UpdateCurrencyAsync(code, input, ct);

    /// <summary>Legal entities whose ledger the user may read.</summary>
    [HttpGet("entities")]
    public async Task<ActionResult<List<LedgerEntitySummaryDto>>> Entities(CancellationToken ct) => await _ledger.EntitiesAsync(ct);

    [HttpGet("{entity}")]
    public async Task<ActionResult<LedgerEntitySummaryDto>> Entity(string entity, CancellationToken ct) => await _ledger.EntityAsync(entity, ct);

    [HttpGet("{entity}/accounts")]
    public async Task<ActionResult<List<LedgerAccountDto>>> Accounts(string entity, CancellationToken ct) => await _ledger.AccountsAsync(entity, ct);

    [HttpPost("{entity}/accounts")]
    public async Task<ActionResult<LedgerAccountDto>> CreateAccount(string entity, [FromBody] LedgerAccountInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _ledger.CreateAccountAsync(entity, input, ct));

    /// <summary>Creates a small starter chart of accounts for an entity that has none.</summary>
    [HttpPost("{entity}/accounts/starter")]
    public async Task<ActionResult<List<LedgerAccountDto>>> StarterChart(string entity, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _ledger.CreateStarterChartAsync(entity, ct));

    [HttpPatch("{entity}/accounts/{id:guid}")]
    public async Task<ActionResult<LedgerAccountDto>> UpdateAccount(string entity, Guid id, [FromBody] LedgerAccountInput input, CancellationToken ct) =>
        await _ledger.UpdateAccountAsync(entity, id, input, ct);

    /// <summary>Posted lines of one account with a running balance.</summary>
    [HttpGet("{entity}/accounts/{id:guid}/statement")]
    public async Task<ActionResult<LedgerAccountStatementDto>> Statement(string entity, Guid id, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        await _ledger.AccountStatementAsync(entity, id, from, to, ct);

    [HttpGet("{entity}/periods")]
    public async Task<ActionResult<List<LedgerPeriodDto>>> Periods(string entity, CancellationToken ct) => await _ledger.PeriodsAsync(entity, ct);

    [HttpPost("{entity}/periods")]
    public async Task<ActionResult<LedgerPeriodDto>> OpenPeriod(string entity, [FromBody] LedgerPeriodInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _ledger.OpenPeriodAsync(entity, input, ct));

    /// <summary>closed (update), open again or locked (manage).</summary>
    [HttpPost("{entity}/periods/{id:guid}/status")]
    public async Task<ActionResult<LedgerPeriodDto>> PeriodStatus(string entity, Guid id, [FromBody] LedgerPeriodStatusInput input, CancellationToken ct) =>
        await _ledger.SetPeriodStatusAsync(entity, id, input.Status, ct);

    [HttpGet("{entity}/entries")]
    public async Task<ActionResult<LedgerEntryListDto>> Entries(string entity, [FromQuery] string? status, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] Guid? account, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        await _ledger.EntriesAsync(entity, status, from, to, account, search, page, pageSize, ct);

    [HttpGet("{entity}/entries/{id:guid}")]
    public async Task<ActionResult<LedgerEntryDto>> Entry(string entity, Guid id, CancellationToken ct) => await _ledger.GetEntryAsync(entity, id, ct);

    /// <summary>Saves a draft entry. Drafts may be unbalanced; posting checks everything.</summary>
    [HttpPost("{entity}/entries")]
    public async Task<ActionResult<LedgerEntryDto>> CreateEntry(string entity, [FromBody] LedgerEntryInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _ledger.CreateEntryAsync(entity, input, ct));

    [HttpPut("{entity}/entries/{id:guid}")]
    public async Task<ActionResult<LedgerEntryDto>> UpdateEntry(string entity, Guid id, [FromBody] LedgerEntryInput input, CancellationToken ct) =>
        await _ledger.UpdateEntryAsync(entity, id, input, ct);

    [HttpDelete("{entity}/entries/{id:guid}")]
    public async Task<IActionResult> DeleteEntry(string entity, Guid id, CancellationToken ct)
    {
        await _ledger.DeleteEntryAsync(entity, id, ct);
        return NoContent();
    }

    /// <summary>Posts a draft. May answer APPROVAL_REQUIRED: then ask with operation "ledger.post".</summary>
    [HttpPost("{entity}/entries/{id:guid}/post")]
    public async Task<ActionResult<LedgerEntryDto>> Post(string entity, Guid id, CancellationToken ct) => await _ledger.PostEntryAsync(entity, id, ct);

    /// <summary>Posts a reversing entry. May answer APPROVAL_REQUIRED: then ask with operation "ledger.reverse".</summary>
    [HttpPost("{entity}/entries/{id:guid}/reverse")]
    public async Task<ActionResult<LedgerEntryDto>> Reverse(string entity, Guid id, [FromBody] LedgerReverseInput input, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _ledger.ReverseEntryAsync(entity, id, input, ct));

    [HttpGet("{entity}/trial-balance")]
    public async Task<ActionResult<LedgerTrialBalanceDto>> TrialBalance(string entity, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        await _ledger.TrialBalanceAsync(entity, from, to, ct);
}
