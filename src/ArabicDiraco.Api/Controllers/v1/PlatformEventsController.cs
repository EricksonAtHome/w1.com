using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Events;

namespace ArabicDiraco.Api.Controllers.v1;

/// <summary>
/// The event registry (DIRACO 3.0 §16): event types with versioned schemas, the event log with per-consumer
/// deliveries, the dead-letter list and replay. Checked by the platform permission engine on <c>platform-events</c>.
/// Events are published by the modules themselves, inside their own transactions; nothing here publishes one.
/// </summary>
[ApiController]
[Route("api/v1/platform/events")]
[Authorize]
[EnableRateLimiting("cms")]
[TypeFilter(typeof(CmsExceptionFilter))]
[Produces("application/json")]
public sealed class PlatformEventsController : ControllerBase
{
    private readonly PlatformEventService _events;

    public PlatformEventsController(PlatformEventService events) => _events = events;

    /// <summary>What the signed-in person may do with events.</summary>
    [HttpGet("access")]
    public Task<PlatformEventAccessDto> Access(CancellationToken ct) => _events.AccessAsync(ct);

    /// <summary>Every event type and version, with its schema, classification and consumers.</summary>
    [HttpGet("catalogue")]
    public Task<PlatformEventCatalogueDto> Catalogue(CancellationToken ct) => _events.CatalogueAsync(ct);

    /// <summary>Installed consumers and their delivery totals.</summary>
    [HttpGet("consumers")]
    public async Task<ActionResult<IReadOnlyList<PlatformEventConsumerDto>>> Consumers(CancellationToken ct) => Ok(await _events.ConsumersAsync(ct));

    /// <summary>Events by status, deliveries by status, the oldest waiting event.</summary>
    [HttpGet("stats")]
    public Task<PlatformEventStatsDto> Stats(CancellationToken ct) => _events.StatsAsync(ct);

    /// <summary>The event log, newest first, without payloads.</summary>
    [HttpGet]
    public Task<PlatformEventListDto> List([FromQuery] string? type, [FromQuery] string? status, [FromQuery] string? source,
        [FromQuery] string? consumer, [FromQuery] string? correlation, [FromQuery] string? eventId,
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        _events.ListAsync(new PlatformEventQuery(type, status, source, consumer, correlation, eventId,
            from?.ToUniversalTime(), to?.ToUniversalTime(), page, pageSize), ct);

    /// <summary>Deliveries that gave up, newest first.</summary>
    [HttpGet("dead-letters")]
    public async Task<ActionResult<IReadOnlyList<PlatformDeadLetterDto>>> DeadLetters([FromQuery] string? consumer, [FromQuery] string? type, CancellationToken ct) =>
        Ok(await _events.DeadLettersAsync(consumer, type, ct));

    /// <summary>One event with its deliveries; personal and financial payloads only for people who may manage events.</summary>
    [HttpGet("{eventId}")]
    public Task<PlatformEventDetailDto> Get(string eventId, CancellationToken ct) => _events.GetAsync(eventId, ct);

    /// <summary>Sends a dead-lettered delivery back to its consumer. When replaying needs approval, ask through an <c>events.replay</c> request.</summary>
    [HttpPost("deliveries/{deliveryId:guid}/replay")]
    public Task<PlatformEventDetailDto> Replay(Guid deliveryId, [FromBody] PlatformEventReplayInput input, CancellationToken ct) =>
        _events.ReplayAsync(deliveryId, input.Reason, ct);
}
