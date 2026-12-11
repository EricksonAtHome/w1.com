using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/devices")]
[Produces("application/json")]
[Authorize]
public class DevicesController : ControllerBase
{
    private readonly IDeviceAndSessionService _deviceSessionService;
    private readonly ICurrentUserService _currentUser;

    public DevicesController(
        IDeviceAndSessionService deviceSessionService,
        ICurrentUserService currentUser)
    {
        _deviceSessionService = deviceSessionService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Register or update a user device (phone, tablet, TV, desktop, web)
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> RegisterDevice([FromBody] RegisterDeviceRequest request, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _deviceSessionService.RegisterDeviceAsync(_currentUser.UserId.Value, request, ct);
        return Ok(result);
    }

    /// <summary>
    /// List all registered devices for the current user
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetDevices(CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var devices = await _deviceSessionService.GetUserDevicesAsync(_currentUser.UserId.Value, ct);
        return Ok(devices);
    }

    /// <summary>
    /// De-register a device by ID
    /// </summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeregisterDevice(Guid id, CancellationToken ct)
    {
        if (!_currentUser.UserId.HasValue) return Unauthorized();
        var result = await _deviceSessionService.DeleteDeviceAsync(_currentUser.UserId.Value, id, ct);
        if (result.IsFailure) return BadRequest(new { error = result.Error });
        return NoContent();
    }
}
