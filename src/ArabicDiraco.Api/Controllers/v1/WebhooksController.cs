using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/developers/me/webhooks")]
[Produces("application/json")]
[Authorize]
public class WebhooksController : ControllerBase
{
    private readonly IWebhookService _webhookService;
    private readonly ICurrentUserService _currentUser;

    public WebhooksController(IWebhookService webhookService, ICurrentUserService currentUser)
    {
        _webhookService = webhookService;
        _currentUser = currentUser;
    }

    [HttpGet]
    public async Task<IActionResult> GetEndpoints(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var endpoints = await _webhookService.GetEndpointsAsync(_currentUser.UserId.Value, ct);
        return Ok(endpoints);
    }

    [HttpPost]
    public async Task<IActionResult> CreateEndpoint([FromBody] CreateWebhookEndpointRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var response = await _webhookService.CreateEndpointAsync(_currentUser.UserId.Value, request, ct);
        return CreatedAtAction(nameof(GetEndpoints), response);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateEndpoint(Guid id, [FromBody] UpdateWebhookEndpointRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var endpoint = await _webhookService.UpdateEndpointAsync(_currentUser.UserId.Value, id, request, ct);
        return Ok(endpoint);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteEndpoint(Guid id, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var success = await _webhookService.DeleteEndpointAsync(_currentUser.UserId.Value, id, ct);
        if (!success) return NotFound();

        return Ok(new { success = true, message = "Webhook endpoint disabled." });
    }

    [HttpPost("{id}/rotate-secret")]
    public async Task<IActionResult> RotateSecret(Guid id, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var response = await _webhookService.RotateSecretAsync(_currentUser.UserId.Value, id, ct);
        return Ok(response);
    }

    [HttpPost("{id}/test")]
    public async Task<IActionResult> TriggerTestWebhook(Guid id, [FromBody] TestWebhookRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();

        var delivery = await _webhookService.TriggerTestWebhookAsync(_currentUser.UserId.Value, id, request.EventType, ct);
        return Ok(delivery);
    }
}
